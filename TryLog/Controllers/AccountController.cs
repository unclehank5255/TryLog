using System;
using System.Data;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Diagnostics;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;
using System.Web.Mvc;
using Microsoft.Owin.Security;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels.Account;

namespace TryLog.Controllers
{
    /// <summary>
    /// 帳號相關頁面：登入、登出、註冊、驗證 Email、忘記密碼、用 Google 繼續。
    /// 全站預設要登入，這裡是給沒登入的人用的，不開放匿名會變成無限轉址。
    /// </summary>
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private static readonly TimeSpan VerificationLifetime = TimeSpan.FromHours(24);
        private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan ResetLifetime = TimeSpan.FromHours(1);
        private const string GoogleProvider = "Google";
        private const string RememberMeKey = "rememberMe";
        private const string TimeZoneKey = "timeZone";
        private const int MaxTimeZoneLength = 64;
        private const int MaxGoogleReturnUrlLength = 300;
        private static readonly string DummyPasswordHash = new PasswordHasher().HashPassword(TokenHelper.CreateToken());

        private readonly TryLogContext db = new TryLogContext();
        private readonly PasswordHasher passwordHasher = new PasswordHasher();
        private readonly EmailSender emailSender = new EmailSender();

        /// <summary>顯示登入頁；已經登入的人直接回首頁。</summary>
        [HttpGet]
        public ActionResult Login(string returnUrl)
        {
            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Index", "Home");
            }
            ViewBag.IsAccountDeleted = TempData["AccountDeleted"] as bool? == true;
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        /// <summary>比對 Email 和密碼，通過後發登入 Cookie，轉回原本要去的頁面。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string email = model.Email.Trim().ToLowerInvariant();
            AppUser user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

            // 查不到帳號時也算一次雜湊，否則從回應快慢就能看出哪些 Email 註冊過
            bool passwordMatches = passwordHasher.VerifyPassword(model.Password, user?.PasswordHash ?? DummyPasswordHash);

            if (user == null || user.PasswordHash == null || !passwordMatches)
            {
                ViewBag.Problem = "invalid";
                return View(model);
            }

            if (user.BannedAt != null)
            {
                ViewBag.Problem = "banned";
                return View(model);
            }

            if (!user.IsEmailVerified)
            {
                // 重寄只認剛通過密碼比對的帳號，否則任何人都能拿別人的 Email 一直寄信
                TempData["ResendUserId"] = user.Id;
                ViewBag.Problem = "unverified";
                return View(model);
            }

            AuthService.SignIn(HttpContext, user, model.RememberMe);
            return RedirectToLocal(model.ReturnUrl);
        }

        /// <summary>登出目前這台裝置，並停掉這台的通知，回到登入頁。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [SignedOutToLogin]
        public async Task<ActionResult> Logout(string endpoint)
        {
            // 用 GET 的話，別的網站放一張 <img src="/Account/Logout"> 就能把人登出
            AuthService.SignOut();

            int? userId = AuthService.GetUserId(User);
            if (userId != null && !string.IsNullOrEmpty(endpoint))
            {
                try
                {
                    db.PushSubscriptions.RemoveRange(await db.PushSubscriptions
                        .Where(d => d.UserId == userId.Value && d.Endpoint == endpoint)
                        .ToListAsync());
                    await db.SaveChangesAsync();
                }
                catch (DataException error)
                {
                    // 瀏覽器那邊已經取消訂閱了，這筆沒刪到也收不到通知；不能因為這樣登不出去
                    Trace.TraceError("登出時沒刪到裝置：{0}", error.GetType().Name);
                }
            }
            return RedirectToAction("Login");
        }

        /// <summary>登入時發現還沒驗證 Email，重新寄一封驗證信。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ResendVerification()
        {
            int? userId = TempData["ResendUserId"] as int?;
            // RedirectToAction 會保留整個 TempData，不手動移除的話，不用再登入就能一直重寄
            TempData.Remove("ResendUserId");
            if (userId == null)
            {
                ViewBag.Problem = "resendExpired";
                return View("Login", new LoginViewModel());
            }

            AppUser user = await db.Users.FindAsync(userId.Value);
            if (user == null || user.IsEmailVerified)
            {
                return RedirectToAction("Login");
            }

            DateTime now = DateTime.UtcNow;
            // 不限制的話，連按會把對方信箱塞爆，也會用光寄信額度
            bool sentRecently = user.EmailVerificationTokenExpiresAt > now.Add(VerificationLifetime - ResendCooldown);

            if (!sentRecently)
            {
                string token = IssueVerificationToken(user, now);
                await db.SaveChangesAsync();
                await SendVerificationEmailAsync(user, token);
            }

            TempData["SentTo"] = MaskEmail(user.Email);
            return RedirectToAction("CheckEmail");
        }

        /// <summary>顯示註冊頁；已經登入的人直接回首頁。</summary>
        [HttpGet]
        public ActionResult Register()
        {
            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Index", "Home");
            }

            return View(new RegisterViewModel());
        }

        /// <summary>建立帳號或覆蓋過期的未驗證帳號，並寄出驗證信。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Register(RegisterViewModel model)
        {
            if (model.UserName != null)
            {
                model.UserName = model.UserName.Trim();
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // 不統一小寫的話，同一個 Email 換大小寫就能註冊兩次
            string email = model.Email.Trim().ToLowerInvariant();
            DateTime now = DateTime.UtcNow;

            AppUser user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user != null && user.IsEmailVerified)
            {
                ViewBag.Problem = "registered";
                return View(model);
            }

            if (user != null && user.EmailVerificationTokenExpiresAt > now)
            {
                ViewBag.Problem = "pending";
                return View(model);
            }

            // 過期的未驗證帳號可能是別人搶註的，直接覆蓋
            if (user == null)
            {
                user = new AppUser { Email = email };
                db.Users.Add(user);
            }

            // 覆蓋時每個欄位都要重設，否則舊帳號的密碼和權杖還能用
            user.UserName = model.UserName;
            user.PasswordHash = passwordHasher.HashPassword(model.Password);
            user.TimeZone = TimeZoneHelper.ToWindowsId(model.TimeZone);
            user.IsEmailVerified = false;
            string token = IssueVerificationToken(user, now);
            user.PasswordResetTokenHash = null;
            user.PasswordResetTokenExpiresAt = null;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.CreatedAt = now;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // 同時註冊同一個 Email 時，唯一索引會讓後存的那筆失敗
                ViewBag.Problem = "registered";
                return View(model);
            }

            await SendVerificationEmailAsync(user, token);

            // 直接回傳 View 的話，重新整理會重複註冊、重複寄信
            TempData["SentTo"] = MaskEmail(email);
            return RedirectToAction("CheckEmail");
        }

        /// <summary>顯示「請到信箱收信」頁。</summary>
        [HttpGet]
        public ActionResult CheckEmail()
        {
            ViewBag.SentTo = TempData["SentTo"] as string;
            return View();
        }

        /// <summary>處理驗證信的連結，權杖正確又沒過期就把帳號設成已驗證。</summary>
        [HttpGet]
        public async Task<ActionResult> VerifyEmail(int? uid, string token)
        {
            ViewBag.Result = "invalid";

            if (uid == null || string.IsNullOrEmpty(token))
            {
                return View();
            }

            AppUser user = await db.Users.FindAsync(uid.Value);
            if (user == null)
            {
                return View();
            }

            if (user.IsEmailVerified)
            {
                ViewBag.Result = "already";
                return View();
            }

            bool matches = user.EmailVerificationTokenHash != null
                && string.Equals(user.EmailVerificationTokenHash, TokenHelper.Hash(token), StringComparison.Ordinal);
            bool expired = user.EmailVerificationTokenExpiresAt == null || user.EmailVerificationTokenExpiresAt <= DateTime.UtcNow;

            if (!matches || expired)
            {
                return View();
            }

            user.IsEmailVerified = true;
            user.EmailVerificationTokenHash = null;
            user.EmailVerificationTokenExpiresAt = null;
            await db.SaveChangesAsync();

            ViewBag.Result = "verified";
            return View();
        }

        /// <summary>帶使用者去 Google 登入；Google 會先回到 /signin-google，再轉到 GoogleCallback。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult GoogleLogin(string timeZone, bool rememberMe = false, string returnUrl = null)
        {
            if (!Startup.IsGoogleConfigured)
            {
                return LoginProblem("google", returnUrl);
            }

            // 這些會跟著 state 放進網址，太長的話 Google 回來時會超過 IIS 的網址長度上限
            string safeReturnUrl = Url.IsLocalUrl(returnUrl) && returnUrl.Length <= MaxGoogleReturnUrlLength ? returnUrl : null;
            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action("GoogleCallback", "Account", new { returnUrl = safeReturnUrl })
            };
            properties.Dictionary[RememberMeKey] = rememberMe ? "true" : "false";
            if (!string.IsNullOrEmpty(timeZone) && timeZone.Length <= MaxTimeZoneLength)
            {
                properties.Dictionary[TimeZoneKey] = timeZone;
            }

            HttpContext.GetOwinContext().Authentication.Challenge(properties, Startup.GoogleAuthenticationType);
            // 不關掉的話，Forms 登入會把 401 導回登入頁，到不了 Google
            Response.SuppressFormsAuthenticationRedirect = true;
            return new HttpUnauthorizedResult();
        }

        /// <summary>從 Google 回來：找到或建立帳號後登入。</summary>
        [HttpGet]
        public async Task<ActionResult> GoogleCallback(string returnUrl, string error = null)
        {
            // 使用者按取消、或 Google 出錯
            if (error != null || !Startup.IsGoogleConfigured)
            {
                return LoginProblem("google", returnUrl);
            }

            IAuthenticationManager authentication = HttpContext.GetOwinContext().Authentication;
            AuthenticateResult external = await authentication.AuthenticateAsync(Startup.ExternalAuthenticationType);
            ClaimsIdentity google = external == null ? null : external.Identity;
            if (google == null)
            {
                return LoginProblem("google", returnUrl);
            }
            // 用過就刪，不然 5 分鐘內重新打開這個網址會再登入一次
            authentication.SignOut(Startup.ExternalAuthenticationType);

            string googleId = google.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            string googleEmail = google.FindFirst(ClaimTypes.Email)?.Value;
            bool isEmailVerified = google.FindFirst(Startup.EmailVerifiedClaim)?.Value == "true";
            // 沒驗證過的 Google Email 可能不是本人的，拿它合併會把別人的帳號交出去
            if (string.IsNullOrEmpty(googleId) || string.IsNullOrEmpty(googleEmail) || !isEmailVerified)
            {
                return LoginProblem("google", returnUrl);
            }

            string timeZone;
            external.Properties.Dictionary.TryGetValue(TimeZoneKey, out timeZone);
            string rememberMeText;
            external.Properties.Dictionary.TryGetValue(RememberMeKey, out rememberMeText);
            bool rememberMe = rememberMeText == "true";

            string email = googleEmail.Trim().ToLowerInvariant();
            DateTime now = DateTime.UtcNow;

            UserLogin login = await db.UserLogins.Include(l => l.User)
                .FirstOrDefaultAsync(l => l.Provider == GoogleProvider && l.ProviderKey == googleId);
            AppUser user = login == null ? null : login.User;

            if (user == null)
            {
                user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

                if (user != null && user.BannedAt != null)
                {
                    return LoginProblem("banned", returnUrl);
                }

                // 未驗證的帳號可能是別人先搶註的，合併的話對方就能用他設的密碼登進來
                if (user != null && !user.IsEmailVerified)
                {
                    db.Users.Remove(user);
                    // 刪除和新增放在同一次存檔的話，順序不保證，可能撞到 Email 唯一索引
                    await db.SaveChangesAsync();
                    user = null;
                }

                if (user == null)
                {
                    user = new AppUser
                    {
                        Email = email,
                        UserName = MakeUserName(google.FindFirst(ClaimTypes.Name)?.Value, email),
                        TimeZone = TimeZoneHelper.ToWindowsId(timeZone),
                        IsEmailVerified = true,
                        SecurityStamp = Guid.NewGuid().ToString("N"),
                        CreatedAt = now
                    };
                    db.Users.Add(user);
                }

                db.UserLogins.Add(new UserLogin { User = user, Provider = GoogleProvider, ProviderKey = googleId, CreatedAt = now });

                try
                {
                    await db.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    // 同一個人同時在兩個分頁按 Google 登入時，唯一索引會讓後存的那筆失敗
                    return LoginProblem("google", returnUrl);
                }
            }

            if (user.BannedAt != null)
            {
                return LoginProblem("banned", returnUrl);
            }

            AuthService.SignIn(HttpContext, user, rememberMe);
            return RedirectToLocal(returnUrl);
        }

        /// <summary>顯示忘記密碼頁。</summary>
        [HttpGet]
        public ActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        /// <summary>帳號存在且已驗證才寄重設信；不管有沒有寄，畫面都一樣。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ForgotPassword(ForgotPasswordViewModel model, bool resend = false)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string email = model.Email.Trim().ToLowerInvariant();
            AppUser user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            DateTime now = DateTime.UtcNow;

            // 未驗證的 Email 不一定是本人的，寄過去等於讓搶註的人拿到帳號
            if (user != null && user.IsEmailVerified)
            {
                bool sentRecently = user.PasswordResetTokenExpiresAt > now.Add(ResetLifetime - ResendCooldown);
                if (!sentRecently)
                {
                    string token = TokenHelper.CreateToken();
                    user.PasswordResetTokenHash = TokenHelper.Hash(token);
                    user.PasswordResetTokenExpiresAt = now.Add(ResetLifetime);
                    await db.SaveChangesAsync();
                    QueueResetEmail(user, token);
                }
            }

            TempData["ResetEmail"] = email;
            TempData["Resent"] = resend;
            return RedirectToAction("ForgotPasswordSent");
        }

        /// <summary>顯示「請到信箱收信」頁，可以重新寄送。</summary>
        [HttpGet]
        public ActionResult ForgotPasswordSent()
        {
            ViewBag.ResetEmail = TempData["ResetEmail"] as string;
            ViewBag.Resent = TempData["Resent"] as bool? == true;
            return View();
        }

        /// <summary>從信裡的連結進來，權杖有效才顯示設定新密碼的表單。</summary>
        [HttpGet]
        public async Task<ActionResult> ResetPassword(int? uid, string token)
        {
            // 網址裡有權杖，不關掉的話頁面載入外部字型時可能把網址帶出去
            Response.AppendHeader("Referrer-Policy", "no-referrer");

            AppUser user = await FindResetUserAsync(uid, token);
            if (user == null)
            {
                return View("ResetPasswordInvalid");
            }

            ViewBag.MaskedEmail = MaskEmail(user.Email);
            return View(new ResetPasswordViewModel { Uid = user.Id, Token = token });
        }

        /// <summary>再驗一次權杖，換新密碼，作廢權杖並登出所有裝置。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            Response.AppendHeader("Referrer-Policy", "no-referrer");

            // 表單上的 Uid 和 Token 可以被改，只信資料庫比對的結果
            AppUser user = await FindResetUserAsync(model.Uid, model.Token);
            if (user == null)
            {
                return View("ResetPasswordInvalid");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.MaskedEmail = MaskEmail(user.Email);
                return View(model);
            }

            user.PasswordHash = passwordHasher.HashPassword(model.NewPassword);
            // 不清掉的話，同一個連結 1 小時內還能再改一次密碼
            user.PasswordResetTokenHash = null;
            user.PasswordResetTokenExpiresAt = null;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            // 所有裝置都會被登出，通知也要一起停
            db.PushSubscriptions.RemoveRange(await db.PushSubscriptions.Where(d => d.UserId == user.Id).ToListAsync());
            await db.SaveChangesAsync();

            AuthService.SignOut();
            return RedirectToAction("ResetPasswordDone");
        }

        /// <summary>顯示「密碼已更新」頁。</summary>
        [HttpGet]
        public ActionResult ResetPasswordDone()
        {
            return View();
        }

        private static string IssueVerificationToken(AppUser user, DateTime now)
        {
            string token = TokenHelper.CreateToken();
            user.EmailVerificationTokenHash = TokenHelper.Hash(token);
            user.EmailVerificationTokenExpiresAt = now.Add(VerificationLifetime);
            return token;
        }

        private static string MakeUserName(string googleName, string email)
        {
            string name = string.IsNullOrWhiteSpace(googleName) ? email.Substring(0, email.IndexOf('@')) : googleName.Trim();
            // 名稱欄位最多 20 字，超過的話存檔會失敗
            return name.Length > 20 ? name.Substring(0, 20) : name;
        }

        private ActionResult LoginProblem(string problem, string returnUrl)
        {
            ViewBag.Problem = problem;
            return View("Login", new LoginViewModel { ReturnUrl = returnUrl });
        }

        private async Task<AppUser> FindResetUserAsync(int? uid, string token)
        {
            if (uid == null || string.IsNullOrEmpty(token))
            {
                return null;
            }

            AppUser user = await db.Users.FindAsync(uid.Value);
            if (user == null || user.PasswordResetTokenHash == null
                || user.PasswordResetTokenExpiresAt == null || user.PasswordResetTokenExpiresAt <= DateTime.UtcNow)
            {
                return null;
            }

            return string.Equals(user.PasswordResetTokenHash, TokenHelper.Hash(token), StringComparison.Ordinal) ? user : null;
        }

        private void QueueResetEmail(AppUser user, string token)
        {
            string link = Url.Action("ResetPassword", "Account", new { uid = user.Id, token = token }, Request.Url.Scheme);
            string name = HttpUtility.HtmlEncode(user.UserName);
            string body =
                "<p>" + name + "，你好：</p>" +
                "<p>我們收到重設 TryLog 密碼的申請。請點下面的連結設定新密碼：</p>" +
                "<p><a href=\"" + HttpUtility.HtmlAttributeEncode(link) + "\">設定新密碼</a></p>" +
                "<p>連結 1 小時內有效，只能用一次。如果不是你申請的，不用理會這封信，密碼不會改變。</p>";
            string to = user.Email;
            EmailSender sender = emailSender;

            // 等寄完才回應的話，有帳號的 Email 會明顯比較慢，別人能從時間查出誰註冊過
            HostingEnvironment.QueueBackgroundWorkItem(ct => sender.SendAsync(to, "重設你的 TryLog 密碼", body));
        }

        private ActionResult RedirectToLocal(string returnUrl)
        {
            // 不檢查的話，?ReturnUrl=https://壞網站 可以在登入後把人導去釣魚頁
            if (Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        private async Task SendVerificationEmailAsync(AppUser user, string token)
        {
            string link = Url.Action("VerifyEmail", "Account", new { uid = user.Id, token = token }, Request.Url.Scheme);
            // 不編碼的話，使用者名稱可以在信裡塞進 HTML 標籤
            string name = HttpUtility.HtmlEncode(user.UserName);
            string body =
                "<p>" + name + "，你好：</p>" +
                "<p>謝謝你註冊 TryLog。請點下面的連結驗證 Email，驗證後就能開始第一個實驗。</p>" +
                "<p><a href=\"" + HttpUtility.HtmlAttributeEncode(link) + "\">驗證我的 Email</a></p>" +
                "<p>連結 24 小時內有效。如果你沒有註冊 TryLog，不用理會這封信。</p>";

            await emailSender.SendAsync(user.Email, "請驗證你的 TryLog Email", body);
        }

        private static string MaskEmail(string email)
        {
            int at = email.IndexOf('@');
            if (at <= 1)
            {
                return email;
            }

            return email.Substring(0, 1) + "***" + email.Substring(at);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels.Account;

namespace TryLog.Controllers
{
    /// <summary>
    /// 帳號相關頁面：登入、註冊、驗證 Email。
    /// 全站預設要登入，這裡是給沒登入的人用的，不開放匿名會變成無限轉址。
    /// </summary>
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private static readonly TimeSpan VerificationLifetime = TimeSpan.FromHours(24);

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
            return View(new LoginViewModel { ReturnUrl = returnUrl });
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

            string token = TokenHelper.CreateToken();

            // 覆蓋時每個欄位都要重設，否則舊帳號的密碼和權杖還能用

            user.UserName = model.UserName;
            user.PasswordHash = passwordHasher.HashPassword(model.Password);
            user.TimeZone = TimeZoneHelper.ToWindowsId(model.TimeZone);
            user.IsEmailVerified = false;
            user.EmailVerificationTokenHash = TokenHelper.Hash(token);
            user.EmailVerificationTokenExpiresAt = now.Add(VerificationLifetime);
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

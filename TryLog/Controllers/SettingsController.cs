using System;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;
using System.Web.Security;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels;
using TryLog.ViewModels.Settings;

namespace TryLog.Controllers
{
    /// <summary>
    /// 手機的設定頁，還有設定的存檔：顯示名稱、頭貼顏色、明暗主題、時區、密碼、刪除帳號。
    /// 電腦的設定視窗每一頁都能打開，所以存檔只收 fetch 送來的小更新，不換頁。
    /// </summary>
    public class SettingsController : AppController
    {
        // 對應 app.css 的 .av-0～.av-8，0 是預設
        private const byte MaxAvatarColor = 8;

        private readonly PasswordHasher passwordHasher = new PasswordHasher();

        /// <summary>手機的設定頁，內容跟電腦的設定視窗共用。</summary>
        public ActionResult Index()
        {
            return View((LayoutUserViewModel)ViewBag.LayoutUser);
        }

        /// <summary>改顯示名稱，回傳存好的名稱和頭貼上的字。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SaveUserName(UserNameForm form)
        {
            if (!ModelState.IsValid)
            {
                return Rejected(ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).First());
            }

            CurrentUser.UserName = form.UserName.Trim();
            await db.SaveChangesAsync();
            var saved = new LayoutUserViewModel { UserName = CurrentUser.UserName };
            return Json(new { userName = saved.UserName, initial = saved.Initial });
        }

        /// <summary>改頭貼顏色，只收 0～8。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SaveAvatarColor(byte? color)
        {
            // 不擋的話，存進沒有樣式的編號，頭貼會變回預設色，看起來像沒存到
            if (color == null || color > MaxAvatarColor)
            {
                return Rejected("沒有這個顏色");
            }

            CurrentUser.AvatarColor = color.Value;
            await db.SaveChangesAsync();
            return new HttpStatusCodeResult(HttpStatusCode.NoContent);
        }

        /// <summary>改明暗主題：跟著裝置、淺色、深色。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SaveTheme(ThemeName? theme)
        {
            // 送 99 這種數字也能轉成 enum，要再確認真的有這個選項
            if (theme == null || !Enum.IsDefined(typeof(ThemeName), theme.Value))
            {
                return Rejected("沒有這個外觀選項");
            }

            CurrentUser.Theme = theme.Value;
            await db.SaveChangesAsync();
            return new HttpStatusCodeResult(HttpStatusCode.NoContent);
        }

        /// <summary>改時區，明天才生效；回傳選到的時區和生效日期（取消更改時沒有日期）。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SaveTimeZone(string timeZone)
        {
            string windowsId = TimeZoneHelper.FindWindowsId(timeZone);
            if (windowsId == null)
            {
                return Rejected("認不得這個時區，請換一個");
            }

            DateTime utcNow = DateTime.UtcNow;
            TimeZoneHelper.ChangeTimeZone(CurrentUser, windowsId, utcNow);
            await db.SaveChangesAsync();

            TimeZoneSettingViewModel setting = TimeZoneHelper.BuildSetting(CurrentUser, utcNow);
            return Json(new
            {
                id = setting.SelectedId,
                name = setting.Options.First(o => o.Id == setting.SelectedId).Name,
                effectiveDate = setting.PendingEffectiveDate?.ToString("M'/'d", CultureInfo.InvariantCulture)
            });
        }

        /// <summary>改密碼：這台保持登入，其他裝置下一次請求會被登出，通知也一起停；endpoint 是這台的訂閱。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ChangePassword(ChangePasswordForm form, string endpoint)
        {
            if (CurrentUser.PasswordHash == null)
            {
                return Rejected("你用 Google 登入，沒有設定密碼");
            }

            // 目前的密碼先查，不對就不說新密碼有什麼問題
            string error = FirstError("CurrentPassword");
            if (error == null && !passwordHasher.VerifyPassword(form.CurrentPassword, CurrentUser.PasswordHash))
            {
                error = "目前的密碼不正確";
            }
            error = error ?? FirstError("NewPassword") ?? FirstError("ConfirmPassword");
            if (error != null)
            {
                return Rejected(error);
            }

            CurrentUser.PasswordHash = passwordHasher.HashPassword(form.NewPassword);
            // 不清掉的話，之前寄出的重設連結還能把密碼再改掉
            CurrentUser.PasswordResetTokenHash = null;
            CurrentUser.PasswordResetTokenExpiresAt = null;
            CurrentUser.SecurityStamp = Guid.NewGuid().ToString("N");
            db.PushSubscriptions.RemoveRange(await db.PushSubscriptions
                .Where(d => d.UserId == CurrentUser.Id && d.Endpoint != endpoint)
                .ToListAsync());
            await db.SaveChangesAsync();

            // 不重發 Cookie 的話，這台自己也會因為 SecurityStamp 對不上被登出
            bool rememberMe = ((FormsIdentity)User.Identity).Ticket.IsPersistent;
            AuthService.SignIn(HttpContext, CurrentUser, rememberMe);
            return new HttpStatusCodeResult(HttpStatusCode.NoContent);
        }

        /// <summary>刪除帳號和所有紀錄；確認內容不對就不刪。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteAccount(DeleteAccountForm form)
        {
            string confirmation = form.Confirmation ?? string.Empty;
            if (CurrentUser.PasswordHash != null)
            {
                if (!passwordHasher.VerifyPassword(confirmation, CurrentUser.PasswordHash))
                {
                    return Rejected("密碼不正確");
                }
            }
            else if (!string.Equals(confirmation.Trim(), CurrentUser.Email, StringComparison.OrdinalIgnoreCase))
            {
                return Rejected("Email 不正確");
            }

            int userId = CurrentUser.Id;
            // 其他 8 張表都設了串聯刪除，刪使用者就會一起刪，要嘛全部成功、要嘛全部不變
            db.Users.Remove(CurrentUser);
            await db.SaveChangesAsync();

            // 資料庫刪成功才刪照片，失敗的話照片還在
            new PhotoService().DeleteUserFolder(userId);
            AuthService.SignOut();
            TempData["AccountDeleted"] = true;
            return new HttpStatusCodeResult(HttpStatusCode.NoContent);
        }

        private string FirstError(string field)
        {
            ModelState state;
            return ModelState.TryGetValue(field, out state) && state.Errors.Count > 0 ? state.Errors[0].ErrorMessage : null;
        }

        private ActionResult Rejected(string message)
        {
            Response.StatusCode = (int)HttpStatusCode.BadRequest;
            // 不設的話，IIS 會把 400 換成它自己的錯誤頁，前端就拿不到訊息
            Response.TrySkipIisCustomErrors = true;
            return Content(message, "text/plain");
        }
    }
}

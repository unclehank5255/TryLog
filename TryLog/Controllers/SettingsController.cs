using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels;
using TryLog.ViewModels.Settings;

namespace TryLog.Controllers
{
    /// <summary>
    /// 設定視窗的存檔：顯示名稱、明暗主題、時區。
    /// 視窗每一頁都能打開，所以只收 fetch 送來的小更新，不換頁。
    /// </summary>
    public class SettingsController : AppController
    {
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

        private ActionResult Rejected(string message)
        {
            Response.StatusCode = (int)HttpStatusCode.BadRequest;
            // 不設的話，IIS 會把 400 換成它自己的錯誤頁，前端就拿不到訊息
            Response.TrySkipIisCustomErrors = true;
            return Content(message, "text/plain");
        }
    }
}

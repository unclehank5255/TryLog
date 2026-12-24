using System;
using System.Linq;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels;

namespace TryLog.Controllers
{
    /// <summary>
    /// 登入後各頁 Controller 的父類別：準備資料庫連線和目前的使用者。
    /// 每一頁的側邊欄都要使用者資料，放在這裡就不用每個 Action 重寫。
    /// </summary>
    public abstract class AppController : Controller
    {
        protected readonly TryLogContext db = new TryLogContext();

        protected AppUser CurrentUser { get; private set; }

        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            int? userId = AuthService.GetUserId(User);
            CurrentUser = userId == null ? null : db.Users.SingleOrDefault(u => u.Id == userId.Value);
            if (CurrentUser == null)
            {
                // 檢查完登入之後帳號才被刪掉的話，這裡會拿不到人
                filterContext.Result = new HttpUnauthorizedResult();
                return;
            }

            ViewBag.LayoutUser = new LayoutUserViewModel
            {
                UserName = CurrentUser.UserName,
                Email = CurrentUser.Email,
                AvatarColor = CurrentUser.AvatarColor,
                Theme = CurrentUser.Theme,
                HasPassword = CurrentUser.PasswordHash != null,
                PushPublicKey = PushService.PublicKey,
                IsReminderEnabled = ReminderScheduler.IsEnabled,
                TimeZone = TimeZoneHelper.BuildSetting(CurrentUser, DateTime.UtcNow)
            };
            base.OnActionExecuting(filterContext);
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

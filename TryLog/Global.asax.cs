using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using TryLog.Service;

namespace TryLog
{
    /// <summary>
    /// 網站進入點：啟動時註冊篩選器、路由和自動提醒，每個請求檢查 SecurityStamp，出錯時寫紀錄。
    /// 不檢查的話，改密碼或停權後，其他裝置的舊 Cookie 還能用 14 天。
    /// </summary>
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            ReminderScheduler.Start();
        }

        protected void Application_End()
        {
            ReminderScheduler.Stop();
        }

        protected void Application_PostAuthenticateRequest(object sender, EventArgs e)
        {
            // 放在 BeginRequest 的話 Cookie 還沒解開，拿不到 User
            AuthService.ValidateSecurityStamp(Context);
        }

        protected void Application_Error(object sender, EventArgs e)
        {
            Exception error = Server.GetLastError();
            ErrorLog.Write(error, Request);
            // Web.config 把 customErrors 改成 Off 時，保留 ASP.NET 的詳細錯誤頁，方便除錯
            if (!Context.IsCustomErrorEnabled)
            {
                return;
            }

            // 只回狀態碼，畫面由 Web.config 的 httpErrors 換成 ErrorPages 裡的靜態頁
            var httpError = error as HttpException;
            int status = httpError != null && httpError.GetHttpCode() < 500 ? 404 : 500;
            Server.ClearError();
            Response.Clear();
            Response.StatusCode = status;
            Response.TrySkipIisCustomErrors = false;
            // 不結束的話，檢查登入時出錯，請求還會繼續跑到 Controller
            CompleteRequest();
        }
    }
}

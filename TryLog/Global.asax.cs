using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using TryLog.Service;

namespace TryLog
{
    /// <summary>
    /// 網站進入點：啟動時註冊篩選器和路由，每個請求檢查 SecurityStamp。
    /// 不檢查的話，改密碼或停權後，其他裝置的舊 Cookie 還能用 14 天。
    /// </summary>
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
        }

        protected void Application_PostAuthenticateRequest(object sender, EventArgs e)
        {
            // 放在 BeginRequest 的話 Cookie 還沒解開，拿不到 User
            AuthService.ValidateSecurityStamp(Context);
        }
    }
}

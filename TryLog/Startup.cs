using System;
using System.Configuration;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Owin;
using Microsoft.Owin.Host.SystemWeb;
using Microsoft.Owin.Security;
using Microsoft.Owin.Security.Cookies;
using Microsoft.Owin.Security.Google;
using Owin;

[assembly: OwinStartup(typeof(TryLog.Startup))]

namespace TryLog
{
    /// <summary>
    /// OWIN 只負責「跳去 Google、帶著身分回來」這一段；登入 Cookie 還是由 AuthService 發。
    /// Google 回來的身分先放在 5 分鐘的暫存 Cookie，AccountController 讀完就刪。
    /// </summary>
    public class Startup
    {
        public const string ExternalAuthenticationType = "External";
        public const string GoogleAuthenticationType = "Google";
        public const string EmailVerifiedClaim = "email_verified";

        private const string GoogleCallbackPath = "/signin-google";
        private const string FailedPath = "/Account/GoogleCallback?error=failed";
        private static readonly TimeSpan ExternalCookieLifetime = TimeSpan.FromMinutes(5);
        private static readonly string ClientId = ConfigurationManager.AppSettings["Google:ClientId"];
        private static readonly string ClientSecret = ConfigurationManager.AppSettings["Google:ClientSecret"];

        /// <summary>兩個設定都有填，才能用 Google 登入。</summary>
        public static bool IsGoogleConfigured
        {
            get { return !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret); }
        }

        /// <summary>網站啟動時由 OWIN 呼叫，設定暫存 Cookie 和 Google。</summary>
        public void Configuration(IAppBuilder app)
        {
            // 沒填就不裝：Google 套件缺設定會丟例外，整個網站都打不開
            if (!IsGoogleConfigured)
            {
                return;
            }

            // OWIN 預設直接寫標頭，會被 System.Web 的 Cookie 蓋掉；改成兩邊都寫 Response.Cookies
            var cookieManager = new SystemWebChunkingCookieManager();

            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = ExternalAuthenticationType,
                // Passive：不去動目前的登入身分，那是 FormsAuthentication 的事
                AuthenticationMode = AuthenticationMode.Passive,
                CookieName = ".TryLogExternal",
                CookieHttpOnly = true,
                CookieSecure = CookieSecureOption.Always,
                CookieSameSite = SameSiteMode.Lax,
                CookieManager = cookieManager,
                ExpireTimeSpan = ExternalCookieLifetime,
                SlidingExpiration = false
            });

            app.Use(RedirectWhenFailedAsync);

            app.UseGoogleAuthentication(new GoogleOAuth2AuthenticationOptions
            {
                AuthenticationType = GoogleAuthenticationType,
                ClientId = ClientId,
                ClientSecret = ClientSecret,
                CallbackPath = new PathString(GoogleCallbackPath),
                SignInAsAuthenticationType = ExternalAuthenticationType,
                CookieManager = cookieManager,
                Provider = new GoogleOAuth2AuthenticationProvider { OnAuthenticated = KeepEmailVerifiedAsync }
            });
        }

        // state 壞掉或過期時，Google 套件只回 500，使用者會卡在錯誤頁
        private static async Task RedirectWhenFailedAsync(IOwinContext context, Func<Task> next)
        {
            await next();
            if (context.Request.Path == new PathString(GoogleCallbackPath) && context.Response.StatusCode == 500)
            {
                context.Response.Redirect(context.Request.PathBase + FailedPath);
            }
        }

        // 套件不會自己帶出「Email 驗證過沒」，登入規則要靠它
        private static Task KeepEmailVerifiedAsync(GoogleOAuth2AuthenticatedContext context)
        {
            bool isVerified = (bool?)context.User["verified_email"] ?? (bool?)context.User["email_verified"] ?? false;
            context.Identity.AddClaim(new Claim(EmailVerifiedClaim, isVerified ? "true" : "false"));
            return Task.CompletedTask;
        }
    }
}

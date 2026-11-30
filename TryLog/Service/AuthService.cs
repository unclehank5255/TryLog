using System;
using System.Globalization;
using System.Linq;
using System.Security.Principal;
using System.Web;
using System.Web.Security;
using TryLog.Models;

namespace TryLog.Service
{
    /// <summary>
    /// 發登入 Cookie，並在每個請求檢查 SecurityStamp。
    /// 密碼和 Google 登入共用這裡，改密碼或停權時才能讓所有裝置一起登出。
    /// </summary>
    public static class AuthService
    {
        private const int TicketVersion = 1;
        private static readonly TimeSpan TicketLifetime = TimeSpan.FromDays(14);

        /// <summary>發登入 Cookie；rememberMe 為 true 時保存 14 天，false 時關掉瀏覽器就失效。</summary>
        public static void SignIn(HttpContextBase context, AppUser user, bool rememberMe)
        {
            DateTime now = DateTime.Now;
            var ticket = new FormsAuthenticationTicket(
                TicketVersion,
                user.Id.ToString(CultureInfo.InvariantCulture),
                now,
                now.Add(TicketLifetime),
                rememberMe,
                user.SecurityStamp,
                FormsAuthentication.FormsCookiePath);

            var cookie = new HttpCookie(FormsAuthentication.FormsCookieName, FormsAuthentication.Encrypt(ticket))
            {
                HttpOnly = true,
                Secure = FormsAuthentication.RequireSSL,
                Path = FormsAuthentication.FormsCookiePath,
                // Lax 讓別的網站送來的 POST 不帶這個 Cookie
                SameSite = SameSiteMode.Lax
            };

            if (rememberMe)
            {
                cookie.Expires = ticket.Expiration;
            }

            context.Response.Cookies.Add(cookie);
        }

        /// <summary>清掉這個瀏覽器的登入 Cookie（只登出目前裝置）。</summary>
        public static void SignOut()
        {
            FormsAuthentication.SignOut();
        }

        /// <summary>從目前登入的使用者取出資料庫的 User.Id；沒登入回傳 null。</summary>
        public static int? GetUserId(IPrincipal user)
        {
            if (user == null || user.Identity == null || !user.Identity.IsAuthenticated)
            {
                return null;
            }

            int userId;
            return int.TryParse(user.Identity.Name, NumberStyles.None, CultureInfo.InvariantCulture, out userId) ? userId : (int?)null;
        }

        /// <summary>SecurityStamp 和資料庫不符時，把這個請求當成沒登入。</summary>
        public static void ValidateSecurityStamp(HttpContext context)
        {
            var identity = context.User == null ? null : context.User.Identity as FormsIdentity;
            if (identity == null || !identity.IsAuthenticated)
            {
                return;
            }

            int? userId = GetUserId(context.User);
            string cookieStamp = identity.Ticket.UserData;

            if (userId == null || string.IsNullOrEmpty(cookieStamp) || !StampMatches(userId.Value, cookieStamp))
            {
                FormsAuthentication.SignOut();
                // 只刪 Cookie 的話，這次請求仍然算已登入
                context.User = new GenericPrincipal(new GenericIdentity(string.Empty), new string[0]);
            }
        }

        private static bool StampMatches(int userId, string cookieStamp)
        {
            using (var db = new TryLogContext())
            {
                string currentStamp = db.Users
                    .Where(u => u.Id == userId)
                    .Select(u => u.SecurityStamp)
                    .FirstOrDefault();

                return !string.IsNullOrEmpty(currentStamp)
                    && string.Equals(cookieStamp, currentStamp, StringComparison.Ordinal);
            }
        }
    }
}

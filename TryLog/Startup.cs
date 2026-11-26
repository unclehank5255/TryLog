using Microsoft.Owin;
using Microsoft.Owin.Security.Cookies;
using Owin;
using System;
using System.Data.Entity;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using TryLog.Models;

[assembly: OwinStartup(typeof(TryLog.Startup))]

namespace TryLog
{
    public class Startup
    {
        public const string CookieAuthenticationType = "ApplicationCookie";
        public const string SecurityStampClaimType = "TryLog.SecurityStamp";
        public void Configuration(IAppBuilder app)
        {
            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = CookieAuthenticationType,
                LoginPath = new PathString("/Account/Login"),
                ExpireTimeSpan = TimeSpan.FromDays(14),
                SlidingExpiration = true,
                Provider = new CookieAuthenticationProvider
                {
                    OnValidateIdentity = ValidateSecurityStampAsync
                }
            });
        }

        private static async Task ValidateSecurityStampAsync(CookieValidateIdentityContext context)
        {
            var identity = context.Identity;
            if (identity == null || !identity.IsAuthenticated)
            {
                return;
            }

            string userIdValue = identity.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            string cookieStamp = identity.FindFirst(SecurityStampClaimType)?.Value;

            if (!int.TryParse(userIdValue, out int userId) || string.IsNullOrEmpty(cookieStamp))
            {
                context.RejectIdentity();
                context.OwinContext.Authentication.SignOut(CookieAuthenticationType);
                return;
            }

            using (var db = new TryLogContext())
            {
                var currentStamp = await db.Users
                    .Where(u => u.Id == userId)
                    .Select(u => u.SecurityStamp)
                    .FirstOrDefaultAsync();

                if (string.IsNullOrEmpty(currentStamp) || !string.Equals(cookieStamp, currentStamp, StringComparison.Ordinal))
                {
                    context.RejectIdentity();
                    context.OwinContext.Authentication.SignOut(CookieAuthenticationType);
                }
            }
        }
    }
}

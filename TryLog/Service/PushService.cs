using System;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Newtonsoft.Json;
using PushSubscription = TryLog.Models.PushSubscription;

namespace TryLog.Service
{
    /// <summary>發送一則通知的結果。</summary>
    public enum PushResult
    {
        Sent,
        /// <summary>裝置已經取消訂閱，那筆資料要刪掉。</summary>
        Gone,
        Failed
    }

    /// <summary>
    /// 把通知加密後交給瀏覽器廠商的推播服務，再由它傳到裝置。
    /// 要送去的網址是瀏覽器給的，不檢查的話，別人能叫伺服器連到任何地方。
    /// </summary>
    public class PushService
    {
        private const int PublicKeyBytes = 65;
        private const int AuthBytes = 16;
        private const int TimeToLiveSeconds = 60 * 60;
        private static readonly string[] AllowedHosts =
        {
            "fcm.googleapis.com",
            ".push.services.mozilla.com",
            ".notify.windows.com",
            ".push.apple.com"
        };

        // 不跟著轉址：檢查過的網址可以再轉到內部網路
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        private static readonly string ConfiguredPublicKey = ConfigurationManager.AppSettings["WebPush:PublicKey"];
        private static readonly string PrivateKey = ConfigurationManager.AppSettings["WebPush:PrivateKey"];
        private static readonly string ContactEmail = ConfigurationManager.AppSettings["WebPush:ContactEmail"];

        /// <summary>瀏覽器訂閱時要用的公鑰；設定沒填完整就是 null，代表不能開通知。</summary>
        public static string PublicKey
        {
            get
            {
                bool isConfigured = !string.IsNullOrWhiteSpace(ConfiguredPublicKey)
                    && !string.IsNullOrWhiteSpace(PrivateKey)
                    && !string.IsNullOrWhiteSpace(ContactEmail);
                return isConfigured ? ConfiguredPublicKey.Trim() : null;
            }
        }

        /// <summary>只收 https 而且是已知推播服務的網址。</summary>
        public static bool IsAllowedEndpoint(string endpoint)
        {
            Uri uri;
            // 只收一般 ASCII：有些 Unicode 字元連線時會被轉成「.」或「/」，網域會變成另一個
            if (string.IsNullOrEmpty(endpoint) || endpoint.Any(c => c <= ' ' || c > '~') || !Uri.TryCreate(endpoint, UriKind.Absolute, out uri))
            {
                return false;
            }
            return uri.Scheme == Uri.UriSchemeHttps
                && uri.IsDefaultPort
                && uri.UserInfo.Length == 0
                && AllowedHosts.Any(host => host[0] == '.'
                    ? uri.Host.EndsWith(host, StringComparison.OrdinalIgnoreCase)
                    : uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>檢查瀏覽器給的兩把金鑰長度對不對。</summary>
        public static bool AreKeysValid(string p256dh, string auth)
        {
            return HasLength(p256dh, PublicKeyBytes) && HasLength(auth, AuthBytes);
        }

        /// <summary>從 User-Agent 判斷裝置名稱，例如「Chrome・Windows」。</summary>
        public static string DeviceNameOf(string userAgent)
        {
            string agent = userAgent ?? string.Empty;
            // Edge、Opera 的 User-Agent 也寫著 Chrome，Chrome 也寫著 Safari，所以順序不能換
            string browser = FirstMatch(agent, "瀏覽器", "Edg=Edge", "OPR/=Opera", "SamsungBrowser=Samsung Internet",
                "Firefox=Firefox", "FxiOS=Firefox", "CriOS=Chrome", "Chrome=Chrome", "Safari=Safari");
            string system = FirstMatch(agent, "其他裝置", "iPhone=iPhone", "iPad=iPad", "Android=Android",
                "Windows=Windows", "Macintosh=Mac", "CrOS=ChromeOS", "Linux=Linux");
            return browser + "・" + system;
        }

        /// <summary>發一則通知到一台裝置；失敗不丟例外，由回傳值說明結果。</summary>
        public async Task<PushResult> SendAsync(PushSubscription device, string title, string body)
        {
            // 存進資料庫前檢查過，連線前再查一次
            if (PublicKey == null || !IsAllowedEndpoint(device.Endpoint))
            {
                return PushResult.Failed;
            }

            try
            {
                using (var authentication = new VapidAuthentication(PublicKey, PrivateKey.Trim()) { Subject = "mailto:" + ContactEmail.Trim() })
                {
                    var client = new PushServiceClient(Http) { DefaultAuthentication = authentication, AutoRetryAfter = false };
                    var target = new Lib.Net.Http.WebPush.PushSubscription { Endpoint = device.Endpoint };
                    target.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
                    target.SetKey(PushEncryptionKeyName.Auth, device.Auth);
                    var message = new PushMessage(JsonConvert.SerializeObject(new { title, body }))
                    {
                        TimeToLive = TimeToLiveSeconds,
                        Urgency = PushMessageUrgency.High
                    };
                    await client.RequestPushMessageDeliveryAsync(target, message);
                    return PushResult.Sent;
                }
            }
            catch (PushServiceClientException error)
                when (error.StatusCode == HttpStatusCode.NotFound || error.StatusCode == HttpStatusCode.Gone)
            {
                return PushResult.Gone;
            }
            catch (Exception error)
            {
                // 網址等於這台裝置的通行證，只記網域
                var refused = error as PushServiceClientException;
                Trace.TraceError("推播發送失敗：{0} {1} {2}", new Uri(device.Endpoint).Host, error.GetType().Name,
                    refused == null ? null : (int?)refused.StatusCode);
                return PushResult.Failed;
            }
        }

        private static bool HasLength(string key, int bytes)
        {
            try
            {
                byte[] decoded = string.IsNullOrEmpty(key) ? null : HttpServerUtility.UrlTokenDecode(key + (4 - key.Length % 4) % 4);
                return decoded != null && decoded.Length == bytes;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static string FirstMatch(string agent, string fallback, params string[] rules)
        {
            return rules.Select(rule => rule.Split('='))
                .Where(pair => agent.IndexOf(pair[0], StringComparison.Ordinal) >= 0)
                .Select(pair => pair[1])
                .FirstOrDefault() ?? fallback;
        }
    }
}

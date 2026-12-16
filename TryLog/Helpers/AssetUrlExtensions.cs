using System;
using System.IO;
using System.Security.Cryptography;
using System.Web;
using System.Web.Caching;
using System.Web.Hosting;
using System.Web.Mvc;

namespace TryLog
{
    /// <summary>
    /// 專案自己的 CSS、JS 網址加上版本號（檔案內容的雜湊）。
    /// 內容一改網址就跟著變，瀏覽器才不會一直用快取裡的舊檔。
    /// </summary>
    public static class AssetUrlExtensions
    {
        /// <summary>回傳帶版本號的網址，例如 /Content/goal.css?v=1a2b3c4d。</summary>
        public static string Asset(this UrlHelper url, string path)
        {
            string cacheKey = "asset-version:" + path;
            string version = HttpRuntime.Cache[cacheKey] as string;
            if (version == null)
            {
                string physical = HostingEnvironment.MapPath(path);
                if (physical == null || !File.Exists(physical))
                {
                    // 找不到檔案就照原本的網址，不要讓整頁壞掉
                    return url.Content(path);
                }

                // 先建立監看再讀檔，讀檔途中被改也會被清掉
                var dependency = new CacheDependency(physical);
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(physical))
                {
                    byte[] hash = sha.ComputeHash(stream);
                    version = BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
                }
                // 檔案一被改，這筆就被清掉，下次請求重新算
                HttpRuntime.Cache.Insert(cacheKey, version, dependency);
            }
            return url.Content(path) + "?v=" + version;
        }
    }
}

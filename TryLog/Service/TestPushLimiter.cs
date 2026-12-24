using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Caching;

namespace TryLog.Service
{
    /// <summary>
    /// 限制每個人傳送測試通知的次數：每分鐘 1 次、每小時 5 次。
    /// 記在記憶體就好，不用為了測試按鈕多一張表；網站重啟會重新算。
    /// </summary>
    public static class TestPushLimiter
    {
        private const int MaxPerHour = 5;
        private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan Window = TimeSpan.FromHours(1);
        private static readonly object Gate = new object();

        /// <summary>可以傳就記下這一次並回傳 null；不行就回傳原因。</summary>
        public static string TryUse(int userId, DateTime utcNow)
        {
            string key = "test-push:" + userId;
            // 不鎖的話，同時送很多個請求，每個都會以為還沒傳過
            lock (Gate)
            {
                var recent = ((List<DateTime>)MemoryCache.Default.Get(key) ?? new List<DateTime>())
                    .Where(time => utcNow - time < Window)
                    .ToList();
                if (recent.Count > 0 && utcNow - recent.Last() < Cooldown)
                {
                    return "剛剛傳過了，請 1 分鐘後再試";
                }
                if (recent.Count >= MaxPerHour)
                {
                    return "這個小時已經傳了 " + MaxPerHour + " 次，請晚點再試";
                }

                recent.Add(utcNow);
                MemoryCache.Default.Set(key, recent, DateTimeOffset.UtcNow.Add(Window));
                return null;
            }
        }
    }
}

using System;
using System.Data.Entity;
using System.Data.Entity.SqlServer;
using System.Diagnostics;
using System.Web;

namespace TryLog.Models
{
    /// <summary>
    /// EF 的全域設定，EF 會自己找到這個類別套用到所有 TryLogContext。
    /// Azure SQL 免費版閒置會暫停，第一次連線會失敗（錯誤 40613），要重試到它醒來。
    /// </summary>
    public class TryLogDbConfiguration : DbConfiguration
    {
        /// <summary>連線和指令都用 WakeUpExecutionStrategy 重試，並關掉自動建資料庫（用 migration 建）。</summary>
        public TryLogDbConfiguration()
        {
            SetExecutionStrategy("System.Data.SqlClient", () => new WakeUpExecutionStrategy());
            // EF 預設會在資料庫不存在時自動建一個；連不上時它會誤判成不存在，又多花幾十秒去建
            SetDatabaseInitializer<TryLogContext>(null);
        }
    }

    /// <summary>
    /// SqlAzureExecutionStrategy 加上總時間上限；只重試暫時性錯誤，唯一索引重複這類錯誤照舊馬上丟出。
    /// 時間是整個請求共用的：EF 第一次啟動會連好幾次資料庫，各算各的會拖到好幾分鐘。
    /// </summary>
    public class WakeUpExecutionStrategy : SqlAzureExecutionStrategy
    {
        private const int MaxRetryCount = 10;
        private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(10);
        // 加上最後一次連線逾時 30 秒，要小於 ASP.NET 預設的請求上限 110 秒
        private static readonly TimeSpan RetryWindow = TimeSpan.FromSeconds(75);

        private static readonly object ElapsedKey = new object();

        private readonly Stopwatch elapsed = GetRequestStopwatch();

        /// <summary>每個資料庫動作最多重試 10 次，間隔最多 10 秒。</summary>
        public WakeUpExecutionStrategy() : base(MaxRetryCount, MaxDelay)
        {
        }

        /// <summary>算出下次重試前要等多久；這個請求已經等超過 75 秒就回傳 null，不再重試。</summary>
        protected override TimeSpan? GetNextDelay(Exception lastException)
        {
            TimeSpan? delay = base.GetNextDelay(lastException);
            return delay == null || elapsed.Elapsed + delay.Value > RetryWindow ? null : delay;
        }

        private static Stopwatch GetRequestStopwatch()
        {
            HttpContext context = HttpContext.Current;
            // 用 Update-Database 之類的工具執行時沒有請求
            if (context == null)
            {
                return Stopwatch.StartNew();
            }

            var stopwatch = context.Items[ElapsedKey] as Stopwatch;
            if (stopwatch == null)
            {
                stopwatch = Stopwatch.StartNew();
                context.Items[ElapsedKey] = stopwatch;
            }

            return stopwatch;
        }
    }
}

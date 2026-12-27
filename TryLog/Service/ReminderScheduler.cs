using System;
using System.Configuration;
using Hangfire;
using Hangfire.SqlServer;

namespace TryLog.Service
{
    /// <summary>
    /// 自動提醒的開關和 Hangfire 的啟動、停止。
    /// 免費方案的 CPU 和資料庫額度不夠每分鐘查一次，所以要能用設定關掉；關著時完全不碰 Hangfire。
    /// </summary>
    public static class ReminderScheduler
    {
        private const string JobId = "goal-reminders";
        private static BackgroundJobServer server;

        /// <summary>自動提醒有沒有開；沒設定、推播金鑰沒填、啟動失敗都算關，畫面的說明也跟著這個值換。</summary>
        public static bool IsEnabled { get; private set; } = IsTurnedOn() && PushService.PublicKey != null;

        /// <summary>開關開著時，啟動每分鐘檢查一次的排程；第一次會在資料庫建 HangFire 自己的資料表。</summary>
        public static void Start()
        {
            if (!IsEnabled)
            {
                return;
            }

            try
            {
                GlobalConfiguration.Configuration
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseSqlServerStorage("TryLogContext", new SqlServerStorageOptions { QueuePollInterval = TimeSpan.FromSeconds(5) });
                RecurringJob.AddOrUpdate<ReminderJob>(JobId, job => job.RunAsync(null), Cron.Minutely(),
                    // 預設會把網站停掉時錯過的補跑一次
                    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });
                server = new BackgroundJobServer(new BackgroundJobServerOptions { WorkerCount = 1 });
            }
            catch (Exception error)
            {
                // 不接住的話，提醒啟動失敗會讓整個網站打不開
                IsEnabled = false;
                ErrorLog.Write(error, "啟動自動提醒");
            }
        }

        /// <summary>網站關閉前停掉排程，讓正在跑的那次收尾。</summary>
        public static void Stop()
        {
            server?.Dispose();
        }

        private static bool IsTurnedOn()
        {
            bool isOn;
            return bool.TryParse(ConfigurationManager.AppSettings["Reminder:IsEnabled"], out isOn) && isOn;
        }
    }
}

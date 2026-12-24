using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Hangfire;
using Hangfire.Server;
using Hangfire.Storage;
using TryLog.Models;

namespace TryLog.Service
{
    /// <summary>
    /// 每分鐘跑一次：找出提醒時間就是這一分鐘、今天還沒打卡的目標，傳通知到主人的每台裝置。
    /// 同一個目標一天最多一次，靠資料庫鎖和「提醒過了」的紀錄擋重複，兩個都存在 Hangfire 自己的資料表。
    /// </summary>
    public class ReminderJob
    {
        private const int LockWaitSeconds = 30;
        private static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan MarkLifetime = TimeSpan.FromDays(2);

        /// <summary>檢查一次並發送提醒；失敗不重試，那一分鐘就跳過。</summary>
        [DisableConcurrentExecution(LockWaitSeconds)]
        [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task RunAsync(PerformContext context)
        {
            // 用排進來的時間，不用現在的時間：晚幾秒才跑、跨到下一分鐘時，原本那一分鐘才不會漏掉
            DateTime scheduledAt = context.BackgroundJob.CreatedAt;
            if (DateTime.UtcNow - scheduledAt > MaxDelay)
            {
                return;
            }

            try
            {
                await RemindAsync(scheduledAt, context.Connection);
            }
            catch (Exception error)
            {
                ErrorLog.Write(error, "自動提醒");
                throw;
            }
        }

        private static async Task RemindAsync(DateTime utcNow, IStorageConnection storage)
        {
            using (var db = new TryLogContext())
            {
                List<Goal> goals = await db.Goals.AsNoTracking()
                    .Include(g => g.User)
                    .Include(g => g.Schedules)
                    .Where(g => g.ReminderTime != null && g.ArchivedAt == null
                        && g.User.BannedAt == null && g.User.PushSubscriptions.Any())
                    .ToListAsync();
                // 每個人的時區不同，查出來再比時間
                goals = goals.Where(g => IsThisMinute(g.ReminderTime.Value, TimeZoneHelper.GetLocalNow(g.User, utcNow))).ToList();
                if (goals.Count == 0)
                {
                    return;
                }

                List<int> goalIds = goals.Select(g => g.Id).ToList();
                List<int> userIds = goals.Select(g => g.UserId).Distinct().ToList();
                // 各時區的「這週」最早是 7 天前，多抓 1 天
                DateTime from = utcNow.Date.AddDays(-GoalCalendar.DaysInWeek - 1);
                ILookup<int, CheckIn> checkIns = (await db.CheckIns.AsNoTracking()
                    .Where(c => goalIds.Contains(c.GoalId) && c.Date >= from && c.Status != null)
                    .ToListAsync()).ToLookup(c => c.GoalId);
                ILookup<int, PushSubscription> devices = (await db.PushSubscriptions.AsNoTracking()
                    .Where(d => userIds.Contains(d.UserId))
                    .ToListAsync()).ToLookup(d => d.UserId);

                var push = new PushService();
                var sending = new List<Task<int?>>();
                foreach (Goal goal in goals)
                {
                    DateTime today = TimeZoneHelper.GetToday(goal.User, utcNow);
                    // 先記再發：反過來的話，發完還沒記就當機，會再提醒一次
                    if (NeedsReminder(goal, today, checkIns[goal.Id].ToList()) && TryMark(storage, goal.Id, today))
                    {
                        sending.AddRange(devices[goal.UserId].Select(device => SendAsync(push, device, goal.Name)));
                    }
                }

                int?[] goneIds = await Task.WhenAll(sending);
                await RemoveDevicesAsync(db, goneIds.OfType<int>().Distinct().ToList());
            }
        }

        private static bool IsThisMinute(TimeSpan reminderTime, DateTime localNow)
        {
            return reminderTime.Hours == localNow.Hour && reminderTime.Minutes == localNow.Minute;
        }

        /// <summary>今天有排、還沒記過；「一週 N 天」的目標這週做滿了就不用再提醒。</summary>
        private static bool NeedsReminder(Goal goal, DateTime today, List<CheckIn> checkIns)
        {
            GoalSchedule schedule = GoalCalendar.ScheduleOn(goal.Schedules, today);
            if (today < goal.StartDate || !GoalCalendar.IsScheduled(schedule, today) || checkIns.Any(c => c.Date == today))
            {
                return false;
            }

            DateTime weekStart = GoalCalendar.WeekStart(today);
            return schedule.FrequencyType != FrequencyType.DaysPerWeek
                || checkIns.Count(c => c.Date >= weekStart && c.Status == CheckInStatus.Done) < GoalCalendar.WeekTarget(goal, weekStart);
        }

        /// <summary>記下這個目標今天提醒過了；已經記過就回傳 false。</summary>
        private static bool TryMark(IStorageConnection storage, int goalId, DateTime today)
        {
            string key = "reminded:" + goalId + ":" + today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (storage.GetAllEntriesFromHash(key) != null)
            {
                return false;
            }

            using (var transaction = (JobStorageTransaction)storage.CreateWriteTransaction())
            {
                transaction.SetRangeInHash(key, new Dictionary<string, string> { { "At", DateTime.UtcNow.ToString("o") } });
                transaction.ExpireHash(key, MarkLifetime);
                transaction.Commit();
            }
            return true;
        }

        /// <summary>傳到一台裝置；裝置已經取消訂閱就回傳它的 Id，等一下刪掉。</summary>
        private static async Task<int?> SendAsync(PushService push, PushSubscription device, string goalName)
        {
            PushResult result = await push.SendAsync(device, goalName, "今天還沒打卡");
            return result == PushResult.Gone ? device.Id : (int?)null;
        }

        private static async Task RemoveDevicesAsync(TryLogContext db, List<int> ids)
        {
            if (ids.Count == 0)
            {
                return;
            }

            db.PushSubscriptions.RemoveRange(await db.PushSubscriptions.Where(d => ids.Contains(d.Id)).ToListAsync());
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // 使用者剛好自己移除了；沒刪到的下次提醒再刪
            }
        }
    }
}

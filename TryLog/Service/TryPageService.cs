using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using TryLog.Models;
using TryLog.ViewModels;
using TryLog.ViewModels.Trys;

namespace TryLog.Service
{
    /// <summary>
    /// 查 Try 頁要的資料並算好每一列的期間、點點和做到天數。
    /// 方法狀態不存，每次用日期和評估結果算，所以計算集中在這裡。
    /// </summary>
    public class TryPageService
    {
        /// <summary>沿用中的方法只看最近幾天（design.md 11/19）。</summary>
        public const int AdoptedWindowDays = 21;

        private readonly TryLogContext db;

        public TryPageService(TryLogContext db)
        {
            this.db = db;
        }

        /// <summary>組出 Try 頁的全部資料。</summary>
        public async Task<TryIndexViewModel> BuildIndexAsync(AppUser user, DateTime utcNow)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);

            List<Goal> goals = await LoadGoalsAsync(user.Id);
            ILookup<int, DayRecord> records = await LoadRecordsAsync(user.Id);

            List<NoMethodGoalViewModel> noMethodGoals = goals
                .Where(g => HasNoMethod(g, today))
                .Select(g => new NoMethodGoalViewModel
                {
                    Id = g.Id,
                    Name = g.Name,
                    TriedCount = g.Attempts.Count(a => a.StartDate <= today),
                    HasStarted = g.StartDate <= today,
                    StartDate = g.StartDate,
                    DayNumber = (today - g.StartDate).Days + 1
                })
                .ToList();

            List<TryRowViewModel> tries = goals
                .Where(g => !HasNoMethod(g, today))
                .Select(g => BuildTryRow(g, records[g.Id], today))
                .OrderBy(t => t.Status)
                .ThenBy(t => t.Status == StatusEnum.StillInUse ? 0 : t.EndDate.Ticks)
                .ToList();

            List<TryRowViewModel> running = tries.Where(t => t.Status == StatusEnum.InProgress).ToList();
            return new TryIndexViewModel
            {
                PendingEvaluation = tries.Count(t => t.Status == StatusEnum.PendingEvaluation),
                InProgress = tries.Count(t => t.Status != StatusEnum.PendingEvaluation),
                NoMethod = noMethodGoals.Count,
                SoonestDaysLeft = running.Count == 0 ? (int?)null : running.Min(t => t.DayCount),
                HasGoals = goals.Count > 0,
                Tries = tries,
                NoMethodGoals = noMethodGoals,
                Today = today,
                Choices = goals.Select(g => BuildChoice(g, today)).ToList()
            };
        }

        /// <summary>這個目標現在不能開新方法的原因；可以開就回傳 null。</summary>
        public static string BlockedReason(Goal goal, DateTime today)
        {
            if (goal.StartDate > today)
            {
                return goal.StartDate.Month + "/" + goal.StartDate.Day + " 才開始";
            }

            Attempt current = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            switch (GoalCalendar.StatusOf(current, today))
            {
                case MethodStatus.InProgress:
                    return "正在試：" + current.Content;
                case MethodStatus.Pending:
                    return "待評估：" + current.Content;
                default:
                    return null;
            }
        }

        private static NewTryChoiceViewModel BuildChoice(Goal goal, DateTime today)
        {
            Attempt last = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            DateTime scheduleDate = goal.StartDate > today ? goal.StartDate : today;
            return new NewTryChoiceViewModel
            {
                GoalId = goal.Id,
                Name = goal.Name,
                BlockedReason = BlockedReason(goal, today),
                IsAdopted = GoalCalendar.StatusOf(last, today) == MethodStatus.Adopted,
                NextAttemptNo = NextAttemptNo(goal),
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(goal.Schedules, scheduleDate)),
                LastMethodName = last?.Content,
                LastMinus = last?.Minus
            };
        }

        /// <summary>下一個方法的編號；今天取消的方法已經刪掉，不會佔號碼。</summary>
        public static int NextAttemptNo(Goal goal)
        {
            return goal.Attempts.Count == 0 ? 1 : goal.Attempts.Max(a => a.AttemptNo) + 1;
        }

        private Task<List<Goal>> LoadGoalsAsync(int userId)
        {
            // 名字交給資料庫排，才會照定序（筆畫）；C# 排出來的順序不一樣
            return db.Goals
                .AsNoTracking()
                .Include(g => g.Schedules)
                .Include(g => g.Attempts)
                .Where(g => g.UserId == userId && g.ArchivedAt == null)
                .OrderBy(g => g.Name)
                .ThenBy(g => g.Id)
                .ToListAsync();
        }

        private async Task<ILookup<int, DayRecord>> LoadRecordsAsync(int userId)
        {
            return (await db.CheckIns
                .Where(c => c.Goal.UserId == userId && c.Goal.ArchivedAt == null && c.Status != null)
                .Select(c => new DayRecord { GoalId = c.GoalId, Date = c.Date, Status = c.Status.Value })
                .ToListAsync())
                .ToLookup(c => c.GoalId);
        }

        private static TryRowViewModel BuildTryRow(Goal goal, IEnumerable<DayRecord> records, DateTime today)
        {
            Attempt method = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            StatusEnum status = MapStatus(GoalCalendar.StatusOf(method, today));
            Dictionary<DateTime, CheckInStatus> byDate = records.ToDictionary(r => r.Date, r => r.Status);

            var row = new TryRowViewModel
            {
                Id = method.Id,
                GoalId = goal.Id,
                GoalName = goal.Name,
                MethodName = method.Content,
                AttemptNo = method.AttemptNo,
                Status = status,
                StartDate = method.StartDate,
                EndDate = method.EndDate
            };

            DateTime from = method.StartDate;
            DateTime to = method.EndDate;
            switch (status)
            {
                case StatusEnum.InProgress:
                    row.DayCount = (method.EndDate - today).Days;
                    break;
                case StatusEnum.PendingEvaluation:
                    row.DayCount = (today - method.EndDate).Days;
                    break;
                default:
                    // 評估當天就是 EndDate，那天還算這輪；當天就沿用的話先從今天算第 1 天
                    row.AdoptedFrom = method.EndDate < today ? method.EndDate.AddDays(1) : today;
                    row.DayCount = (today - row.AdoptedFrom).Days + 1;
                    from = today.AddDays(-Math.Min(row.DayCount, AdoptedWindowDays) + 1);
                    to = today;
                    break;
            }

            row.Dots = Enumerable.Range(0, (to - from).Days + 1)
                .Select(i => DotStatusOf(byDate, from.AddDays(i), today))
                .ToList();
            CountDone(goal, byDate, from, to, today, row);
            return row;
        }

        /// <summary>
        /// 從 from 開始每 7 天一段，分別算應該做幾天、做到幾天，再加總。
        /// 一段的算法跟 GoalCalendar.WeekTarget 一樣，只是從方法開始日起算，不是週一。
        /// </summary>
        private static void CountDone(Goal goal, Dictionary<DateTime, CheckInStatus> byDate, DateTime from, DateTime to, DateTime today, TryRowViewModel row)
        {
            for (DateTime chunk = from; chunk <= to; chunk = chunk.AddDays(GoalCalendar.DaysInWeek))
            {
                DateTime chunkEnd = chunk.AddDays(GoalCalendar.DaysInWeek - 1) < to ? chunk.AddDays(GoalCalendar.DaysInWeek - 1) : to;
                GoalSchedule schedule = GoalCalendar.ScheduleOn(goal.Schedules, chunkEnd);
                if (schedule == null)
                {
                    continue;
                }

                List<DateTime> days = Enumerable.Range(0, (chunkEnd - chunk).Days + 1)
                    .Select(i => chunk.AddDays(i))
                    .Where(d => d >= goal.StartDate && GoalCalendar.IsScheduled(schedule, d))
                    .ToList();

                int daysPerWeek = schedule.DaysPerWeek ?? GoalCalendar.DaysInWeek;
                // 一週幾天的目標不足 7 天的段也照設定天數，不打折（跟 WeekTarget 一樣）
                int target = schedule.FrequencyType == FrequencyType.DaysPerWeek && daysPerWeek < GoalCalendar.DaysInWeek
                    ? daysPerWeek
                    : days.Count;
                int done = days.Count(d => d <= today && byDate.TryGetValue(d, out CheckInStatus s) && s == CheckInStatus.Done);

                row.TargetCount += target;
                row.DoneCount += Math.Min(done, target);
            }
        }

        private static StatusEnum MapStatus(MethodStatus status)
        {
            switch (status)
            {
                case MethodStatus.Pending:
                    return StatusEnum.PendingEvaluation;
                case MethodStatus.Adopted:
                    return StatusEnum.StillInUse;
                default:
                    return StatusEnum.InProgress;
            }
        }

        private static DayDotsStatus DotStatusOf(Dictionary<DateTime, CheckInStatus> byDate, DateTime date, DateTime today)
        {
            if (date > today)
            {
                return DayDotsStatus.Future;
            }

            if (byDate.TryGetValue(date, out CheckInStatus status))
            {
                switch (status)
                {
                    case CheckInStatus.Done: return DayDotsStatus.Done;
                    case CheckInStatus.Missed: return DayDotsStatus.Missed;
                    default: return DayDotsStatus.Skipped;
                }
            }
            return date == today ? DayDotsStatus.IsToday : DayDotsStatus.Empty;
        }

        private static bool HasNoMethod(Goal goal, DateTime today)
        {
            MethodStatus status = GoalCalendar.StatusOf(GoalCalendar.CurrentAttempt(goal.Attempts, today), today);
            return status == MethodStatus.NotStarted || status == MethodStatus.Paused;
        }

        private class DayRecord
        {
            public int GoalId { get; set; }
            public DateTime Date { get; set; }
            public CheckInStatus Status { get; set; }
        }
    }
}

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

            List<NoAttemptGoalViewModel> noAttemptGoals = goals
                .Where(g => HasNoAttempt(g, today))
                .Select(g => new NoAttemptGoalViewModel
                {
                    Id = g.Id,
                    Name = g.Name,
                    TriedCount = g.Attempts.Count(a => a.StartDate <= today),
                    HasStarted = g.StartDate <= today,
                    StartDate = g.StartDate,
                    DayNumber = (today - g.StartDate).Days + 1
                })
                .ToList();

            List<AttemptRowViewModel> attemptRows = goals
                .Where(g => !HasNoAttempt(g, today))
                .Select(g => BuildAttemptRow(g, records[g.Id], today))
                .OrderBy(t => t.Status)
                .ThenBy(t => t.Status == StatusEnum.StillInUse ? 0 : t.EndDate.Ticks)
                .ToList();

            List<AttemptRowViewModel> running = attemptRows.Where(t => t.Status == StatusEnum.InProgress).ToList();
            return new TryIndexViewModel
            {
                PendingEvaluation = attemptRows.Count(t => t.Status == StatusEnum.PendingEvaluation),
                InProgress = attemptRows.Count(t => t.Status != StatusEnum.PendingEvaluation),
                NoAttempt = noAttemptGoals.Count,
                SoonestDaysLeft = running.Count == 0 ? (int?)null : running.Min(t => t.DayCount),
                HasGoals = goals.Count > 0,
                Attempts = attemptRows,
                NoAttemptGoals = noAttemptGoals,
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
                case AttemptStatus.InProgress:
                    return "正在試：" + current.Content;
                case AttemptStatus.Pending:
                    return "待評估：" + current.Content;
                default:
                    return null;
            }
        }

        private static NewAttemptChoiceViewModel BuildChoice(Goal goal, DateTime today)
        {
            Attempt last = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            DateTime scheduleDate = goal.StartDate > today ? goal.StartDate : today;
            return new NewAttemptChoiceViewModel
            {
                GoalId = goal.Id,
                Name = goal.Name,
                BlockedReason = BlockedReason(goal, today),
                IsAdopted = GoalCalendar.StatusOf(last, today) == AttemptStatus.Adopted,
                NextAttemptNo = NextAttemptNo(goal),
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(goal.Schedules, scheduleDate)),
                LastAttemptContent = last?.Content,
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

        private static AttemptRowViewModel BuildAttemptRow(Goal goal, IEnumerable<DayRecord> records, DateTime today)
        {
            Attempt attempt = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            StatusEnum status = MapStatus(GoalCalendar.StatusOf(attempt, today));
            Dictionary<DateTime, CheckInStatus> byDate = records.ToDictionary(r => r.Date, r => r.Status);

            var row = new AttemptRowViewModel
            {
                Id = attempt.Id,
                GoalId = goal.Id,
                GoalName = goal.Name,
                AttemptContent = attempt.Content,
                AttemptNo = attempt.AttemptNo,
                Status = status,
                StartDate = attempt.StartDate,
                EndDate = attempt.EndDate
            };

            DateTime from = attempt.StartDate;
            DateTime to = attempt.EndDate;
            switch (status)
            {
                case StatusEnum.InProgress:
                    row.DayCount = (attempt.EndDate - today).Days;
                    break;
                case StatusEnum.PendingEvaluation:
                    row.DayCount = (today - attempt.EndDate).Days;
                    break;
                default:
                    // 評估當天就是 EndDate，那天還算這輪；當天就沿用的話先從今天算第 1 天
                    row.AdoptedFrom = attempt.EndDate < today ? attempt.EndDate.AddDays(1) : today;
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
        private static void CountDone(Goal goal, Dictionary<DateTime, CheckInStatus> byDate, DateTime from, DateTime to, DateTime today, AttemptRowViewModel row)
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
        /// <summary>評估視窗的顯示資料；找不到或不是本人的就回傳 null。</summary>
        public async Task<TryEvaluateViewModel> BuildEvaluateAsync(AppUser user, int goalId, int attemptNo, DateTime utcNow)
        {
            // 1. 算出使用者的今天
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            // 2. 撈出 Attempt（要 Include Goal 和 Goal.Schedules，等一下算頻率和完成率要用）
            //    條件跟 Evaluate 第 107 行一樣：GoalId、AttemptNo、本人、沒封存
            Attempt attempt = await db.Attempts
            .AsNoTracking()
            .Include(a => a.Goal)
            .Include(a => a.Goal.Schedules)
            .SingleOrDefaultAsync(a => a.GoalId == goalId && a.AttemptNo == attemptNo && a.Goal.UserId == user.Id && a.Goal.ArchivedAt == null);

            // 3. 找不到 → 回傳 null
            if (attempt == null)
            {
                return null;
            }
            // 4. 填欄位（下一步再做）
            // 4-1. 這個目標的打卡紀錄，整理成「日期 → 狀態」（跟 LoadRecordsAsync 一樣的格式，CountDone 要用）
            Dictionary<DateTime, CheckInStatus> byDate = await db.CheckIns
                .Where(c => c.GoalId == goalId && c.Status != null)
                .ToDictionaryAsync(c => c.Date, c => c.Status.Value);

            // 4-2. 算到哪一天：已經結束（待評估）算到 EndDate；還在進行（提前評估）只算到昨天
            DateTime to = attempt.EndDate < today ? attempt.EndDate : today.AddDays(-1);

            // 4-3. 借 CountDone 來算，跟列表用同一套規則，數字才會一致
            //      CountDone 會把結果寫進 row 的 TargetCount、DoneCount
            var counts = new AttemptRowViewModel();
            CountDone(attempt.Goal, byDate, attempt.StartDate, to, today, counts);

            // 4-4. 組出評估視窗要的資料（new 是立刻完成的，不用 await）
            return new TryEvaluateViewModel
            {
                GoalId = attempt.GoalId,
                AttemptNo = attempt.AttemptNo,
                GoalName = attempt.Goal.Name,
                AttemptContent = attempt.Content,
                StartDate = attempt.StartDate,
                EndDate = attempt.EndDate,
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(attempt.Goal.Schedules, today)),   // today，不是 utcNow
                DoneCount = counts.DoneCount,
                TargetCount = counts.TargetCount
            };
        }
        private static StatusEnum MapStatus(AttemptStatus status)
        {
            switch (status)
            {
                case AttemptStatus.Pending:
                    return StatusEnum.PendingEvaluation;
                case AttemptStatus.Adopted:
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

        private static bool HasNoAttempt(Goal goal, DateTime today)
        {
            AttemptStatus status = GoalCalendar.StatusOf(GoalCalendar.CurrentAttempt(goal.Attempts, today), today);
            return status == AttemptStatus.NotStarted || status == AttemptStatus.Paused;
        }

        private class DayRecord
        {
            public int GoalId { get; set; }
            public DateTime Date { get; set; }
            public CheckInStatus Status { get; set; }
        }
    }
}

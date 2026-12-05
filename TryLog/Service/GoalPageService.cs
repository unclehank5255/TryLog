using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using TryLog.Models;
using TryLog.ViewModels;
using TryLog.ViewModels.Goals;

namespace TryLog.Service
{
    /// <summary>
    /// 查出使用者的目標和打卡，組成 Goal 頁要的資料。
    /// 打卡一次查完再分給各目標，避免每個目標各查一次（N+1）。
    /// </summary>
    public class GoalPageService
    {
        private readonly TryLogContext db;

        public GoalPageService(TryLogContext db)
        {
            this.db = db;
        }

        /// <summary>組出 Goal 頁；previousWeek 是 true 時看上一週。</summary>
        public async Task<GoalIndexViewModel> BuildAsync(AppUser user, DateTime utcNow, bool previousWeek)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            DateTime thisWeek = GoalCalendar.WeekStart(today);
            DateTime weekStart = previousWeek ? thisWeek.AddDays(-GoalCalendar.DaysInWeek) : thisWeek;

            // 名字交給資料庫排，才會照定序（筆畫）；C# 排出來的順序不一樣
            List<Goal> goals = await db.Goals
                .AsNoTracking()
                .Include(g => g.Schedules)
                .Include(g => g.Attempts)
                .Where(g => g.UserId == user.Id && g.ArchivedAt == null)
                .OrderBy(g => g.Name)
                .ThenBy(g => g.Id)
                .ToListAsync();

            ILookup<int, DayRecord> records = (await db.CheckIns
                .Where(c => c.Goal.UserId == user.Id && c.Goal.ArchivedAt == null)
                .Select(c => new DayRecord { GoalId = c.GoalId, Date = c.Date, Status = c.Status, Note = c.Note })
                .ToListAsync())
                .ToLookup(c => c.GoalId);

            string backfillDays = BackfillDaysText(today);
            return new GoalIndexViewModel
            {
                Greeting = GreetingAt(TimeZoneHelper.GetLocalNow(user, utcNow)),
                UserName = user.UserName,
                Today = today,
                WeekStart = weekStart,
                IsPreviousWeek = previousWeek,
                BackfillDays = backfillDays,
                BackfillLeft = previousWeek || backfillDays == null ? 0 : goals.Sum(g => CountBackfillLeft(g, records[g.Id], today)),
                Goals = Sort(goals, user.SortMode)
                    .Select(g => BuildRow(g, records[g.Id], weekStart, today))
                    .ToList()
            };
        }

        /// <summary>打卡後只重畫那一列，數字（本週天數、小草、方法次數）照樣由後端算。</summary>
        public async Task<GoalRowViewModel> BuildRowAsync(AppUser user, int goalId, DateTime weekStart, DateTime utcNow)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            Goal goal = await db.Goals
                .AsNoTracking()
                .Include(g => g.Schedules)
                .Include(g => g.Attempts)
                .SingleAsync(g => g.Id == goalId && g.UserId == user.Id);

            List<DayRecord> records = await db.CheckIns
                .Where(c => c.GoalId == goalId)
                .Select(c => new DayRecord { GoalId = c.GoalId, Date = c.Date, Status = c.Status, Note = c.Note })
                .ToListAsync();
            return BuildRow(goal, records, weekStart, today);
        }

        /// <summary>今天是週一、週二時，上週還能補記的星期幾，例如「六、日」；其他天回傳 null。</summary>
        public static string BackfillDaysText(DateTime today)
        {
            DateTime thisWeek = GoalCalendar.WeekStart(today);
            DateTime earliest = CheckInRules.EarliestEditable(today);
            if (earliest >= thisWeek)
            {
                return null;
            }
            return string.Join("、", Enumerable.Range(0, (thisWeek - earliest).Days)
                .Select(i => GoalCalendar.WeekdayNames[GoalCalendar.WeekdayIndex(earliest.AddDays(i))]));
        }

        private static int CountBackfillLeft(Goal goal, IEnumerable<DayRecord> records, DateTime today)
        {
            var recorded = new HashSet<DateTime>(records.Where(r => r.Status != null).Select(r => r.Date));
            DateTime thisWeek = GoalCalendar.WeekStart(today);
            int left = 0;
            for (DateTime date = CheckInRules.EarliestEditable(today); date < thisWeek; date = date.AddDays(1))
            {
                bool open = CheckInRules.LockReason(goal, date, today) == null
                    && GoalCalendar.IsScheduled(GoalCalendar.ScheduleOn(goal.Schedules, date), date);
                if (open && !recorded.Contains(date))
                {
                    left++;
                }
            }
            return left;
        }

        private static IEnumerable<Goal> Sort(List<Goal> goals, GoalSortMode mode)
        {
            // LINQ 的 OrderBy 是穩定排序，同順位會保留資料庫排好的名字順序
            IOrderedEnumerable<Goal> pinnedFirst = goals.OrderByDescending(g => g.IsPinned);
            return mode == GoalSortMode.Name
                ? pinnedFirst
                : pinnedFirst.ThenBy(g => g.ReminderTime == null).ThenBy(g => g.ReminderTime);
        }

        private static GoalRowViewModel BuildRow(Goal goal, IEnumerable<DayRecord> records, DateTime weekStart, DateTime today)
        {
            Dictionary<DateTime, DayRecord> byDate = records.ToDictionary(r => r.Date);
            Dictionary<DateTime, CheckInStatus> checkIns = byDate.Values
                .Where(r => r.Status != null)
                .ToDictionary(r => r.Date, r => r.Status.Value);
            Attempt method = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            MethodStatus status = GoalCalendar.StatusOf(method, today);
            // 未來才開始的目標，今天還沒有生效的頻率，要看開始日那天的
            DateTime scheduleDate = goal.StartDate > today ? goal.StartDate : today;

            List<GoalCellViewModel> cells = Enumerable.Range(0, GoalCalendar.DaysInWeek)
                .Select(i => BuildCell(goal, byDate, weekStart.AddDays(i), today))
                .ToList();

            var row = new GoalRowViewModel
            {
                Id = goal.Id,
                Name = goal.Name,
                IsPinned = goal.IsPinned,
                StartDate = goal.StartDate,
                HasStarted = goal.StartDate <= today,
                DayNumber = (today - goal.StartDate).Days + 1,
                ReminderTime = goal.ReminderTime,
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(goal.Schedules, scheduleDate)),
                WeekLabel = weekStart == GoalCalendar.WeekStart(today) ? "本週" : "上週",
                WeekDone = cells.Count(c => c.State == GoalCellState.Done),
                WeekTarget = GoalCalendar.WeekTarget(goal, weekStart),
                ReachedWeeks = GoalCalendar.ReachedWeeks(
                    goal, checkIns.Where(c => c.Value == CheckInStatus.Done).Select(c => c.Key), today),
                MethodStatus = status,
                MethodName = method?.Content,
                Cells = cells
            };

            if (status == MethodStatus.InProgress || status == MethodStatus.Pending)
            {
                var duringMethod = checkIns.Where(c => c.Key >= method.StartDate && c.Key <= method.EndDate).ToList();
                row.MethodDone = duringMethod.Count(c => c.Value == CheckInStatus.Done);
                row.MethodMissed = duringMethod.Count(c => c.Value == CheckInStatus.Missed);
            }
            return row;
        }

        private static GoalCellViewModel BuildCell(Goal goal, Dictionary<DateTime, DayRecord> records, DateTime date, DateTime today)
        {
            DayRecord record;
            records.TryGetValue(date, out record);
            CheckInStatus? status = record?.Status;
            bool isFuture = date > today;
            string lockReason = isFuture ? null : CheckInRules.LockReason(goal, date, today);
            return new GoalCellViewModel
            {
                Date = date,
                IsToday = date == today,
                IsScheduled = GoalCalendar.IsScheduled(GoalCalendar.ScheduleOn(goal.Schedules, date), date),
                State = StateOf(goal, status, date, today),
                Status = status,
                Note = record?.Note,
                IsFuture = isFuture,
                IsTooOld = date < CheckInRules.EarliestEditable(today),
                LockReason = lockReason,
                PendingMethod = lockReason == null && !isFuture ? CheckInRules.PendingMethodOn(goal.Attempts, date, today) : null
            };
        }

        private static GoalCellState StateOf(Goal goal, CheckInStatus? status, DateTime date, DateTime today)
        {
            if (date < goal.StartDate)
            {
                return GoalCellState.BeforeStart;
            }
            if (!GoalCalendar.IsScheduled(GoalCalendar.ScheduleOn(goal.Schedules, date), date))
            {
                return status == CheckInStatus.Done ? GoalCellState.Extra : GoalCellState.Rest;
            }
            if (date > today)
            {
                return GoalCellState.Future;
            }

            switch (status)
            {
                case CheckInStatus.Done: return GoalCellState.Done;
                case CheckInStatus.Missed: return GoalCellState.Missed;
                case CheckInStatus.Skipped: return GoalCellState.Skipped;
                default: return GoalCellState.Empty;
            }
        }

        /// <summary>
        /// 一天的打卡紀錄，只拿畫面要的欄位。
        /// </summary>
        private class DayRecord
        {
            public int GoalId { get; set; }
            public DateTime Date { get; set; }
            public CheckInStatus? Status { get; set; }
            public string Note { get; set; }
        }

        private static string GreetingAt(DateTime localNow)
        {
            if (localNow.Hour >= 5 && localNow.Hour < 11)
            {
                return "早安";
            }
            return localNow.Hour >= 11 && localNow.Hour < 18 ? "午安" : "晚安";
        }
    }
}

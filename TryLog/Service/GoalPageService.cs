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
            DateTime localNow = TimeZoneHelper.GetLocalNow(user, utcNow);

            List<Goal> goals = await LoadGoalsAsync(user.Id);
            ILookup<int, DayRecord> records = await LoadRecordsAsync(user.Id);
            List<GoalRowViewModel> rows = Sort(goals, user.SortMode)
                .Select(g => BuildRow(g, records[g.Id], weekStart, today))
                .ToList();

            string backfillDays = BackfillDaysText(today);
            return new GoalIndexViewModel
            {
                Greeting = GreetingAt(localNow),
                UserName = user.UserName,
                Today = today,
                WeekStart = weekStart,
                IsPreviousWeek = previousWeek,
                BackfillDays = backfillDays,
                BackfillLeft = previousWeek || backfillDays == null ? 0 : goals.Sum(g => CountBackfillLeft(g, records[g.Id], today)),
                Goals = rows,
                Hero = BuildHero(goals, records, rows, weekStart, today, localNow),
                Moods = await BuildMoodsAsync(user.Id, weekStart, today),
                Archived = await BuildArchivedAsync(user, today),
                SortMode = user.SortMode
            };
        }

        /// <summary>目標最新的那一筆頻率設定；改了還沒生效的（下週一起）也算最新。</summary>
        public static GoalSchedule LatestSchedule(Goal goal)
        {
            return goal.Schedules.OrderByDescending(s => s.EffectiveDate).First();
        }

        private async Task<List<ArchivedGoalViewModel>> BuildArchivedAsync(AppUser user, DateTime today)
        {
            List<Goal> archived = await db.Goals
                .AsNoTracking()
                .Include(g => g.Schedules)
                .Where(g => g.UserId == user.Id && g.ArchivedAt != null)
                .OrderByDescending(g => g.ArchivedAt)
                .ToListAsync();

            return archived.Select(g => new ArchivedGoalViewModel
            {
                Id = g.Id,
                Name = g.Name,
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(g.Schedules, g.StartDate > today ? g.StartDate : today)),
                ArchivedOn = TimeZoneHelper.GetLocalNow(user, g.ArchivedAt.Value).Date
            }).ToList();
        }

        /// <summary>封存前要告訴使用者的後果；沒有方法（或方法沒用）就回傳 null，直接封存。</summary>
        private static string ArchiveMessageFor(Attempt method, MethodStatus status, DateTime today)
        {
            switch (status)
            {
                case MethodStatus.InProgress:
                    if (method.StartDate == today)
                    {
                        return "「" + method.Content + "」今天才開始。封存的話，這個實驗會直接取消，不留紀錄；今天的打卡和心得都還在。";
                    }
                    string end = method.EndDate.Month + "/" + method.EndDate.Day;
                    return "「" + method.Content + "」還在試，到 " + end + " 結束。封存期間不用打卡，但這幾天會算沒做到。" + end + " 前恢復可以繼續試。";
                case MethodStatus.Pending:
                    return "「" + method.Content + "」這輪已經結束，還沒評估。封存後一樣可以到 Log 評估。恢復目標後，它還是待評估。";
                case MethodStatus.Adopted:
                    return "「" + method.Content + "」評估過有用，現在沿用中。封存後不用再打卡，評估結果都留在 Log。恢復目標後會繼續沿用。";
                default:
                    return null;
            }
        }

        /// <summary>打卡後重算今天卡和本週卡。</summary>
        public async Task<GoalHeroViewModel> BuildHeroAsync(AppUser user, DateTime utcNow, bool previousWeek)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            DateTime thisWeek = GoalCalendar.WeekStart(today);
            DateTime weekStart = previousWeek ? thisWeek.AddDays(-GoalCalendar.DaysInWeek) : thisWeek;

            List<Goal> goals = await LoadGoalsAsync(user.Id);
            ILookup<int, DayRecord> records = await LoadRecordsAsync(user.Id);
            List<GoalRowViewModel> rows = goals.Select(g => BuildRow(g, records[g.Id], weekStart, today)).ToList();
            return BuildHero(goals, records, rows, weekStart, today, TimeZoneHelper.GetLocalNow(user, utcNow));
        }

        /// <summary>心情不能記的原因；可以記就回傳 null。範圍跟打卡一樣，到前天為止。</summary>
        public static string MoodLockReason(DateTime date, DateTime today)
        {
            if (date > today)
            {
                return "還沒到這一天，不能記心情";
            }
            return date < CheckInRules.EarliestEditable(today) ? "只能補記前天以內的日子" : null;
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
                .Where(c => c.Goal.UserId == userId && c.Goal.ArchivedAt == null)
                .Select(c => new DayRecord { GoalId = c.GoalId, Date = c.Date, Status = c.Status, Note = c.Note })
                .ToListAsync())
                .ToLookup(c => c.GoalId);
        }

        private async Task<List<MoodDayViewModel>> BuildMoodsAsync(int userId, DateTime weekStart, DateTime today)
        {
            DateTime weekEnd = weekStart.AddDays(GoalCalendar.DaysInWeek - 1);
            Dictionary<DateTime, byte> moods = await db.DailyMoods
                .Where(m => m.UserId == userId && m.Date >= weekStart && m.Date <= weekEnd)
                .ToDictionaryAsync(m => m.Date, m => m.Mood);

            return Enumerable.Range(0, GoalCalendar.DaysInWeek)
                .Select(i => weekStart.AddDays(i))
                .Select(date =>
                {
                    byte mood;
                    return new MoodDayViewModel
                    {
                        Date = date,
                        Mood = moods.TryGetValue(date, out mood) ? mood : (byte?)null,
                        IsToday = date == today,
                        IsFuture = date > today,
                        LockReason = MoodLockReason(date, today)
                    };
                })
                .ToList();
        }

        private static GoalHeroViewModel BuildHero(List<Goal> goals, ILookup<int, DayRecord> records,
            List<GoalRowViewModel> rows, DateTime weekStart, DateTime today, DateTime localNow)
        {
            Dictionary<int, Dictionary<DateTime, CheckInStatus?>> statuses = goals.ToDictionary(
                g => g.Id, g => records[g.Id].ToDictionary(r => r.Date, r => r.Status));
            Func<DateTime, List<GoalCellState>> statesOn = date => goals
                .Select(g =>
                {
                    CheckInStatus? status;
                    statuses[g.Id].TryGetValue(date, out status);
                    return StateOf(g, status, date, today);
                })
                .ToList();

            List<GoalCellState> todayStates = statesOn(today);
            bool isThisWeek = weekStart == GoalCalendar.WeekStart(today);
            List<GoalRowViewModel> counted = rows.Where(r => r.WeekTarget > 0).ToList();

            return new GoalHeroViewModel
            {
                Today = today,
                TodayDone = todayStates.Count(s => s == GoalCellState.Done),
                TodayMissed = todayStates.Count(s => s == GoalCellState.Missed),
                TodaySkipped = todayStates.Count(s => s == GoalCellState.Skipped),
                TodayLeft = todayStates.Count(s => s == GoalCellState.Empty),
                TodayPercent = DayPercent(todayStates) ?? 0,
                LastWeekPercent = DayPercent(statesOn(today.AddDays(-GoalCalendar.DaysInWeek))),
                Reminders = goals
                    .Where((g, i) => g.ReminderTime != null && todayStates[i] == GoalCellState.Empty)
                    .OrderBy(g => g.ReminderTime)
                    .Select(g => new ReminderViewModel { GoalId = g.Id, GoalName = g.Name, Time = g.ReminderTime.Value })
                    .ToList(),
                NowMinutes = localNow.Hour * 60 + localNow.Minute,
                WeekLabel = isThisWeek ? "本週" : "上週",
                WeekStart = weekStart,
                IsPreviousWeek = !isThisWeek,
                WeekGoals = counted.Count,
                WeekReached = counted.Count(r => r.WeekDone >= r.WeekTarget),
                Bars = Enumerable.Range(0, GoalCalendar.DaysInWeek)
                    .Select(i => weekStart.AddDays(i))
                    .Select(date =>
                    {
                        List<GoalCellState> states = statesOn(date);
                        return new WeekBarViewModel
                        {
                            Date = date,
                            IsToday = date == today,
                            IsFuture = date > today,
                            Percent = DayPercent(states) ?? 0,
                            HasExtra = states.Contains(GoalCellState.Extra)
                        };
                    })
                    .ToList(),
                DaysLeft = isThisWeek ? GoalCalendar.DaysInWeek - GoalCalendar.WeekdayIndex(today) : 0
            };
        }

        /// <summary>某一天的完成率：做到 ÷（做到＋沒做到＋沒記錄）；那天沒有要做的目標就回傳 null。</summary>
        private static int? DayPercent(List<GoalCellState> states)
        {
            int done = states.Count(s => s == GoalCellState.Done);
            int total = done + states.Count(s => s == GoalCellState.Missed || s == GoalCellState.Empty);
            return total == 0 ? (int?)null : (int)Math.Round(done * 100.0 / total, MidpointRounding.AwayFromZero);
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
            GoalSchedule latest = LatestSchedule(goal);

            var row = new GoalRowViewModel
            {
                Id = goal.Id,
                Name = goal.Name,
                Why = goal.Why,
                EditFrequencyType = latest.FrequencyType,
                EditDaysPerWeek = latest.DaysPerWeek ?? GoalCalendar.DaysInWeek,
                EditWeekdays = latest.Weekdays,
                ArchiveMessage = ArchiveMessageFor(method, status, today),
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

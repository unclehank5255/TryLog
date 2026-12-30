using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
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
        private const int MaxHeroRowCount = 3;
        private const int MinutesPerHour = 60;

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

            List<Goal> goals = await LoadGoalsAsync(user.Id);
            ILookup<int, DayRecord> records = await LoadRecordsAsync(user.Id);
            List<GoalRowViewModel> rows = Sort(goals, user.SortMode)
                .Select(g => BuildRow(user, g, records[g.Id], weekStart, today))
                .ToList();
            GoalHeroViewModel hero = await BuildHeroAsync(user, goals, records, utcNow, null);
            rows.ForEach(r => r.IsAddingFirstMethod = hero.Stage == GoalHeroStage.AddMethod);

            return new GoalIndexViewModel
            {
                Today = today,
                WeekStart = weekStart,
                IsPreviousWeek = previousWeek,
                Goals = rows,
                Hero = hero,
                ShowWeekNav = hero.Stage == GoalHeroStage.Daily || previousWeek || goals.Any(g => g.StartDate < thisWeek),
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
        private static string ArchiveMessageFor(Attempt attempt, AttemptStatus status, DateTime today)
        {
            switch (status)
            {
                case AttemptStatus.InProgress:
                    if (attempt.StartDate == today)
                    {
                        return "「" + attempt.Content + "」今天才開始。封存的話，這個實驗會直接取消，不留紀錄；今天的打卡和心得都還在。";
                    }
                    string end = attempt.EndDate.Month + "/" + attempt.EndDate.Day;
                    return "「" + attempt.Content + "」還在試，到 " + end + " 結束。封存期間不用打卡，但這幾天會算沒做到。" + end + " 前恢復可以繼續試。";
                case AttemptStatus.Pending:
                    return "「" + attempt.Content + "」這輪已經結束，還沒評估。封存期間不能評估，恢復目標後再到 Try 評估。";
                case AttemptStatus.Adopted:
                    return "「" + attempt.Content + "」評估過有用，現在沿用中。封存後不用再打卡，評估結果都留在 Log。恢復目標後不會繼續沿用，要再試一次。";
                default:
                    return null;
            }
        }

        /// <summary>打卡後重算橫幅；justRecordedGoalId 是剛在橫幅上記的那個，記完還要留在列表裡。</summary>
        public async Task<GoalHeroViewModel> BuildHeroAsync(AppUser user, DateTime utcNow, int? justRecordedGoalId)
        {
            return await BuildHeroAsync(user, await LoadGoalsAsync(user.Id), await LoadRecordsAsync(user.Id), utcNow, justRecordedGoalId);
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
                .Include(g => g.ArchivePeriods)
                .Where(g => g.UserId == userId && g.ArchivedAt == null)
                .OrderBy(g => g.Name)
                .ThenBy(g => g.Id)
                .ToListAsync();
        }

        private async Task<ILookup<int, DayRecord>> LoadRecordsAsync(int userId)
        {
            return (await db.CheckIns
                .Where(c => c.Goal.UserId == userId && c.Goal.ArchivedAt == null)
                .Select(c => new DayRecord { GoalId = c.GoalId, Date = c.Date, Status = c.Status, Note = c.Note, PhotoPath = c.PhotoPath })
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

        private async Task<GoalHeroViewModel> BuildHeroAsync(AppUser user, List<Goal> goals, ILookup<int, DayRecord> records,
            DateTime utcNow, int? justRecordedGoalId)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            DateTime localNow = TimeZoneHelper.GetLocalNow(user, utcNow);
            var hero = new GoalHeroViewModel
            {
                Today = today,
                Greeting = GreetingAt(localNow),
                UserName = user.UserName,
                ArchivedCount = await db.Goals.CountAsync(g => g.UserId == user.Id && g.ArchivedAt != null),
                NowMinutes = localNow.Hour * MinutesPerHour + localNow.Minute,
                Rows = new List<GoalHeroRowViewModel>()
            };
            // 封存的目標也算，不然把第一個目標封存之後，又會從頭引導一次
            DateTime? firstEvaluatedAt = await db.Attempts
                .Where(a => a.Goal.UserId == user.Id && a.EvaluatedAt != null)
                .MinAsync(a => a.EvaluatedAt);
            SetStage(hero, user, goals, firstEvaluatedAt);
            if (hero.Stage == GoalHeroStage.Daily)
            {
                SetToday(hero, Sort(goals, user.SortMode).ToList(), records, justRecordedGoalId);
            }
            return hero;
        }

        /// <summary>決定橫幅是引導的第幾步，還是每天的；同時挑出它要講的目標。</summary>
        private static void SetStage(GoalHeroViewModel hero, AppUser user, List<Goal> goals, DateTime? firstEvaluatedAt)
        {
            // 有好幾個等評估的，講最早試完的那一個
            Attempt pending = CurrentAttemptsWith(goals, AttemptStatus.Pending, hero.Today).OrderBy(a => a.EndDate).FirstOrDefault();
            if (pending != null)
            {
                hero.PendingAttemptContent = pending.Content;
                hero.PendingAttemptDays = (pending.EndDate - pending.StartDate).Days + 1;
            }

            Goal goal = pending == null ? null : goals.Single(g => g.Id == pending.GoalId);
            if (goals.Count == 0)
            {
                hero.Stage = GoalHeroStage.SetGoal;
            }
            else if (firstEvaluatedAt != null)
            {
                bool isEvaluatedToday = TimeZoneHelper.GetLocalNow(user, firstEvaluatedAt.Value).Date == hero.Today;
                hero.Stage = isEvaluatedToday ? GoalHeroStage.Completed : GoalHeroStage.Daily;
            }
            else if (pending != null)
            {
                hero.Stage = GoalHeroStage.Evaluate;
            }
            else
            {
                Attempt trying = CurrentAttemptsWith(goals, AttemptStatus.InProgress, hero.Today).FirstOrDefault();
                // 還沒開始的目標不能試方法，全部都還沒開始就先用每天的橫幅
                goal = trying != null
                    ? goals.Single(g => g.Id == trying.GoalId)
                    : goals.Where(g => g.StartDate <= hero.Today).OrderBy(g => g.Id).FirstOrDefault();
                hero.Stage = trying != null ? GoalHeroStage.Trying : goal != null ? GoalHeroStage.AddMethod : GoalHeroStage.Daily;
            }
            hero.GoalId = goal?.Id;
            hero.GoalName = goal?.Name;
        }

        private static IEnumerable<Attempt> CurrentAttemptsWith(List<Goal> goals, AttemptStatus status, DateTime today)
        {
            return goals.Select(g => GoalCalendar.CurrentAttempt(g.Attempts, today))
                .Where(a => a != null && GoalCalendar.StatusOf(a, today) == status);
        }

        /// <summary>每天的橫幅：今天各記了幾個、還要列哪幾個、下一個提醒。goals 要先照表格的順序排好。</summary>
        private static void SetToday(GoalHeroViewModel hero, List<Goal> goals, ILookup<int, DayRecord> records, int? justRecordedGoalId)
        {
            Dictionary<int, CheckInStatus?> statuses = goals.ToDictionary(
                g => g.Id, g => records[g.Id].Where(r => r.Date == hero.Today).Select(r => r.Status).SingleOrDefault());
            Dictionary<int, GoalCellState> states = goals.ToDictionary(g => g.Id, g => StateOf(g, statuses[g.Id], hero.Today, hero.Today));

            hero.TodayDone = states.Values.Count(s => s == GoalCellState.Done);
            hero.TodayMissed = states.Values.Count(s => s == GoalCellState.Missed);
            hero.TodaySkipped = states.Values.Count(s => s == GoalCellState.Skipped);
            hero.TodayLeft = states.Values.Count(s => s == GoalCellState.Empty);
            if (hero.TodayLeft == 0)
            {
                return;
            }

            hero.Rows = goals
                .Where(g => states[g.Id] == GoalCellState.Empty || (g.Id == justRecordedGoalId && statuses[g.Id] != null))
                .Take(MaxHeroRowCount)
                .Select(g => new GoalHeroRowViewModel { GoalId = g.Id, GoalName = g.Name, Status = statuses[g.Id] })
                .ToList();

            hero.NextReminder = goals
                .Where(g => states[g.Id] == GoalCellState.Empty && g.ReminderTime != null && g.ReminderTime.Value.TotalMinutes > hero.NowMinutes)
                .Min(g => g.ReminderTime);
            if (hero.NextReminder != null)
            {
                int remindAt = (int)hero.NextReminder.Value.TotalMinutes;
                hero.IsReminderSoon = remindAt - hero.NowMinutes <= MinutesPerHour;
                hero.RefreshAtMinutes = hero.IsReminderSoon ? remindAt : remindAt - MinutesPerHour;
            }
        }

        /// <summary>打卡後只重畫那一列，數字（本週天數、小草、方法次數）照樣由後端算。</summary>
        public async Task<GoalRowViewModel> BuildRowAsync(AppUser user, int goalId, DateTime weekStart, DateTime utcNow)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            Goal goal = await db.Goals
                .AsNoTracking()
                .Include(g => g.Schedules)
                .Include(g => g.Attempts)
                .Include(g => g.ArchivePeriods)
                .SingleAsync(g => g.Id == goalId && g.UserId == user.Id);

            List<DayRecord> records = await db.CheckIns
                .Where(c => c.GoalId == goalId)
                .Select(c => new DayRecord { GoalId = c.GoalId, Date = c.Date, Status = c.Status, Note = c.Note, PhotoPath = c.PhotoPath })
                .ToListAsync();
            GoalRowViewModel row = BuildRow(user, goal, records, weekStart, today);
            row.IsAddingFirstMethod = row.HasStarted && !await db.Attempts.AnyAsync(a => a.Goal.UserId == user.Id);
            return row;
        }

        private static IEnumerable<Goal> Sort(List<Goal> goals, GoalSortMode mode)
        {
            // LINQ 的 OrderBy 是穩定排序，同順位會保留資料庫排好的名字順序
            IOrderedEnumerable<Goal> pinnedFirst = goals.OrderByDescending(g => g.IsPinned);
            return mode == GoalSortMode.Name
                ? pinnedFirst
                : pinnedFirst.ThenBy(g => g.ReminderTime == null).ThenBy(g => g.ReminderTime);
        }

        private static GoalRowViewModel BuildRow(AppUser user, Goal goal, IEnumerable<DayRecord> records, DateTime weekStart, DateTime today)
        {
            Dictionary<DateTime, DayRecord> byDate = records.ToDictionary(r => r.Date);
            Dictionary<DateTime, CheckInStatus> checkIns = byDate.Values
                .Where(r => r.Status != null)
                .ToDictionary(r => r.Date, r => r.Status.Value);
            Attempt attempt = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            AttemptStatus status = GoalCalendar.StatusOf(attempt, today);
            // 未來才開始的目標，今天還沒有生效的頻率，要看開始日那天的
            DateTime scheduleDate = goal.StartDate > today ? goal.StartDate : today;

            List<GoalCellViewModel> cells = Enumerable.Range(0, GoalCalendar.DaysInWeek)
                .Select(i => BuildCell(goal, byDate, weekStart.AddDays(i), today))
                .ToList();
            GoalSchedule latest = LatestSchedule(goal);
            GoalReminderEvent reminder = GoalReminderEvent.For(goal, today);

            var row = new GoalRowViewModel
            {
                Id = goal.Id,
                Name = goal.Name,
                Why = goal.Why,
                EditFrequencyType = latest.FrequencyType,
                EditDaysPerWeek = latest.DaysPerWeek ?? GoalCalendar.DaysInWeek,
                EditWeekdays = latest.Weekdays,
                ArchiveMessage = ArchiveMessageFor(attempt, status, today),
                CalendarText = reminder?.Text,
                GoogleCalendarUrl = reminder?.GoogleUrl,
                IsPinned = goal.IsPinned,
                StartDate = goal.StartDate,
                HasStarted = goal.StartDate <= today,
                ReminderTime = goal.ReminderTime,
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(goal.Schedules, scheduleDate)),
                WeekLabel = weekStart == GoalCalendar.WeekStart(today) ? "本週" : "上週",
                WeekDone = cells.Count(c => c.State == GoalCellState.Done),
                WeekTarget = GoalCalendar.WeekTarget(goal, weekStart),
                ReachedWeekCount = GoalCalendar.ReachedWeeks(
                    goal, checkIns.Where(c => c.Value == CheckInStatus.Done).Select(c => c.Key), today),
                AttemptStatus = status,
                AttemptContent = attempt?.Content,
                IsAttemptFirstDay = status == AttemptStatus.InProgress && attempt.StartDate == today,
                Cells = cells
            };

            if (status == AttemptStatus.InProgress || status == AttemptStatus.Pending)
            {
                var duringAttempt = checkIns.Where(c => c.Key >= attempt.StartDate && c.Key <= attempt.EndDate).ToList();
                row.AttemptDone = duringAttempt.Count(c => c.Value == CheckInStatus.Done);
                row.AttemptMissed = duringAttempt.Count(c => c.Value == CheckInStatus.Missed);
            }
            else if (status == AttemptStatus.NotStarted || status == AttemptStatus.Paused)
            {
                row.DayNumber = GoalCalendar.NoAttemptDayNumber(goal, attempt, user, today);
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
                PhotoVersion = record?.PhotoPath == null ? null : Path.GetFileNameWithoutExtension(record.PhotoPath),
                IsFuture = isFuture,
                IsTooOld = date < CheckInRules.EarliestEditable(today),
                LockReason = lockReason,
                PendingAttemptContent = lockReason == null && !isFuture ? CheckInRules.PendingAttemptOn(goal.Attempts, date, today) : null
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
            public string PhotoPath { get; set; }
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

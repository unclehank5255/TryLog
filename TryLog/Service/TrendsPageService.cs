using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using TryLog.Models;
using TryLog.ViewModels;
using TryLog.ViewModels.Trends;

namespace TryLog.Service
{
    /// <summary>組出 Trends 頁要的資料。</summary>
    public class TrendsPageService
    {
        private readonly TryLogContext db;

        public TrendsPageService(TryLogContext db)
        {
            this.db = db;
        }

        /// <summary>「匯出總覽」的報告，資料跟 Trends 頁同一份。</summary>
        public async Task<TrendsExportViewModel> BuildExportAsync(AppUser user, DateTime utcNow, DateTime month)
        {
            return new TrendsExportViewModel
            {
                Overview = await BuildIndexAsync(user, utcNow, month),
                ExportDate = TimeZoneHelper.GetToday(user, utcNow)
            };
        }

        /// <summary>month 是要看的月份，傳那個月的哪一天都可以。</summary>
        public async Task<TrendsIndexViewModel> BuildIndexAsync(AppUser user, DateTime utcNow, DateTime month)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            DateTime thisWeek = GoalCalendar.WeekStart(today);
            DateTime monthStart = new DateTime(month.Year, month.Month, 1);
            DateTime nextMonth = monthStart.AddMonths(1);

            var model = new TrendsIndexViewModel();
            model.Month = monthStart;
            await FillRangeAsync(model, user, today);

            // 1. 這個月有哪幾週：看「星期日」在哪個月，所以 10/26～11/1 算 11 月；還沒到的週不列
            //    例外：看這個月時一定列出本週，不然月底跨月的那幾天會看不到本週進度
            bool isThisMonth = monthStart <= today && today < nextMonth;
            DateTime firstWeek = GoalCalendar.WeekStart(monthStart);
            for (DateTime start = firstWeek; start <= thisWeek && (start.AddDays(6) < nextMonth || (isThisMonth && start == thisWeek)); start = start.AddDays(7))
            {
                model.Weeks.Add(new TrendsWeekViewModel
                {
                    WeekStart = start,
                    WeekEnd = start.AddDays(6),
                    IsCurrent = start == thisWeek
                });
            }
            if (model.Weeks.Count == 0)
            {
                return model;    // 看的是未來的月份，沒有東西可以算
            }

            // 2. 撈：全部目標（含已封存），和這幾週的打卡。放在迴圈外面，只查 2 次
            List<Goal> goals = await db.Goals.AsNoTracking()
                .Include(g => g.Schedules)
                .Where(g => g.UserId == user.Id)
                .OrderBy(g => g.CreatedAt)
                .ToListAsync();

            DateTime lastDay = model.Weeks.Last().WeekEnd;
            List<CheckIn> checkIns = await db.CheckIns.AsNoTracking()
                .Where(c => c.Goal.UserId == user.Id && c.Status != null)
                .Where(c => c.Date >= firstWeek && c.Date <= lastDay)
                .ToListAsync();

            // 3. 算：一個目標、一週一週算
            foreach (Goal goal in goals)
            {
                var row = new TrendsGoalViewModel();
                row.GoalId = goal.Id;
                row.GoalName = goal.Name;
                row.IsArchived = goal.ArchivedAt != null;
                row.FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(goal.Schedules, lastDay));

                foreach (TrendsWeekViewModel week in model.Weeks)
                {
                    // 這個目標、這一週的打卡
                    List<CheckIn> records = checkIns
                        .Where(c => c.GoalId == goal.Id && c.Date >= week.WeekStart && c.Date <= week.WeekEnd)
                        .ToList();

                    // 應該做幾天；封存那週和之後的週不用做
                    int target = GoalCalendar.WeekTarget(goal, week.WeekStart);    
                    if (goal.ArchivedAt != null && TimeZoneHelper.GetLocalNow(user, goal.ArchivedAt.Value).Date <= week.WeekEnd)
                    {
                        target = 0;
                    }

                    // 做到幾天：只數有排的日子，沒排但做了的不算
                    int done = records.Count(c => c.Status == CheckInStatus.Done   
                        && GoalCalendar.IsScheduled(GoalCalendar.ScheduleOn(goal.Schedules, c.Date), c.Date));

                    // 一小格
                    var cell = new TrendsGoalWeekViewModel();
                    cell.WeekStart = week.WeekStart;
                    cell.IsCurrent = week.IsCurrent;
                    cell.TargetCount = target;
                    cell.DoneCount = Math.Min(target, done);    
                    cell.IsReached = target > 0 && cell.DoneCount == target;
                    row.Weeks.Add(cell);

                    if (target == 0)
                    {
                        continue;    // 這週不用做，不加進任何總數
                    }

                    // 直著加：這一週的直條（這週還沒結束也要畫，所以放在前面）
                    week.DoneCount += cell.DoneCount;
                    week.TargetCount += cell.TargetCount;

                    if (week.IsCurrent)
                    {
                        continue;    // 還沒結束的週，不算進目標和整頁的總數
                    }

                    // 橫著加：這個目標
                    row.DoneCount += cell.DoneCount;
                    row.TargetCount += cell.TargetCount;
                    row.FinishedWeekCount++;

                    // 整頁的總數
                    model.DoneCount += cell.DoneCount;
                    model.TargetCount += cell.TargetCount;
                    model.FinishedWeekCount++;
                    model.MissedCount += records.Count(c => c.Status == CheckInStatus.Missed);
                    model.SkippedCount += records.Count(c => c.Status == CheckInStatus.Skipped);

                    if (cell.IsReached)
                    {
                        row.ReachedWeekCount++;
                        model.ReachedWeekCount++;
                    }
                }

                // 這個月完全不用做的目標（還沒開始、早就封存）不列
                if (row.Weeks.Any(w => w.TargetCount > 0))
                {
                    model.Goals.Add(row);
                }
            }

            // 4. 心情和方法，月曆和「你的規律」都要用，只查一次
            Dictionary<DateTime, byte> moodByDate = await db.DailyMoods
                .Where(m => m.UserId == user.Id)
                .ToDictionaryAsync(m => m.Date, m => m.Mood);
            List<Attempt> attempts = await db.Attempts.AsNoTracking()
                .Where(a => a.Goal.UserId == user.Id)
                .ToListAsync();

            await FillCalendarAsync(model, user, today, goals, moodByDate, attempts);
            await FillInsightsAsync(model, user, today, goals, moodByDate, attempts);
            return model;
        }

        // 你的規律：撈全部有結果的打卡，算法都在 TrendsInsights
        private async Task FillInsightsAsync(TrendsIndexViewModel model, AppUser user, DateTime today, List<Goal> goals,
            Dictionary<DateTime, byte> moodByDate, List<Attempt> attempts)
        {
            // 只拿要算的三欄；心得和照片路徑用不到，全部紀錄一起撈會很大
            var records = await db.CheckIns
                .Where(c => c.Goal.UserId == user.Id && c.Status != null && c.Date <= today)
                .Select(c => new { c.GoalId, c.Date, Status = c.Status.Value })
                .ToListAsync();
            Dictionary<int, Dictionary<DateTime, CheckInStatus>> statusByGoal = records
                .GroupBy(c => c.GoalId)
                .ToDictionary(g => g.Key, g => g.ToDictionary(c => c.Date, c => c.Status));

            var insights = new TrendsInsights(goals, statusByGoal, today);
            model.MoodInsight = insights.BuildMood(moodByDate);
            model.WeekdayInsight = insights.BuildWeekday(model.FirstCheckInDate);
            model.RestInsight = insights.BuildRest();
            model.ExperimentInsight = insights.BuildExperiment(attempts);
        }

        // 每天的紀錄：月曆用 1 號到月底，匯出報告用整週。打卡查一次，再用日期分到每一天
        private async Task FillCalendarAsync(TrendsIndexViewModel model, AppUser user, DateTime today, List<Goal> goals,
            Dictionary<DateTime, byte> moodByDate, List<Attempt> attempts)
        {
            DateTime monthStart = model.Month;
            DateTime monthEnd = monthStart.AddMonths(1).AddDays(-1);

            // 第一週可能從上個月開始；最後一週可能比月底早結束，也可能跨到下個月
            DateTime from = model.Weeks.First().WeekStart;
            DateTime to = model.Weeks.Last().WeekEnd > monthEnd ? model.Weeks.Last().WeekEnd : monthEnd;

            // 1. 撈：四張卡的打卡只有結果；這裡要心得和照片，範圍也比較大，所以另外查
            List<CheckIn> checkIns = await db.CheckIns.AsNoTracking()
                .Where(c => c.Goal.UserId == user.Id && c.Date >= from && c.Date <= to)
                .ToListAsync();

            // 2. 分：同一個目標同一天只有一筆打卡（IX_Goal_Date），可以當鑰匙
            var checkInByKey = checkIns.ToDictionary(c => Tuple.Create(c.GoalId, c.Date));
            ILookup<int, Attempt> attemptsByGoal = attempts.ToLookup(a => a.GoalId);

            // 3. 組：一天一筆
            for (DateTime date = from; date <= to; date = date.AddDays(1))
            {
                byte mood;
                var day = new TrendsDayViewModel
                {
                    Date = date,
                    IsToday = date == today,
                    IsFuture = date > today,
                    Mood = moodByDate.TryGetValue(date, out mood) ? mood : (byte?)null
                };
                if (date >= monthStart && date <= monthEnd)
                {
                    model.CalendarDays.Add(day);
                }
                model.Weeks.FirstOrDefault(w => w.WeekStart <= date && date <= w.WeekEnd)?.Days.Add(day);
                if (day.IsFuture)
                {
                    continue;
                }

                foreach (Goal goal in goals)
                {
                    CheckIn checkIn;
                    checkInByKey.TryGetValue(Tuple.Create(goal.Id, date), out checkIn);
                    TrendsDayGoalViewModel row = BuildDayGoal(goal, checkIn, attemptsByGoal[goal.Id], date, today);

                    // 從開始日列到封存那天；有紀錄的一定列
                    bool isActive = date >= goal.StartDate
                        && (goal.ArchivedAt == null || date <= TimeZoneHelper.GetLocalNow(user, goal.ArchivedAt.Value).Date);
                    if (isActive || row.HasRecord)
                    {
                        day.Goals.Add(row);
                    }
                }
            }
        }

        // 一個目標在 date 那天的紀錄和方法；checkIn 可以是 null
        private static TrendsDayGoalViewModel BuildDayGoal(Goal goal, CheckIn checkIn, IEnumerable<Attempt> attempts, DateTime date, DateTime today)
        {
            GoalSchedule schedule = GoalCalendar.ScheduleOn(goal.Schedules, date);
            bool isWeeklyCount = schedule != null && schedule.FrequencyType == FrequencyType.DaysPerWeek
                && (schedule.DaysPerWeek ?? GoalCalendar.DaysInWeek) < GoalCalendar.DaysInWeek;

            var row = new TrendsDayGoalViewModel
            {
                GoalId = goal.Id,
                GoalName = goal.Name,
                IsArchived = goal.ArchivedAt != null,
                Status = checkIn?.Status,
                Note = checkIn?.Note,
                PhotoPath = checkIn?.PhotoPath,
                FrequencyText = GoalCalendar.FrequencyText(schedule),
                CanSkip = isWeeklyCount || !GoalCalendar.IsScheduled(schedule, date)
            };

            // 先看那天在不在方法期間；不在的話，前一個方法有用、而且還沒停用才算沿用
            Attempt attempt = CheckInRules.AttemptOn(attempts, date);
            if (attempt == null)
            {
                Attempt previous = GoalCalendar.CurrentAttempt(attempts, date);
                if (previous != null && GoalCalendar.StatusOf(previous, date) == AttemptStatus.Adopted)
                {
                    attempt = previous;
                    row.IsAdopted = true;
                }
            }
            if (attempt != null)
            {
                row.AttemptContent = attempt.Content;
                row.IsCurrentAttempt = attempt == GoalCalendar.CurrentAttempt(attempts, today)
                    && GoalCalendar.StatusOf(attempt, today) == AttemptStatus.Adopted;
            }
            return row;
        }

        // 月份切換的範圍，和使用者打卡了幾天
        private async Task FillRangeAsync(TrendsIndexViewModel model, AppUser user, DateTime today)
        {
            DateTime? firstStart = await db.Goals.Where(g => g.UserId == user.Id).MinAsync(g => (DateTime?)g.StartDate);
            model.FirstCheckInDate = await db.CheckIns
                .Where(c => c.Goal.UserId == user.Id && c.Status != null)
                .MinAsync(c => (DateTime?)c.Date);
            if (model.FirstCheckInDate != null)
            {
                model.UsedDayCount = (today - model.FirstCheckInDate.Value).Days + 1;
            }

            // 目標可以設成以後才開始，不擋的話最早的月份會跑到未來
            DateTime first = firstStart != null && firstStart < today ? firstStart.Value : today;
            model.FirstMonth = new DateTime(first.Year, first.Month, 1);
            model.LastMonth = new DateTime(today.Year, today.Month, 1);
        }
    }
}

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

        /// <summary>組出本週的 Goal 頁。</summary>
        public async Task<GoalIndexViewModel> BuildAsync(AppUser user, DateTime utcNow)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            DateTime weekStart = GoalCalendar.WeekStart(today);

            // 名字交給資料庫排，才會照定序（筆畫）；C# 排出來的順序不一樣
            List<Goal> goals = await db.Goals
                .AsNoTracking()
                .Include(g => g.Schedules)
                .Include(g => g.Attempts)
                .Where(g => g.UserId == user.Id && g.ArchivedAt == null)
                .OrderBy(g => g.Name)
                .ThenBy(g => g.Id)
                .ToListAsync();

            var checkIns = await db.CheckIns
                .Where(c => c.Goal.UserId == user.Id && c.Goal.ArchivedAt == null && c.Status != null)
                .Select(c => new { c.GoalId, c.Date, Status = c.Status.Value })
                .ToListAsync();
            var checkInsByGoal = checkIns.ToLookup(c => c.GoalId);

            return new GoalIndexViewModel
            {
                Greeting = GreetingAt(TimeZoneHelper.GetLocalNow(user, utcNow)),
                UserName = user.UserName,
                Today = today,
                WeekStart = weekStart,
                Goals = Sort(goals, user.SortMode)
                    .Select(g => BuildRow(g, checkInsByGoal[g.Id].ToDictionary(c => c.Date, c => c.Status), weekStart, today))
                    .ToList()
            };
        }

        private static IEnumerable<Goal> Sort(List<Goal> goals, GoalSortMode mode)
        {
            // LINQ 的 OrderBy 是穩定排序，同順位會保留資料庫排好的名字順序
            IOrderedEnumerable<Goal> pinnedFirst = goals.OrderByDescending(g => g.IsPinned);
            return mode == GoalSortMode.Name
                ? pinnedFirst
                : pinnedFirst.ThenBy(g => g.ReminderTime == null).ThenBy(g => g.ReminderTime);
        }

        private static GoalRowViewModel BuildRow(Goal goal, Dictionary<DateTime, CheckInStatus> checkIns, DateTime weekStart, DateTime today)
        {
            Attempt method = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            MethodStatus status = GoalCalendar.StatusOf(method, today);
            // 未來才開始的目標，今天還沒有生效的頻率，要看開始日那天的
            DateTime scheduleDate = goal.StartDate > today ? goal.StartDate : today;

            List<GoalCellViewModel> cells = Enumerable.Range(0, GoalCalendar.DaysInWeek)
                .Select(i => BuildCell(goal, checkIns, weekStart.AddDays(i), today))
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

        private static GoalCellViewModel BuildCell(Goal goal, Dictionary<DateTime, CheckInStatus> checkIns, DateTime date, DateTime today)
        {
            CheckInStatus recorded;
            CheckInStatus? status = checkIns.TryGetValue(date, out recorded) ? recorded : (CheckInStatus?)null;
            return new GoalCellViewModel
            {
                Date = date,
                IsToday = date == today,
                State = StateOf(goal, status, date, today)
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

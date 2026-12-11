using System;
using System.Collections.Generic;
using System.Linq;
using TryLog.Models;
using TryLog.ViewModels;

namespace TryLog.Service
{
    /// <summary>
    /// 目標的日期規則：週次、有沒有排、每週要做幾天、達標幾週、方法狀態。
    /// 只算不查資料庫，規則集中在這裡，各頁的數字才會一致。
    /// </summary>
    public static class GoalCalendar
    {
        public const int DaysInWeek = 7;

        /// <summary>星期一到星期日的簡稱，順序跟 WeekdayIndex 一樣。</summary>
        public static readonly IReadOnlyList<string> WeekdayNames = new[] { "一", "二", "三", "四", "五", "六", "日" };

        /// <summary>星期一是 0，星期日是 6。</summary>
        public static int WeekdayIndex(DateTime date)
        {
            return ((int)date.DayOfWeek + 6) % DaysInWeek;
        }

        /// <summary>回傳那天所屬那週的星期一（一週固定一到日）。</summary>
        public static DateTime WeekStart(DateTime date)
        {
            return date.Date.AddDays(-WeekdayIndex(date));
        }

        /// <summary>找出那天生效的頻率設定；那天還沒有設定就回傳 null。</summary>
        public static GoalSchedule ScheduleOn(IEnumerable<GoalSchedule> schedules, DateTime date)
        {
            return schedules
                .Where(s => s.EffectiveDate <= date)
                .OrderByDescending(s => s.EffectiveDate)
                .FirstOrDefault();
        }

        /// <summary>那天有沒有排。「一週幾天」的目標哪天做都可以，所以每天都算有排。</summary>
        public static bool IsScheduled(GoalSchedule schedule, DateTime date)
        {
            if (schedule == null)
            {
                return false;
            }
            return schedule.FrequencyType == FrequencyType.DaysPerWeek
                || schedule.Weekdays.HasFlag(FlagAt(WeekdayIndex(date)));
        }

        /// <summary>那一週要做幾天。</summary>
        public static int WeekTarget(Goal goal, DateTime weekStart)
        {
            GoalSchedule schedule = ScheduleOn(goal.Schedules, weekStart.AddDays(DaysInWeek - 1));
            if (schedule == null)
            {
                return 0;
            }

            int daysPerWeek = schedule.DaysPerWeek ?? DaysInWeek;
            if (schedule.FrequencyType == FrequencyType.DaysPerWeek && daysPerWeek < DaysInWeek)
            {
                // 週中才開始也照設定的天數，不打折（11/25 決定）
                return daysPerWeek;
            }

            // 「每天」和「指定星期幾」只數開始日以後有排的日子
            return Enumerable.Range(0, DaysInWeek)
                .Select(i => weekStart.AddDays(i))
                .Count(d => d >= goal.StartDate && IsScheduled(schedule, d));
        }

        /// <summary>已經結束的週裡，有幾週做到設定天數；沒排但做了的不算。</summary>
        public static int ReachedWeeks(Goal goal, IEnumerable<DateTime> doneDates, DateTime today)
        {
            DateTime thisWeek = WeekStart(today);
            return doneDates
                .Where(d => d < thisWeek && d >= goal.StartDate && IsScheduled(ScheduleOn(goal.Schedules, d), d))
                .GroupBy(WeekStart)
                .Count(week => week.Count() >= WeekTarget(goal, week.Key));
        }

        /// <summary>目標目前的方法：最近開始的那一次；從沒試過就回傳 null。</summary>
        public static Attempt CurrentAttempt(IEnumerable<Attempt> attempts, DateTime today)
        {
            return attempts
                .Where(a => a.StartDate <= today)
                .OrderByDescending(a => a.StartDate)
                .ThenByDescending(a => a.AttemptNo)
                .FirstOrDefault();
        }

        /// <summary>用日期和評估結果算出方法狀態。</summary>
        public static AttemptStatus StatusOf(Attempt current, DateTime today)
        {
            if (current == null)
            {
                return AttemptStatus.NotStarted;
            }

            // 可以提前評估，所以先看評估結果，再看日期
            switch (current.Result)
            {
                case AttemptResult.Useful: return AttemptStatus.Adopted;
                case AttemptResult.NotUseful: return AttemptStatus.Paused;
                default: return today <= current.EndDate ? AttemptStatus.InProgress : AttemptStatus.Pending;
            }
        }

        /// <summary>把頻率唸成一句話，例如「一週 3 天」「每週一～五」。</summary>
        public static string FrequencyText(GoalSchedule schedule)
        {
            if (schedule == null)
            {
                return string.Empty;
            }

            if (schedule.FrequencyType == FrequencyType.DaysPerWeek)
            {
                int days = schedule.DaysPerWeek ?? DaysInWeek;
                return days == DaysInWeek ? "每天" : "一週 " + days + " 天";
            }

            List<int> picked = Enumerable.Range(0, DaysInWeek)
                .Where(i => schedule.Weekdays.HasFlag(FlagAt(i)))
                .ToList();
            if (picked.Count == DaysInWeek)
            {
                return "每天";
            }

            bool isRun = picked.Count >= 3 && picked.Last() - picked.First() == picked.Count - 1;
            return "每週" + (isRun
                ? WeekdayNames[picked.First()] + "～" + WeekdayNames[picked.Last()]
                : string.Join("、", picked.Select(i => WeekdayNames[i])));
        }

        private static WeekdayFlags FlagAt(int weekdayIndex)
        {
            return (WeekdayFlags)(1 << weekdayIndex);
        }
    }
}

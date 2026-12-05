using System;
using System.Collections.Generic;
using TryLog.Models;

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// Goal 頁整頁的資料：招呼、正在看的那一週、每個目標一列，加上新增目標的表單。
    /// 數字都在後端算好，畫面只負責顯示。
    /// </summary>
    public class GoalIndexViewModel
    {
        public string Greeting { get; set; }
        public string UserName { get; set; }
        public DateTime Today { get; set; }
        public DateTime WeekStart { get; set; }

        /// <summary>正在看上一週（為了補記週末）時是 true。</summary>
        public bool IsPreviousWeek { get; set; }

        /// <summary>上一週還能補記的是星期幾，例如「六、日」；已經不能補記就是 null。</summary>
        public string BackfillDays { get; set; }

        /// <summary>看本週時，上一週還能補記、但還沒記的格子數。</summary>
        public int BackfillLeft { get; set; }

        public List<GoalRowViewModel> Goals { get; set; }
        public GoalFormViewModel Form { get; set; }

        /// <summary>送出的表單有錯時是 true，頁面載入後要重新打開視窗。</summary>
        public bool ShowForm { get; set; }
    }

    /// <summary>
    /// 週表格的一列，也就是一個目標。
    /// </summary>
    public class GoalRowViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public bool IsPinned { get; set; }
        public DateTime StartDate { get; set; }
        public bool HasStarted { get; set; }
        public int DayNumber { get; set; }
        public TimeSpan? ReminderTime { get; set; }
        public string FrequencyText { get; set; }

        /// <summary>「本週」或「上週」。</summary>
        public string WeekLabel { get; set; }
        public int WeekDone { get; set; }
        public int WeekTarget { get; set; }
        public int ReachedWeeks { get; set; }
        public MethodStatus MethodStatus { get; set; }
        public string MethodName { get; set; }
        public int MethodDone { get; set; }
        public int MethodMissed { get; set; }
        public List<GoalCellViewModel> Cells { get; set; }

        /// <summary>本週進度條的百分比，做超過設定天數也只到 100。</summary>
        public int WeekPercent
        {
            get { return WeekTarget == 0 ? 0 : Math.Min(100, WeekDone * 100 / WeekTarget); }
        }
    }

    /// <summary>
    /// 週表格的一格：某個目標的某一天，連同能不能記、為什麼鎖住。
    /// </summary>
    public class GoalCellViewModel
    {
        public DateTime Date { get; set; }
        public bool IsToday { get; set; }
        public bool IsScheduled { get; set; }
        public GoalCellState State { get; set; }
        public CheckInStatus? Status { get; set; }
        public string Note { get; set; }

        /// <summary>不能記的原因；null 代表可以記。</summary>
        public string LockReason { get; set; }

        /// <summary>這天屬於待評估的方法時是方法名稱，補記時提醒要再去評估。</summary>
        public string PendingMethod { get; set; }

        /// <summary>是不是還沒到的日子（不能點，也不用提示）。</summary>
        public bool IsFuture { get; set; }

        /// <summary>超過補記範圍（比前天更早）。</summary>
        public bool IsTooOld { get; set; }
    }

    /// <summary>
    /// 格子要畫成哪一種。Extra 是沒排但做了，不算進本週天數。
    /// </summary>
    public enum GoalCellState
    {
        BeforeStart,
        Future,
        Rest,
        Empty,
        Done,
        Missed,
        Skipped,
        Extra
    }
}

using System;
using System.Collections.Generic;

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// Goal 頁整頁的資料：招呼、這一週、每個目標一列，加上新增目標的表單。
    /// 數字都在後端算好，畫面只負責顯示。
    /// </summary>
    public class GoalIndexViewModel
    {
        public string Greeting { get; set; }
        public string UserName { get; set; }
        public DateTime Today { get; set; }
        public DateTime WeekStart { get; set; }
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
    /// 週表格的一格：某個目標的某一天。
    /// </summary>
    public class GoalCellViewModel
    {
        public DateTime Date { get; set; }
        public bool IsToday { get; set; }
        public GoalCellState State { get; set; }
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

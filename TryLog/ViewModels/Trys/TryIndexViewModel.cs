using System;
using System.Collections.Generic;
using TryLog.ViewModels.Goals;

namespace TryLog.ViewModels.Trys
{
    /// <summary>
    /// Try 頁要顯示的全部資料：三張統計卡、方法列表、目前沒有方法的目標。
    /// 數字都在 TryPageService 算好，畫面只負責排版。
    /// </summary>
    public class TryIndexViewModel
    {
        public int PendingEvaluation { get; set; }
        /// <summary>進行中的數量，含沿用中（11/25 決定）。</summary>
        public int InProgress { get; set; }
        public int NoMethod { get; set; }
        /// <summary>進行中的實驗最快幾天後結束；沒有進行中的實驗就是 null。</summary>
        public int? SoonestDaysLeft { get; set; }
        public bool HasGoals { get; set; }

        /// <summary>已經排好順序：待評估、進行中、沿用中。</summary>
        public List<TryRowViewModel> Tries { get; set; } = new List<TryRowViewModel>();
        public List<NoMethodGoalViewModel> NoMethodGoals { get; set; } = new List<NoMethodGoalViewModel>();
        public DateTime Today { get; set; }

        /// <summary>「試試新方法」視窗的目標選單，每個目標一個。</summary>
        public List<NewTryChoiceViewModel> Choices { get; set; } = new List<NewTryChoiceViewModel>();
        public TryFormViewModel Form { get; set; } = new TryFormViewModel();
        /// <summary>送出有錯時，重新畫頁面要直接打開視窗。</summary>
        public bool ShowForm { get; set; }
    }

    /// <summary>
    /// 新方法視窗裡的一個目標選項：能不能選、選了要顯示的頻率和上一輪卡在哪。
    /// </summary>
    public class NewTryChoiceViewModel
    {
        public int GoalId { get; set; }
        public string Name { get; set; }
        /// <summary>不能選的原因，例如「正在試：X」；可以選就是 null。</summary>
        public string BlockedReason { get; set; }
        public bool IsAdopted { get; set; }
        public int NextAttemptNo { get; set; }
        public string FrequencyText { get; set; }
        public string LastMethodName { get; set; }
        public string LastMinus { get; set; }
    }

    /// <summary>
    /// 列表的一列：一個目標目前的方法。
    /// </summary>
    public class TryRowViewModel
    {
        public int Id { get; set; }
        public int GoalId { get; set; }
        public string GoalName { get; set; }
        public string MethodName { get; set; }
        public int AttemptNo { get; set; }
        public StatusEnum Status { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        /// <summary>進行中：還剩幾天。待評估：已結束幾天。沿用中：沿用第幾天。</summary>
        public int DayCount { get; set; }
        /// <summary>沿用中：從哪天開始沿用。</summary>
        public DateTime AdoptedFrom { get; set; }
        /// <summary>點點從左到右一天一個；進行中和待評估是這輪每一天，沿用中是最近 21 天。</summary>
        public List<DayDotsStatus> Dots { get; set; } = new List<DayDotsStatus>();
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }

        /// <summary>做到的百分比，最多 100。</summary>
        public int Percent
        {
            get { return TargetCount == 0 ? 0 : Math.Min(100, DoneCount * 100 / TargetCount); }
        }
    }

    /// <summary>
    /// 目前沒有方法的目標：從沒試過，或上一個方法評估沒用。
    /// </summary>
    public class NoMethodGoalViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        /// <summary>試過的方法數；0 表示從沒試過。</summary>
        public int TriedCount { get; set; }
        public bool HasStarted { get; set; }
        public DateTime StartDate { get; set; }
        /// <summary>目標開始第幾天。</summary>
        public int DayNumber { get; set; }
    }

    public enum DayDotsStatus
    {
        Empty,
        Done,
        Missed,
        Skipped,
        IsToday,
        Future
    }

    public enum StatusEnum
    {
        PendingEvaluation,
        InProgress,
        StillInUse
    }
}

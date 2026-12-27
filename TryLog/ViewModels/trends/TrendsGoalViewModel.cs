using System;
using System.Collections.Generic;

namespace TryLog.ViewModels.Trends
{
    /// <summary>一個目標這個月的成績，「各目標」的一條橫條。</summary>
    public class TrendsGoalViewModel
    {
        public int GoalId { get; set; }
        public string GoalName { get; set; }
        public bool IsArchived { get; set; }        // 封存的也照算，名稱旁要標示
        public string FrequencyText { get; set; }   // 匯出報告用，例如「一週 3 天」；看最後一週的設定

        // 以下都只加已經結束的週
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }
        public int ReachedWeekCount { get; set; }   // 「1／2」的 1
        public int FinishedWeekCount { get; set; }  // 「1／2」的 2

        // 完成率：捨去小數；沒有應該做的天數就是 null，不能除以 0
        public int? Percent
        {
            get { return TargetCount == 0 ? (int?)null : DoneCount * 100 / TargetCount; }
        }

        // 每週一格，舊的在左
        public List<TrendsGoalWeekViewModel> Weeks { get; set; } = new List<TrendsGoalWeekViewModel>();
    }
}
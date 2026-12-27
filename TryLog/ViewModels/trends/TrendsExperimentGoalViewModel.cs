using System.Collections.Generic;

namespace TryLog.ViewModels.Trends
{
    /// <summary>「實驗有沒有幫助」下拉選單的一個目標，和它試過的方法。</summary>
    public class TrendsExperimentGoalViewModel
    {
        public int GoalId { get; set; }
        public string GoalName { get; set; }
        public bool IsArchived { get; set; }

        // 沒有方法時：第一個方法開始前，最多取最近 14 天
        public int BaselineDayCount { get; set; }    // 0 是一開始就用了方法
        public int? BaselinePercent { get; set; }    // 「一週幾天」的目標不滿一週時算不出來，是 null

        // 舊的在前
        public List<TrendsExperimentAttemptViewModel> Attempts { get; set; } = new List<TrendsExperimentAttemptViewModel>();
    }
}

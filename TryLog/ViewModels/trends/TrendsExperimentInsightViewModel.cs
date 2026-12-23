using System.Collections.Generic;

namespace TryLog.ViewModels.Trends
{
    /// <summary>
    /// 「實驗有沒有幫助」：上面一句總結，下面選一個目標比前後兩個方法。
    /// 總結是一個目標一票，不把所有目標的天數混在一起算。
    /// </summary>
    public class TrendsExperimentInsightViewModel
    {
        public const int EnoughCount = 3;            // 評估完幾個方法才算比較準

        public int EvaluatedAttemptCount { get; set; }
        public int ComparedGoalCount { get; set; }   // 有評估完的方法，也有「沒有方法時」可以比
        public int BetterGoalCount { get; set; }     // 比沒有方法時高；一樣高不算

        // 有評估完的方法，但沒算進總結的目標
        public List<string> ShortBaselineGoalNames { get; set; } = new List<string>();   // 沒有方法時不到 7 天
        public List<string> NoBaselineGoalNames { get; set; } = new List<string>();      // 一開始就用了方法

        public List<TrendsExperimentGoalViewModel> Goals { get; set; } = new List<TrendsExperimentGoalViewModel>();

        public bool IsUnlocked
        {
            get { return EvaluatedAttemptCount > 0; }
        }
    }
}

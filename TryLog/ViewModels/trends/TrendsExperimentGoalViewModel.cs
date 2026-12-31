using System.Collections.Generic;
using System.Linq;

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

        // 最後一個方法如果已經停用，就沒有「目前的方法」，是 null
        public TrendsExperimentAttemptViewModel CurrentAttempt
        {
            get { return Attempts.LastOrDefault(a => a.Status != AttemptStatus.Paused && a == Attempts.Last()); }
        }

        /// <summary>可以翻的每一組比較，舊的在前：方法比上一個（或沒有方法時），停用後比那個方法。</summary>
        public List<TrendsComparisonViewModel> Comparisons
        {
            get
            {
                var pairs = new List<TrendsComparisonViewModel>();
                for (int i = 0; i < Attempts.Count; i++)
                {
                    TrendsExperimentAttemptViewModel attempt = Attempts[i];
                    bool isStopped = attempt.StoppedPercent != null;
                    // 第一個方法沒有可以比的對象時不列；整個目標只有這一組才留著，畫面會寫「只試過這 1 個方法」
                    if (i > 0 || BaselinePercent != null || (Attempts.Count == 1 && !isStopped))
                    {
                        pairs.Add(new TrendsComparisonViewModel { Attempt = attempt, Previous = i > 0 ? Attempts[i - 1] : null });
                    }
                    if (isStopped)
                    {
                        pairs.Add(new TrendsComparisonViewModel { Attempt = attempt, IsStopped = true });
                    }
                }
                return pairs;
            }
        }
    }
}

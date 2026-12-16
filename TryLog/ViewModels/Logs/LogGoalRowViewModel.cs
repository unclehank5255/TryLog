using System.Collections.Generic;
using TryLog.Models;   // AttemptResult 在這裡


namespace TryLog.ViewModels.Logs
{
    /// <summary>第一層的一列：至少評估過 1 個方法的目標。</summary>
    public class LogGoalRowViewModel
    {
        public int GoalId { get; set; }
        public string Name { get; set; }
        public bool IsArchived { get; set; }

        public int EvaluatedCount { get; set; }
        public int UsefulCount { get; set; }
        public int NotUsefulCount { get; set; }

        // 最近評估的那一個方法的結果
        public AttemptResult LatestResult { get; set; }

        // 最多 3 個，舊 → 新；內容跟著篩選
        public List<LogRecentAttemptViewModel> RecentAttempts { get; set; } = new List<LogRecentAttemptViewModel>();
    }
}
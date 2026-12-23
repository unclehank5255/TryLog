using TryLog.Models;

namespace TryLog.ViewModels.Trends
{
    /// <summary>一個目標在某一天的紀錄，當日明細的一列。</summary>
    public class TrendsDayGoalViewModel
    {
        public int GoalId { get; set; }
        public string GoalName { get; set; }
        public bool IsArchived { get; set; }

        public CheckInStatus? Status { get; set; }  // null 是沒有結果，可能還是有心得或照片
        public string Note { get; set; }
        public string PhotoPath { get; set; }

        // 那天用的方法；沒有方法是 null
        public string AttemptContent { get; set; }
        public bool IsAdopted { get; set; }             // 試完覺得有用、繼續用的日子：寫「用」，不是「試」
        public bool IsCurrentAttempt { get; set; }      // 還是目標現在的方法：「沿用中」；換過新方法就是「沿用」
        public bool HasPreviousAttempt { get; set; }    // 沒有方法時才看：試過寫「沒有方法」，沒試過寫「還沒用方法」

        // 那天的頻率設定，例如「一週 3 天」
        public string FrequencyText { get; set; }
        public bool CanSkip { get; set; }           // 這天可以不做：一週幾天的目標，或沒排到的星期

        /// <summary>有結果、心得或照片，就要列出來，不收進「沒記錄」。</summary>
        public bool HasRecord
        {
            get { return Status != null || !string.IsNullOrWhiteSpace(Note) || PhotoPath != null; }
        }
    }
}

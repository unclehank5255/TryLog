using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TryLog.ViewModels.Logs
{
    /// <summary>Log 第二層（/Log/Goal/{id}）。統計卡不跟著篩選變。</summary>
    public class LogGoalViewModel
    {
        public int GoalId { get; set; }
        public string GoalName { get; set; }
        public string GoalWhy { get; set; }          // 為什麼想做，選填，沒填是 null；匯出報告用

        public bool IsArchived { get; set; }
        public string FrequencyText { get; set; }    // 今天生效的頻率
        public DateTime GoalStartDate { get; set; }

        public LogFilter Filter { get; set; }

        // 卡 1：評估過的方法
        public int EvaluatedCount { get; set; }
        public int UsefulCount { get; set; }
        public int NotUsefulCount { get; set; }

        // 卡 2：最好的一次，不算提前評估的；沒有就是 null
        public int? BestPercent { get; set; }
        public string BestAttemptContent { get; set; }

        // 卡 3：現在在試
        public LogCurrentAttemptViewModel Current { get; set; }

        // 篩選是全部，而且目前方法是進行中或待評估
        public bool ShowTryingRow { get; set; }

        // 新的在上；內容跟著篩選
        public List<LogAttemptRowViewModel> Attempts { get; set; } = new List<LogAttemptRowViewModel>();
    }
}
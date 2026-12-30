using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TryLog.ViewModels.Logs
{
    /// <summary>第二層目前的方法：統計卡「現在在試」和「還在 Try」那一列。State 是 NotStarted 或 Paused 時其他欄位沒有值。</summary>
    public class LogCurrentAttemptViewModel
    {
        // NotStarted（從沒試過）和 Paused（上一個評估沒用，或停用了）都代表「目前沒有在試的方法」
        public AttemptStatus State { get; set; }
        public int? AttemptNo { get; set; }
        public string AttemptContent { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        // 進行中：還剩幾天；待評估：已結束幾天；沿用中：沿用第幾天
        public int DayCount { get; set; }
    }
}
using System;
using TryLog.Models;

namespace TryLog.ViewModels.Logs
{
    /// <summary>第二層「評估完」的一列。</summary>
    public class LogAttemptRowViewModel
    {
        public int AttemptNo { get; set; }
        public string AttemptContent { get; set; }
        public string Minus { get; set; }               // 卡在

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int PeriodDayCount { get; set; }         // 期間共幾天

        public int? RecordedDayCount { get; set; }      // 記錄了幾天
        public bool IsEarlyEvaluated { get; set; }      // 顯示「參考就好」

        // 沒有成績時是 null，畫面顯示「—」
        public int? DoneCount { get; set; }
        public int? TargetCount { get; set; }
        public int? Percent { get; set; }

        public AttemptResult Result { get; set; }
        public bool IsAdopted { get; set; }             // 顯示「沿用中」
    }
}
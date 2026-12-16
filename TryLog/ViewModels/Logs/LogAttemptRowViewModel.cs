using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using TryLog.Models;

namespace TryLog.ViewModels.Logs
{
    /// <summary>第二層「評估完」的一列。</summary>
    public class LogAttemptRowViewModel
    {
        public int AttemptNo { get; set; }
        public string AttemptContent { get; set; }
        public string Minus { get; set; }   // 卡在

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int PeriodDayCount { get; set; }       // 整除 7 寫「N 週」，否則寫「N 天」

        public int RecordedDayCount { get; set; }       // 有結果（✓ × —）的天數
        public bool IsEarlyEvaluated { get; set; }  // 顯示「參考就好」

        public int DoneCount { get; set; }
        public int TargetCount { get; set; }

        // 應該做到 0 天時是 null，顯示「—」
        public int? Percent
        {
            get { return TargetCount == 0 ? (int?)null : Math.Min(100, DoneCount * 100 / TargetCount); }
        }

        public AttemptResult Result { get; set; }
        public bool IsAdopted { get; set; }   // 顯示「沿用中」
    }
}
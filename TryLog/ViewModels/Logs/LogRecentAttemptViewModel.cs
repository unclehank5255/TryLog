using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TryLog.ViewModels.Logs
{
    /// <summary>第一層「試過的方法」欄裡的一個方法。</summary>
    public class LogRecentAttemptViewModel
    {
        public string AttemptContent { get; set; }
        public LogRecentAttemptState State { get; set; }
        public bool IsAdopted { get; set; }   // 顯示「沿用中」
    }
}
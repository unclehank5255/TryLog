using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TryLog.ViewModels.Logs
{
    /// <summary>「匯出這個目標」整份報告的資料。</summary>
    public class LogGoalExportViewModel
    {
        // 報告最上面：目標名稱、最好的一次。跟 Log 第二層同一份資料
        public LogGoalViewModel Goal { get; set; }

        // 第 1 次、第 2 次……每個方法一筆，舊的在前
        // 先給空清單：沒有方法時，畫面跑迴圈才不會因為 null 出錯
        public List<LogAttemptDetailViewModel> Attempts { get; set; } = new List<LogAttemptDetailViewModel>();

        // 匯出日期（使用者時區的今天）
        public DateTime ExportDate { get; set; }
    }
}
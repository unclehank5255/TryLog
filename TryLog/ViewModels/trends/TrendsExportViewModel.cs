using System;

namespace TryLog.ViewModels.Trends
{
    /// <summary>
    /// 「匯出總覽」整份報告的資料。
    /// 直接用 Trends 頁的 TrendsIndexViewModel，報告的數字才會跟畫面一樣。
    /// </summary>
    public class TrendsExportViewModel
    {
        public TrendsIndexViewModel Overview { get; set; }

        // 匯出日期（使用者時區的今天）
        public DateTime ExportDate { get; set; }
    }
}

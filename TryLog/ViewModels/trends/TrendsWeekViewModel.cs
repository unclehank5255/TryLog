using System;
using System.Collections.Generic;

namespace TryLog.ViewModels.Trends
{
    /// <summary>所有目標合起來的一週，「每週完成率」的一根直條。</summary>
    public class TrendsWeekViewModel
    {
        public DateTime WeekStart { get; set; }     // 星期一
        public DateTime WeekEnd { get; set; }       // 星期日
        public bool IsCurrent { get; set; }         // 這週還沒結束：畫斜線
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }

        // 匯出報告的每日紀錄：週一到週日 7 天都有，跨月的那幾天也在
        public List<TrendsDayViewModel> Days { get; set; } = new List<TrendsDayViewModel>();

        public int? Percent
        {
            get { return TargetCount == 0 ? (int?)null : DoneCount * 100 / TargetCount; }
        }
    }
}
using System;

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

        public int? Percent
        {
            get { return TargetCount == 0 ? (int?)null : DoneCount * 100 / TargetCount; }
        }
    }
}
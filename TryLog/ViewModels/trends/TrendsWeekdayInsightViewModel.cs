using System.Collections.Generic;
using System.Linq;

namespace TryLog.ViewModels.Trends
{
    /// <summary>「星期幾最容易失敗」。滿幾天才出現看 TrendsIndexViewModel.UsedDayCount。</summary>
    public class TrendsWeekdayInsightViewModel
    {
        public const int UnlockDayCount = 14;    // 打卡滿 2 週才出現
        public const int EnoughDayCount = 28;    // 滿 4 週才算比較準

        // 固定 7 筆，星期一在前
        public List<TrendsWeekdayViewModel> Days { get; set; } = new List<TrendsWeekdayViewModel>();

        public bool HasResult
        {
            get { return Days.Any(d => d.ResultCount > 0); }
        }

        public bool HasMissed
        {
            get { return Days.Any(d => d.MissedCount > 0); }
        }
    }
}

namespace TryLog.ViewModels.Trends
{
    /// <summary>「星期幾最容易失敗」的一根長條。</summary>
    public class TrendsWeekdayViewModel
    {
        public string Name { get; set; }         // 一～日
        public int DayCount { get; set; }        // 開始打卡到今天，有幾個這個星期幾
        public int MissedCount { get; set; }     // × 的次數
        public int ResultCount { get; set; }     // ✓＋× 的次數
        public bool IsWorst { get; set; }        // 失敗率最高，標紅

        public int? MissedPercent                // 沒有 ✓ 或 × 是 null，不是 0%
        {
            get { return ResultCount == 0 ? (int?)null : MissedCount * 100 / ResultCount; }
        }
    }
}

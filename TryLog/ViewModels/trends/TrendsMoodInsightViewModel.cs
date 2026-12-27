namespace TryLog.ViewModels.Trends
{
    /// <summary>
    /// 「心情和結果」：心情好的日子和不好的日子，成功率各是多少。
    /// 天數只數有 ✓ 或 × 的日子；只記心情沒打卡，算不出成功率。
    /// </summary>
    public class TrendsMoodInsightViewModel
    {
        public const int UnlockDayCount = 3;     // 好、不好各要幾天才出現
        public const int EnoughDayCount = 14;    // 有記心情幾天以上才算比較準

        public int GoodDayCount { get; set; }    // 心情 4～5
        public int BadDayCount { get; set; }     // 心情 1～2
        public int MoodDayCount { get; set; }    // 有記心情的全部日子，含「普通」
        public int? GoodPercent { get; set; }
        public int? BadPercent { get; set; }

        public bool IsUnlocked
        {
            get { return GoodDayCount >= UnlockDayCount && BadDayCount >= UnlockDayCount; }
        }
    }
}

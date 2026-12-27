namespace TryLog.ViewModels.Trends
{
    /// <summary>
    /// 「休息有沒有用」：同一個目標跳過之後的隔天，跟其他日子的成功率比。
    /// 門檻看「隔天有 ✓ 或 ×」的天數，不看跳過幾次；隔天沒打卡的話，跳過再多次也沒有東西可以比。
    /// </summary>
    public class TrendsRestInsightViewModel
    {
        public const int UnlockDayCount = 3;     // 跳過的隔天有 ✓ 或 × 滿幾天才出現
        public const int EnoughDayCount = 5;     // 滿幾天才算比較準

        public int SkippedCount { get; set; }
        public int AfterRestDayCount { get; set; }   // 跳過的隔天有 ✓ 或 × 的天數，同一天好幾個目標算 1 天
        public int? AfterRestPercent { get; set; }   // 跳過的隔天都沒有 ✓ 或 × 時是 null
        public int? UsualPercent { get; set; }

        public bool IsUnlocked
        {
            get { return AfterRestDayCount >= UnlockDayCount && UsualPercent != null; }
        }
    }
}

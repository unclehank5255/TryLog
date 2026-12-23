namespace TryLog.ViewModels.Trends
{
    /// <summary>
    /// 「休息有沒有用」：同一個目標跳過之後的隔天，跟其他日子的成功率比。
    /// </summary>
    public class TrendsRestInsightViewModel
    {
        public const int UnlockCount = 3;        // 跳過幾次才出現
        public const int EnoughCount = 5;        // 跳過幾次以上才算比較準

        public int SkippedCount { get; set; }
        public int? AfterRestPercent { get; set; }   // 跳過的隔天都沒有 ✓ 或 × 時是 null
        public int? UsualPercent { get; set; }

        public bool IsUnlocked
        {
            get { return SkippedCount >= UnlockCount && AfterRestPercent != null && UsualPercent != null; }
        }
    }
}

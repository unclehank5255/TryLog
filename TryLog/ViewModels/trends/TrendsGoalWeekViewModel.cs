using System;

namespace TryLog.ViewModels.Trends
{
    /// <summary>一個目標的一週，「達標週數」的一小格。</summary>
    public class TrendsGoalWeekViewModel
    {
        public DateTime WeekStart { get; set; }     // 那週的星期一
        public bool IsCurrent { get; set; }         // 這週還沒結束：畫虛線格，不算進總數
        public int DoneCount { get; set; }          // 做到幾天，最多算到 TargetCount
        public int TargetCount { get; set; }        // 應該做幾天；0 代表那週不用做
        public bool IsReached { get; set; }         // 有沒有達標
    }
}
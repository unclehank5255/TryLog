using System;
using System.Collections.Generic;

namespace TryLog.ViewModels.Trends
{
    /// <summary>Trends 頁。月曆和「你的規律」之後再加。</summary>
    public class TrendsIndexViewModel
    {
        public DateTime Month { get; set; }         // 正在看的月份，用 1 號代表，例如 2026/12/1

        // 卡 1：做得怎樣（只算已經結束的週）
        public int DoneCount { get; set; }          // 36
        public int TargetCount { get; set; }        // 48
        public int MissedCount { get; set; }        // 失敗幾次
        public int SkippedCount { get; set; }       // 跳過幾次

        public int? Percent                         // 75
        {
            get { return TargetCount == 0 ? (int?)null : DoneCount * 100 / TargetCount; }
        }

        // 卡 2：達標週數
        public int ReachedWeekCount { get; set; }   // 6
        public int FinishedWeekCount { get; set; }  // 10

        // 卡 3：每週完成率，舊的在左
        public List<TrendsWeekViewModel> Weeks { get; set; } = new List<TrendsWeekViewModel>();

        // 卡 2 的小格、卡 4 各目標
        public List<TrendsGoalViewModel> Goals { get; set; } = new List<TrendsGoalViewModel>();
    }
}
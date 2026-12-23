using System;
using System.Collections.Generic;

namespace TryLog.ViewModels.Trends
{
    /// <summary>Trends 頁。四張卡和月曆跟著月份換，「你的規律」固定看全部紀錄。</summary>
    public class TrendsIndexViewModel
    {
        public DateTime Month { get; set; }         // 正在看的月份，用 1 號代表，例如 2026/12/1

        // 月份切換的範圍，都用 1 號代表
        public DateTime FirstMonth { get; set; }    // 最早的目標開始的月份
        public DateTime LastMonth { get; set; }     // 這個月（使用者時區）
        public bool HasPreviousMonth { get { return Month > FirstMonth; } }
        public bool HasNextMonth { get { return Month < LastMonth; } }

        // 判斷新使用者、第一週、「資料還少」；看全部紀錄，不是只看這個月
        public DateTime? FirstCheckInDate { get; set; }    // 最早有結果的打卡日期；沒打過卡是 null
        public int UsedDayCount { get; set; }              // 從 FirstCheckInDate 到今天幾天，頭尾都算；沒打過卡是 0

        // 沒打過卡，或這個月沒有要做的目標，就沒有東西可以匯出
        public bool CanExport { get { return FirstCheckInDate != null && Goals.Count > 0; } }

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

        // 月曆：這個月每天一筆，1 號在前
        public List<TrendsDayViewModel> CalendarDays { get; set; } = new List<TrendsDayViewModel>();

        // 你的規律：用全部紀錄算，不跟著 Month 換
        public TrendsMoodInsightViewModel MoodInsight { get; set; } = new TrendsMoodInsightViewModel();
        public TrendsWeekdayInsightViewModel WeekdayInsight { get; set; } = new TrendsWeekdayInsightViewModel();
        public bool IsWeekdayUnlocked
        {
            get { return UsedDayCount >= TrendsWeekdayInsightViewModel.UnlockDayCount && WeekdayInsight.HasResult; }
        }
        public TrendsRestInsightViewModel RestInsight { get; set; } = new TrendsRestInsightViewModel();
        public TrendsExperimentInsightViewModel ExperimentInsight { get; set; } = new TrendsExperimentInsightViewModel();
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using TryLog.Models;

namespace TryLog.ViewModels.Trends
{
    /// <summary>一天的紀錄：月曆的一格，和點下去看到的當日明細。</summary>
    public class TrendsDayViewModel
    {
        public DateTime Date { get; set; }
        public bool IsToday { get; set; }
        public bool IsFuture { get; set; }          // 還沒到的日子不能點
        public byte? Mood { get; set; }             // 1～5；沒記是 null

        // 那天看得到的目標，照建立順序；還沒到的日子是空的
        public List<TrendsDayGoalViewModel> Goals { get; set; } = new List<TrendsDayGoalViewModel>();

        // 做到幾個目標；沒排但做了的也算
        public int DoneCount
        {
            get { return Goals.Count(g => g.Status == CheckInStatus.Done); }
        }

        public bool HasPhoto
        {
            get { return Goals.Any(g => g.PhotoPath != null); }
        }
    }
}

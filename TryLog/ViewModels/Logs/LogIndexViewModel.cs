using System.Collections.Generic;

namespace TryLog.ViewModels.Logs
{
    /// <summary>Log 第一層（/Log）。統計卡不跟著篩選變。</summary>
    public class LogIndexViewModel
    {
        public LogFilter Filter { get; set; }

        // 卡 1：評估過的方法
        public int EvaluatedCount { get; set; }
        public int UsefulCount { get; set; }
        public int NotUsefulCount { get; set; }

        // 卡 2：找到有用方法的目標 X／Y，Y 含已封存
        public int UsefulGoalCount { get; set; }
        public int EvaluatedGoalCount { get; set; }

        // 卡 3：進行中＋待評估，不含沿用中
        public int UnevaluatedCount { get; set; }

        public List<LogGoalRowViewModel> Goals { get; set; } = new List<LogGoalRowViewModel>();
    }
}
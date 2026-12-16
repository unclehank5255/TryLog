using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using TryLog.Models;
using TryLog.ViewModels.Trys;

namespace TryLog.ViewModels.Logs
{
    /// <summary>Log 詳細視窗：點第二層「評估完」的一列打開。</summary>
    public class LogAttemptDetailViewModel
    {
        // 標題「想抽時先喝水 沒用」
        public string AttemptContent { get; set; }
        public AttemptResult Result { get; set; }

        // 副標「戒菸・第 2 次實驗・10/24～11/6（2 週）・每天」
        public string GoalName { get; set; }
        public int AttemptNo { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int PeriodDayCount { get; set; }            // 整除 7 寫「N 週」，否則寫「N 天」
        public string FrequencyText { get; set; }

        // 「完成率 43%　成功 6 ÷ 應該做到 14 天」
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }
        public int? Percent
        {
            get { return TargetCount == 0 ? (int?)null : Math.Min(100, DoneCount * 100 / TargetCount); }
        }

        // 事實列（共用 _AttemptFacts，用字照 Try）
        public AttemptFactsViewModel Facts { get; set; }
        public bool IsEarlyEvaluated { get; set; }   // 事實列旁邊標「參考就好」

        public string Plus { get; set; }
        public string Minus { get; set; }

        // StartDate～EndDate 每天一筆，新的在前；交給共用的 _RecordDays 分週
        public List<RecordDayViewModel> RecordDays { get; set; } = new List<RecordDayViewModel>();
    }
}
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
        // 標題
        public int GoalId { get; set; }                 // 照片的網址要用
        public string GoalName { get; set; }
        public int AttemptNo { get; set; }
        public string AttemptContent { get; set; }
        public AttemptResult Result { get; set; }

        // 期間
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int PeriodDayCount { get; set; }
        public string FrequencyText { get; set; }

        // 評估時存好的成績；沒有就是 null
        public int? DoneCount { get; set; }
        public int? TargetCount { get; set; }
        public int? Percent { get; set; }
        public bool IsEarlyEvaluated { get; set; }      // 顯示「參考就好」

        public string Plus { get; set; }
        public string Minus { get; set; }

        public AttemptFactsViewModel Facts { get; set; }    // 試了幾天、成功、沒做到、平均心情
        public List<RecordDayViewModel> RecordDays { get; set; } = new List<RecordDayViewModel>();
    }}
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using TryLog.Models;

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

        // 「記錄 12 天・失敗 5・跳過 1・平均心情」
        public int RecordedDayCount { get; set; }        // 有結果（✓ × —）的天數
        public bool IsEarlyEvaluated { get; set; }   // 記錄天數後加「參考就好」
        public int MissedCount { get; set; }
        public int SkippedCount { get; set; }
        public byte? AverageMood { get; set; }       // 四捨五入成 1～5；都沒記是 null

        public string Plus { get; set; }
        public string Minus { get; set; }

        // 新的週在上
        public List<LogWeekViewModel> Weeks { get; set; } = new List<LogWeekViewModel>();
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using TryLog.ViewModels.Trys;

namespace TryLog.ViewModels.Logs
{
    /// <summary>詳細視窗的一週，從方法開始日每 7 天一組。</summary>
    public class LogWeekViewModel
    {
        public int WeekNo { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        // 週標題「成功 2／7」
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }

        public bool IsOpen { get; set; }   // 最新一週展開，其他收起

        // 新的在上；沒記錄的日子也要有，View 才能收成「11/1～11/2 沒記錄」
        public List<RecordDayViewModel> Days { get; set; } = new List<RecordDayViewModel>();
    }
}
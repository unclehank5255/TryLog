using System;
using System.Collections.Generic;
using TryLog.Models;

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// Goal 頁整頁的資料：橫幅、正在看的那一週、每個目標一列，加上新增目標的表單。
    /// 數字都在後端算好，畫面只負責顯示。
    /// </summary>
    public class GoalIndexViewModel
    {
        public DateTime Today { get; set; }
        public DateTime WeekStart { get; set; }

        /// <summary>正在看上一週（為了補記週末）時是 true。</summary>
        public bool IsPreviousWeek { get; set; }

        public List<GoalRowViewModel> Goals { get; set; }

        /// <summary>最上面的橫幅。</summary>
        public GoalHeroViewModel Hero { get; set; }

        /// <summary>表格右上角要不要放換週的按鈕；引導時不放，除非有目標上週就開始了，要能補記。</summary>
        public bool ShowWeekNav { get; set; }

        /// <summary>表格上方的心情列，正在看的那一週每天一格。</summary>
        public List<MoodDayViewModel> Moods { get; set; }

        /// <summary>已封存的目標，新的在前面。</summary>
        public List<ArchivedGoalViewModel> Archived { get; set; }

        public GoalSortMode SortMode { get; set; }

        public GoalFormViewModel Form { get; set; }

        /// <summary>送出的表單有錯時是 true，頁面載入後要重新打開視窗。</summary>
        public bool ShowForm { get; set; }

        /// <summary>編輯目標送出有錯時是那個目標的 Id，視窗要用編輯模式打開；新增時是 null。</summary>
        public int? EditGoalId { get; set; }

        /// <summary>正在編輯的目標已經開始了：改頻率要等下週一才生效。</summary>
        public bool EditGoalStarted { get; set; }
    }

    /// <summary>
    /// 已封存列表的一列。
    /// </summary>
    public class ArchivedGoalViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string FrequencyText { get; set; }

        /// <summary>封存那天（使用者時區）。</summary>
        public DateTime ArchivedOn { get; set; }
    }

    /// <summary>
    /// 週表格的一列，也就是一個目標。
    /// </summary>
    public class GoalRowViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public bool IsPinned { get; set; }
        public DateTime StartDate { get; set; }
        public bool HasStarted { get; set; }

        /// <summary>沒有方法的第幾天；有方法時不用。</summary>
        public int DayNumber { get; set; }
        public TimeSpan? ReminderTime { get; set; }
        public string FrequencyText { get; set; }

        /// <summary>「本週」或「上週」。</summary>
        public string WeekLabel { get; set; }
        public int WeekDone { get; set; }
        public int WeekTarget { get; set; }
        public int ReachedWeekCount { get; set; }
        public AttemptStatus AttemptStatus { get; set; }

        /// <summary>還在引導第 2 步（一個方法都沒試過），改放明顯的「加入方法」按鈕。</summary>
        public bool IsAddingFirstMethod { get; set; }

        /// <summary>方法今天才開始，還沒有紀錄可以數。</summary>
        public bool IsAttemptFirstDay { get; set; }
        public string AttemptContent { get; set; }
        public int AttemptDone { get; set; }
        public int AttemptMissed { get; set; }
        public List<GoalCellViewModel> Cells { get; set; }

        /// <summary>編輯視窗要帶入的「為什麼想做」。</summary>
        public string Why { get; set; }

        /// <summary>編輯視窗要帶入的頻率：最新的那一筆設定（下週一才生效的也算）。</summary>
        public FrequencyType EditFrequencyType { get; set; }
        public int EditDaysPerWeek { get; set; }
        public WeekdayFlags EditWeekdays { get; set; }

        /// <summary>封存前要跳的確認文字；沒有方法時是 null，直接封存。</summary>
        public string ArchiveMessage { get; set; }

        /// <summary>「加到行事曆」視窗的說明，例如「從今天起，每天 22:30」；沒設提醒時間是 null。</summary>
        public string CalendarText { get; set; }

        /// <summary>內容先填好的 Google 日曆連結；沒設提醒時間是 null，選單就不出現。</summary>
        public string GoogleCalendarUrl { get; set; }

        /// <summary>本週進度條的百分比，做超過設定天數也只到 100。</summary>
        public int WeekPercent
        {
            get { return WeekTarget == 0 ? 0 : Math.Min(100, WeekDone * 100 / WeekTarget); }
        }
    }

    /// <summary>
    /// 週表格的一格：某個目標的某一天，連同能不能記、為什麼鎖住。
    /// </summary>
    public class GoalCellViewModel
    {
        public DateTime Date { get; set; }
        public bool IsToday { get; set; }
        public bool IsScheduled { get; set; }
        public GoalCellState State { get; set; }
        public CheckInStatus? Status { get; set; }
        public string Note { get; set; }

        /// <summary>照片的版本（隨機檔名），沒照片是 null；網址帶著它，刪掉重傳後瀏覽器才不會拿到舊的。</summary>
        public string PhotoVersion { get; set; }

        /// <summary>不能記的原因；null 代表可以記。</summary>
        public string LockReason { get; set; }

        /// <summary>這天屬於待評估的方法時是方法名稱，補記時提醒要再去評估。</summary>
        public string PendingAttemptContent { get; set; }

        /// <summary>是不是還沒到的日子（不能點，也不用提示）。</summary>
        public bool IsFuture { get; set; }

        /// <summary>超過補記範圍（比前天更早）。</summary>
        public bool IsTooOld { get; set; }
    }

    /// <summary>
    /// 心情列的一格。心情一天一個，不跟著目標，所以只有補記範圍會鎖，評估過的方法不影響。
    /// </summary>
    public class MoodDayViewModel
    {
        /// <summary>心情 1～5 的名稱，第 0 個對應 1。</summary>
        public static readonly IReadOnlyList<string> Labels = new[] { "很差", "不太好", "普通", "不錯", "很好" };

        public DateTime Date { get; set; }
        public byte? Mood { get; set; }
        public bool IsToday { get; set; }
        public bool IsFuture { get; set; }

        /// <summary>不能記的原因；null 代表可以記。</summary>
        public string LockReason { get; set; }

        public string Label
        {
            get { return Mood == null ? null : Labels[Mood.Value - 1]; }
        }
    }

    /// <summary>
    /// 格子要畫成哪一種。Extra 是沒排但做了，不算進本週天數。
    /// </summary>
    public enum GoalCellState
    {
        BeforeStart,
        Future,
        Rest,
        Empty,
        Done,
        Missed,
        Skipped,
        Extra
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using TryLog.Models;
using TryLog.ViewModels.Goals;

namespace TryLog.ViewModels.Trys
{
    /// <summary>
    /// Try 頁要顯示的全部資料：橫幅、方法列表、目前沒有方法的目標。
    /// 數字都在 TryPageService 算好，畫面只負責排版。
    /// </summary>
    public class TryIndexViewModel
    {
        public int PendingCount { get; set; }
        /// <summary>在試的數量，不含沿用中（照 TryPage 設計稿）。</summary>
        public int InProgressCount { get; set; }
        public int NoAttemptGoalCount { get; set; }
        public bool HasGoals { get; set; }
        /// <summary>橫幅卡片上的方法：最早試完的，沒有就放最快結束的；都沒有就是 null。</summary>
        public AttemptRowViewModel BannerAttempt { get; set; }

        /// <summary>已經排好順序：待評估、進行中、沿用中。</summary>
        public List<AttemptRowViewModel> Attempts { get; set; } = new List<AttemptRowViewModel>();
        public List<NoAttemptGoalViewModel> NoAttemptGoals { get; set; } = new List<NoAttemptGoalViewModel>();
        public DateTime Today { get; set; }

        /// <summary>「試試新方法」視窗的目標選單，每個目標一個。</summary>
        public List<NewAttemptChoiceViewModel> Choices { get; set; } = new List<NewAttemptChoiceViewModel>();
        public TryFormViewModel NewAttempt { get; set; } = new TryFormViewModel();
        public TryRenameViewModel Rename { get; set; } = new TryRenameViewModel();
        public TryEvaluateViewModel Evaluate { get; set; } = new TryEvaluateViewModel();
        public OpenModal OpenModal { get; set; }
        /// <summary>從 Goal 頁點方法進來時，要自動打開哪個目標的「這輪紀錄」；沒有就是 null。</summary>
        public int? OpenRecordGoalId { get; set; }
    }
    public class TryRenameViewModel
    {
        public int GoalId { get; set; }
        public int AttemptNo { get; set; }
        [Required(ErrorMessage = "請輸入具體作法")]
        [StringLength(30, ErrorMessage = "具體作法最多 30 個字")]
        public string AttemptContent { get; set; } = string.Empty;
    }
    /// <summary>
    /// 新方法視窗裡的一個目標選項：能不能選、選了要顯示的頻率和上一輪卡在哪。
    /// </summary>
    public class NewAttemptChoiceViewModel
    {
        public int GoalId { get; set; }
        public string Name { get; set; }
        /// <summary>不能選的原因，例如「正在試：X」；可以選就是 null。</summary>
        public string BlockedReason { get; set; }
        public bool IsAdopted { get; set; }
        public int NextAttemptNo { get; set; }
        public string FrequencyText { get; set; }
        public string LastAttemptContent { get; set; }
        public string LastMinus { get; set; }
    }

    /// <summary>
    /// 列表的一列：一個目標目前的方法。
    /// </summary>
    public class AttemptRowViewModel
    {
        // hidden 欄位：正常一定會送；沒送代表 View 寫錯或被改過，第 1 站就擋下
        [Required]
        public int? GoalId { get; set; }

        [Required]
        public int? AttemptNo { get; set; }
        public string GoalName { get; set; }
        public string AttemptContent { get; set; }
        public AttemptStatus Status { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        /// <summary>進行中：還剩幾天。待評估：已結束幾天。沿用中：沿用第幾天。</summary>
        public int DayCount { get; set; }
        /// <summary>沿用中：從哪天開始沿用。</summary>
        public DateTime AdoptedFrom { get; set; }
        /// <summary>點點從左到右一天一個；進行中和待評估是這輪每一天，沿用中是最近 21 天。</summary>
        public List<DayDotsStatus> Dots { get; set; } = new List<DayDotsStatus>();
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }
        /// <summary>這輪過了幾天，含今天。</summary>
        public int ElapsedDayCount { get; set; }
        /// <summary>圓環走到哪：這輪過了百分之幾。</summary>
        public int ElapsedPercent { get; set; }
    }

    /// <summary>
    /// 目前沒有方法的目標：從沒試過、上一個方法評估沒用，或有用但停用了。
    /// </summary>
    public class NoAttemptGoalViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public bool HasStarted { get; set; }
        public DateTime StartDate { get; set; }
        /// <summary>沒有方法的第幾天。</summary>
        public int DayNumber { get; set; }
    }

    /// <summary>
    /// 評估視窗：上半部是顯示用（GET 時從資料庫填），下半部是使用者送出的（POST 時接收）。
    /// </summary>
    public class TryEvaluateViewModel
    {
        // ===== 用來找出是哪一筆 Attempt（hidden 欄位送回來） =====

        public int GoalId { get; set; }
        public int AttemptNo { get; set; }   // 跟 GoalId 一起對到唯一一筆（IX_Goal_AttemptNo）

        // ===== 顯示用：POST 時不相信這些值，要重畫就從資料庫重撈 =====

        public string GoalName { get; set; }
        public string AttemptContent { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public DateTime Today { get; set; }
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }
        public int Percent
        {
            get { return TargetCount == 0 ? 0 : Math.Min(100, DoneCount * 100 / TargetCount); }
        }
        /// <summary>圓環走到哪：這輪過了百分之幾。</summary>
        public int ElapsedPercent { get; set; }
        /// <summary>還沒過結束日就評估：只算到昨天，而且不能選「還看不出來」。</summary>
        public bool IsEarly { get; set; }
        /// <summary>提前評估時還剩幾天，今天是最後一天就是 0。</summary>
        public int RemainingDayCount { get; set; }
        /// <summary>提前評估時沒過完的是第幾週；不是「一週幾天」的目標，或剛好滿一週，就是 null。</summary>
        public int? UnfinishedWeekNo { get; set; }
        /// <summary>那一週照幾天算，跟 UnfinishedWeekNo 一起有值。</summary>
        public int? WeeklyTargetCount { get; set; }

        // ===== 使用者輸入：POST 時接收 =====

        // 三選一；? 讓「沒選」變成 null，[Required] 才擋得到
        [Required(ErrorMessage = "請選擇這個方法有沒有用")]
        public EvaluateChoice? Choice { get; set; }

        // 只有選「還看不出來」才會送；其他兩個選項不會送，所以用 ? 允許 null
        // [Range] 擋掉被亂改的值（例如 999）；null 不會被 [Range] 擋
        [Range(1, 4, ErrorMessage = "再試幾週只能選 1～4 週")]
        public int? ExtendWeeks { get; set; }

        // 長度跟資料庫 Attempt.Plus 一致，超過就在第 1 站擋下，不會到存檔才炸掉
        [StringLength(200, ErrorMessage = "「做得好的」最多 200 字")]
        public string Plus { get; set; }

        [StringLength(200, ErrorMessage = "「卡住的」最多 200 字")]
        public string Minus { get; set; }

        // 「接下來呢？」選的；選「還看不出來」不會送，是 null
        public EvaluateNextStep? NextStep { get; set; }
        public AttemptFactsViewModel Facts { get; set; } = new AttemptFactsViewModel();
        // 這輪紀錄：每天一筆，新的在上面；畫到 to（待評估到 EndDate、提前評估到昨天）
        public List<RecordDayViewModel> RecordDays { get; set; } = new List<RecordDayViewModel>();
    }
    /// <summary>
    /// 這輪紀錄視窗：圓環和每日紀錄。
    /// 兩者用同一個 From～To 算，數字才會對得上（進行中到今天、待評估到 EndDate、沿用中最近 21 天）。
    /// </summary>
    public class TryRecordViewModel
    {
        public int GoalId { get; set; }
        public int AttemptNo { get; set; }
        public AttemptStatus Status { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        /// <summary>沿用中：從哪天開始沿用。</summary>
        public DateTime AdoptedFrom { get; set; }
        public DateTime Today { get; set; }
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int DoneCount { get; set; }
        public int TargetCount { get; set; }
        public int Percent
        {
            get { return TargetCount == 0 ? 0 : Math.Min(100, DoneCount * 100 / TargetCount); }
        }
        public AttemptFactsViewModel Facts { get; set; } = new AttemptFactsViewModel();
        /// <summary>From～To 每天一筆，新的在前。</summary>
        public List<RecordDayViewModel> RecordDays { get; set; } = new List<RecordDayViewModel>();
    }

    /// <summary>
    /// 圓環下面的事實列（_AttemptFacts），評估視窗和這輪紀錄視窗共用。
    /// 數字在 TryPageService.BuildFacts 算好；0 次的項目畫面上不顯示。
    /// </summary>
    public class AttemptFactsViewModel
    {
        /// <summary>試了幾天：開始日到昨天（已結束到 EndDate）；沿用中不顯示，是 null。</summary>
        public int? TriedDayCount { get; set; }
        /// <summary>實際做到幾天，不設上限；DoneCount 最多算到目標天數。</summary>
        public int ActualDoneCount { get; set; }
        public int MissedCount { get; set; }
        public int SkippedCount { get; set; }
        /// <summary>有記心情的日子取平均（1～5）；都沒記就是 null。</summary>
        public byte? AverageMood { get; set; }
    }

    /// <summary>
    /// 每日紀錄清單（_RecordDays），評估視窗和這輪紀錄視窗共用。
    /// 只管怎麼畫，範圍和資料由呼叫的那一頁準備好。
    /// </summary>
    public class RecordListViewModel
    {
        public int GoalId { get; set; }
        /// <summary>分週從這天起算，每 7 天一組。</summary>
        public DateTime From { get; set; }
        /// <summary>範圍包含今天才給；今天沒打卡時顯示「還沒打卡」那一行。</summary>
        public DateTime? Today { get; set; }
        public string Title { get; set; }
        /// <summary>一打開就展開（評估視窗先收起來）。</summary>
        public bool IsOpen { get; set; }
        /// <summary>週標題要不要寫「第 N 週」；沿用中不是從方法開始日算，不寫。</summary>
        public bool ShowWeekNo { get; set; }
        public List<RecordDayViewModel> Days { get; set; } = new List<RecordDayViewModel>();
    }

    /// <summary>這輪紀錄裡的一天：結果、心情、心得、照片（CheckIn 和 DailyMood 合在一起）。</summary>
    public class RecordDayViewModel
    {
        public DateTime Date { get; set; }

        // null：只有心情、沒打卡；或打了卡又取消（心得還留著）
        public CheckInStatus? Status { get; set; }

        // null：那天沒記心情（心情在 DailyMood，一天一筆，不屬於任何目標）
        public byte? Mood { get; set; }

        public string Note { get; set; }
        public string PhotoPath { get; set; }
    }
    public enum DayDotsStatus
    {
        Empty,
        Done,
        Missed,
        Skipped,
        IsToday,
        Future
    }

    /// <summary>評估表單上使用者的選擇（只用在表單，不存資料庫）。</summary>
    public enum EvaluateChoice
    {
        Useful,
        NotUseful,
        Undetermined   // 還看不出來 → 延長這一輪，Result 維持 null
    }

    /// <summary>決定要打開哪個模態視窗。</summary>
    public enum OpenModal
    {
        None,
        NewTry,
        Evaluate,
        Rename
    }
}

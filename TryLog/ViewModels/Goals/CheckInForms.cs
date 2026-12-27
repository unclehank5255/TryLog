using System;
using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;
using TryLog.Models;

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// 打卡送上來的資料：哪個目標、哪一天、記什麼結果（空的代表清除）。
    /// 日期由前端帶，因為可以補記；能不能記由後端再檢查一次。
    /// </summary>
    public class CheckInForm
    {
        [Required]
        public int? GoalId { get; set; }

        [Required]
        public DateTime? Date { get; set; }

        public CheckInStatus? Status { get; set; }
    }

    /// <summary>
    /// 底部欄自動儲存的心得。
    /// </summary>
    public class CheckInNoteForm
    {
        [Required]
        public int? GoalId { get; set; }

        [Required]
        public DateTime? Date { get; set; }

        // 允許 < 這類字元，顯示時由 Razor 編碼，不會變成 HTML
        [AllowHtml]
        [StringLength(200, ErrorMessage = "心得最多 200 個字")]
        public string Note { get; set; }
    }

    /// <summary>
    /// 指定某個目標的某一天，上傳和刪除照片用。
    /// </summary>
    public class CheckInKeyForm
    {
        [Required]
        public int? GoalId { get; set; }

        [Required]
        public DateTime? Date { get; set; }
    }

    /// <summary>
    /// 記某一天的心情：1 很差 ～ 5 很好。心情一天一個，不跟著目標。
    /// </summary>
    public class MoodForm
    {
        [Required]
        public DateTime? Date { get; set; }

        [Required]
        [Range(1, 5)]
        public byte? Mood { get; set; }
    }
}

using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace TryLog.ViewModels.Trys
{
    /// <summary>
    /// 「試試新方法」表單送回來的欄位。
    /// 目標能不能開新方法要查資料庫，放在 Controller 檢查。
    /// </summary>
    public class TryFormViewModel : IValidatableObject
    {
        public static readonly int[] AllowedDays = { 7, 14, 21, 28 };

        [Required(ErrorMessage = "請選擇目標")]
        public int? GoalId { get; set; }

        [Required(ErrorMessage = "請輸入具體作法")]
        [StringLength(30, ErrorMessage = "具體作法最多 30 個字")]
        public string AttemptContent { get; set; } = string.Empty;

        public int AttemptDays { get; set; } = 7;

        /// <summary>試驗天數只能是 1～4 週。</summary>
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!AllowedDays.Contains(AttemptDays))
            {
                yield return new ValidationResult("試驗天數必須是 7、14、21 或 28 天", new[] { nameof(AttemptDays) });
            }
        }
    }
}

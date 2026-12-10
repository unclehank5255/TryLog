using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace TryLog.ViewModels.Trys
{
    public class TryFormViewModel : IValidatableObject
    {
        // 使用者目前選取的值（提交表單時帶回後端）
        [Required(ErrorMessage = "請選擇目標")]
        public int? SelectedCategoryId { get; set; }

        // 下拉選單的選項清單
        public IEnumerable<SelectListItem> CategoryOptions { get; set; } = new List<SelectListItem>();
       
        [Required(ErrorMessage = "請輸入具體作法")]
        public string Action { get; set; }
        public string Frequency { get; set; }
        public string Preview { get; set; }
        public int TrialDays { get; set; }
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var allowedDays = new[] { 7, 14, 21, 28 };
            if (!allowedDays.Contains(TrialDays))
            {
                yield return new ValidationResult("試驗天數必須是 7、14、21 或 28 天",
                    new[] { nameof(TrialDays) });
            }
        }
    }
}
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web.Mvc;
using TryLog.Models;

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// 新增目標的表單。
    /// 兩種頻率要填的欄位不同，單一欄位的 Attribute 驗不到，所以加上 IValidatableObject。
    /// </summary>
    public class GoalFormViewModel : IValidatableObject
    {
        private const int AllWeekdays = 127;
        private static readonly DateTime EarliestStart = new DateTime(2000, 1, 1);
        private static readonly DateTime LatestStart = new DateTime(2100, 1, 1);

        // 名稱含 <b 之類的字會被 ASP.NET 擋成錯誤頁；允許輸入，顯示時由 Razor 編碼
        [AllowHtml]
        [Required(ErrorMessage = "請輸入目標名稱")]
        [StringLength(20, ErrorMessage = "目標名稱最多 20 個字")]
        public string Name { get; set; }

        [AllowHtml]
        [StringLength(100, ErrorMessage = "為什麼想做最多 100 個字")]
        public string Why { get; set; }

        [EnumDataType(typeof(FrequencyType), ErrorMessage = "請選擇頻率")]
        public FrequencyType FrequencyType { get; set; }

        public int DaysPerWeek { get; set; } = 7;

        /// <summary>勾選的星期幾，每個值是 WeekdayFlags 的一個位元（1、2、4…64）。</summary>
        public int[] Weekdays { get; set; }

        [Required(ErrorMessage = "請選擇開始日期")]
        public DateTime? StartDate { get; set; }

        public TimeSpan? ReminderTime { get; set; }

        /// <summary>把勾選的星期幾合成一個 WeekdayFlags。</summary>
        public WeekdayFlags ToWeekdayFlags()
        {
            WeekdayFlags flags = WeekdayFlags.None;
            if (Weekdays != null)
            {
                foreach (int day in Weekdays)
                {
                    flags |= (WeekdayFlags)day;
                }
            }
            return flags;
        }

        /// <summary>檢查頻率、開始日期和提醒時間的範圍。</summary>
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (FrequencyType == FrequencyType.DaysPerWeek && (DaysPerWeek < 1 || DaysPerWeek > 7))
            {
                yield return new ValidationResult("一週要做 1 到 7 天", new[] { "DaysPerWeek" });
            }

            int flags = (int)ToWeekdayFlags();
            if (FrequencyType == FrequencyType.SpecificDays && (flags < 1 || flags > AllWeekdays))
            {
                yield return new ValidationResult("請至少選一天", new[] { "Weekdays" });
            }

            if (StartDate < EarliestStart || StartDate >= LatestStart)
            {
                yield return new ValidationResult("開始日期超出範圍", new[] { "StartDate" });
            }

            // 只填「7」會被轉成 7 天，存進 SQL 的 time 欄位會丟例外
            if (ReminderTime < TimeSpan.Zero || ReminderTime >= TimeSpan.FromDays(1))
            {
                yield return new ValidationResult("提醒時間格式不正確", new[] { "ReminderTime" });
            }
        }
    }
}

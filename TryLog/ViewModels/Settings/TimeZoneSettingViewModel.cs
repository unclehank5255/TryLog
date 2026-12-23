using System;
using System.Collections.Generic;

namespace TryLog.ViewModels.Settings
{
    /// <summary>
    /// 設定視窗的時區那一列：有哪些選項、選到哪個、有沒有還沒生效的更改。
    /// 改時區明天才生效，不顯示日期的話，使用者會以為沒改成功。
    /// </summary>
    public class TimeZoneSettingViewModel
    {
        public List<TimeZoneOptionViewModel> Options { get; set; }
        public string SelectedId { get; set; }

        /// <summary>更改會在哪一天生效；沒有更改或已經生效時是空的。</summary>
        public DateTime? PendingEffectiveDate { get; set; }
    }
}

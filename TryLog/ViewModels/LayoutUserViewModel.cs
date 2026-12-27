using System.Globalization;
using TryLog.Models;
using TryLog.ViewModels.Settings;

namespace TryLog.ViewModels
{
    /// <summary>
    /// 登入後每一頁的版型都要用的使用者資料（側邊欄、頭像、深淺色、設定視窗）。
    /// 不直接把 AppUser 給版型，避免密碼雜湊那類欄位跑進畫面。
    /// </summary>
    public class LayoutUserViewModel
    {
        public string UserName { get; set; }
        public string Email { get; set; }
        public byte AvatarColor { get; set; }
        public ThemeName Theme { get; set; }
        public bool HasPassword { get; set; }    // 只用 Google 登入的帳號是 false
        public TimeZoneSettingViewModel TimeZone { get; set; }

        /// <summary>瀏覽器訂閱通知要用的公鑰；網站沒設定推播時是 null。</summary>
        public string PushPublicKey { get; set; }

        /// <summary>自動提醒有沒有開；關著時，畫面不能寫「會跳出提醒」。</summary>
        public bool IsReminderEnabled { get; set; }

        /// <summary>頭像上的字：名稱的第一個字。</summary>
        public string Initial
        {
            get
            {
                // 第一個字可能是 emoji（佔兩個 char），只拿一個 char 會變亂碼
                return StringInfo.GetNextTextElement(UserName).ToUpperInvariant();
            }
        }
    }
}

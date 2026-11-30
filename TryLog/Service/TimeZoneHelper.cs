using System;
using TimeZoneConverter;

namespace TryLog.Service
{
    /// <summary>
    /// 把瀏覽器給的 IANA 時區（Asia/Taipei）轉成 Windows 時區 Id（Taipei Standard Time）。
    /// .NET Framework 的 TimeZoneInfo 只認 Windows 格式，收到 IANA 名稱會丟例外。
    /// </summary>
    public static class TimeZoneHelper
    {
        public const string DefaultTimeZoneId = "Taipei Standard Time";

        /// <summary>回傳可以存進 User.TimeZone 的 Windows 時區 Id；認不得就回傳台北時間。</summary>
        public static string ToWindowsId(string ianaOrWindowsId)
        {
            if (string.IsNullOrWhiteSpace(ianaOrWindowsId))
            {
                return DefaultTimeZoneId;
            }

            string windowsId;
            if (TZConvert.TryIanaToWindows(ianaOrWindowsId.Trim(), out windowsId) && Exists(windowsId))
            {
                return windowsId;
            }

            // 隱藏欄位可能被竄改成任意字串，存之前要確認時區真的存在
            return Exists(ianaOrWindowsId.Trim()) ? ianaOrWindowsId.Trim() : DefaultTimeZoneId;
        }

        private static bool Exists(string windowsId)
        {
            try
            {
                TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                return true;
            }
            catch (TimeZoneNotFoundException)
            {
                return false;
            }
            catch (InvalidTimeZoneException)
            {
                return false;
            }
        }
    }
}

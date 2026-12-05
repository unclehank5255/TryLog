using System;
using TimeZoneConverter;
using TryLog.Models;

namespace TryLog.Service
{
    /// <summary>
    /// 把 IANA 時區（Asia/Taipei）轉成 Windows 時區 Id，並用使用者時區算「今天」。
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

        /// <summary>使用者那邊現在的日期和時間；改時區要到生效日才換。</summary>
        public static DateTime GetLocalNow(AppUser user, DateTime utcNow)
        {
            DateTime current = Convert(utcNow, user.TimeZone);
            return IsPendingInEffect(user, current) ? Convert(utcNow, user.PendingTimeZone) : current;
        }

        /// <summary>使用者的「今天」，打卡、補記、方法狀態都用這個日期。</summary>
        public static DateTime GetToday(AppUser user, DateTime utcNow)
        {
            DateTime today = GetLocalNow(user, utcNow).Date;
            if (!IsPendingInEffect(user, Convert(utcNow, user.TimeZone)))
            {
                return today;
            }

            // 往西改時區時，新時區可能還在前一天，不擋的話「今天」會倒退
            return today < user.TimeZoneEffectiveDate.Value ? user.TimeZoneEffectiveDate.Value : today;
        }

        private static bool IsPendingInEffect(AppUser user, DateTime currentLocal)
        {
            return user.PendingTimeZone != null
                && user.TimeZoneEffectiveDate != null
                && currentLocal.Date >= user.TimeZoneEffectiveDate.Value;
        }

        private static DateTime Convert(DateTime utcNow, string windowsId)
        {
            return TimeZoneInfo.ConvertTimeFromUtc(utcNow, TimeZoneInfo.FindSystemTimeZoneById(windowsId));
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

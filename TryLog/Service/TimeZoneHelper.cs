using System;
using System.Collections.Generic;
using System.Linq;
using TimeZoneConverter;
using TryLog.Models;
using TryLog.ViewModels.Settings;

namespace TryLog.Service
{
    /// <summary>
    /// 把 IANA 時區（Asia/Taipei）轉成 Windows 時區 Id，並用使用者時區算「今天」。
    /// .NET Framework 的 TimeZoneInfo 只認 Windows 格式，收到 IANA 名稱會丟例外。
    /// </summary>
    public static class TimeZoneHelper
    {
        public const string DefaultTimeZoneId = "Taipei Standard Time";

        // 設定選單固定列出的時區；只存名字，時差要用當天的日期算
        private static readonly string[][] MenuZones =
        {
            new[] { DefaultTimeZoneId, "台北" },
            new[] { "Tokyo Standard Time", "東京" },
            new[] { "China Standard Time", "香港" },
            new[] { "Singapore Standard Time", "新加坡" },
            new[] { "GMT Standard Time", "倫敦" },
            new[] { "Eastern Standard Time", "紐約" },
            new[] { "Pacific Standard Time", "洛杉磯" }
        };

        private static readonly ILookup<string, string> IanaNamesByWindowsId = BuildIanaLookup();

        /// <summary>回傳可以存進 User.TimeZone 的 Windows 時區 Id；認不得就回傳台北時間。</summary>
        public static string ToWindowsId(string ianaOrWindowsId)
        {
            return FindWindowsId(ianaOrWindowsId) ?? DefaultTimeZoneId;
        }

        /// <summary>找出對應的 Windows 時區 Id；認不得就回傳 null，讓呼叫的人自己決定怎麼辦。</summary>
        public static string FindWindowsId(string ianaOrWindowsId)
        {
            if (string.IsNullOrWhiteSpace(ianaOrWindowsId))
            {
                return null;
            }

            string windowsId;
            if (TZConvert.TryIanaToWindows(ianaOrWindowsId.Trim(), out windowsId) && Exists(windowsId))
            {
                return windowsId;
            }

            // 前端送來的值可能被竄改成任意字串，存之前要確認時區真的存在
            return Exists(ianaOrWindowsId.Trim()) ? ianaOrWindowsId.Trim() : null;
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

        /// <summary>改時區，明天才生效；選回目前的時區就是取消還沒生效的更改。</summary>
        public static void ChangeTimeZone(AppUser user, string windowsId, DateTime utcNow)
        {
            DateTime today = GetToday(user, utcNow);
            bool isPendingInEffect = IsPendingInEffect(user, Convert(utcNow, user.TimeZone));

            if (isPendingInEffect && windowsId == user.PendingTimeZone)
            {
                return;
            }

            // 往西改、新時區還沒追上生效日時不能搬，搬了「今天」會倒退一天
            if (isPendingInEffect && Convert(utcNow, user.PendingTimeZone).Date >= user.TimeZoneEffectiveDate.Value)
            {
                user.TimeZone = user.PendingTimeZone;
            }

            bool isUnchanged = windowsId == user.TimeZone;
            user.PendingTimeZone = isUnchanged ? null : windowsId;
            user.TimeZoneEffectiveDate = isUnchanged ? (DateTime?)null : today.AddDays(1);
        }

        /// <summary>設定視窗時區那一列要的資料；時差用現在的日期算。</summary>
        public static TimeZoneSettingViewModel BuildSetting(AppUser user, DateTime utcNow)
        {
            bool hasPending = user.PendingTimeZone != null && user.TimeZoneEffectiveDate != null;
            bool isPendingInEffect = IsPendingInEffect(user, Convert(utcNow, user.TimeZone));
            string selectedId = hasPending ? user.PendingTimeZone : user.TimeZone;

            // 目前的和剛選的都要在選單裡，不然選單會顯示成別的時區，也改不回去
            IEnumerable<string> ids = MenuZones.Select(z => z[0]);
            ids = ids.Concat(isPendingInEffect ? new[] { selectedId } : new[] { user.TimeZone, selectedId }).Distinct();

            return new TimeZoneSettingViewModel
            {
                Options = ids.Select(id => new TimeZoneOptionViewModel { Id = id, Name = DisplayName(id, utcNow) }).ToList(),
                SelectedId = selectedId,
                PendingEffectiveDate = hasPending && !isPendingInEffect ? user.TimeZoneEffectiveDate : null
            };
        }

        /// <summary>這個 Windows 時區對應的所有 IANA 名稱，前端用來判斷瀏覽器的時區在不在選單裡。</summary>
        public static IEnumerable<string> IanaNames(string windowsId)
        {
            return IanaNamesByWindowsId[windowsId];
        }

        private static string DisplayName(string windowsId, DateTime utcNow)
        {
            string[] menuZone = MenuZones.FirstOrDefault(z => z[0] == windowsId);
            string ianaName;
            string name = menuZone != null ? menuZone[1]
                : TZConvert.TryWindowsToIana(windowsId, out ianaName) ? ianaName : windowsId;

            TimeSpan offset = TimeZoneInfo.FindSystemTimeZoneById(windowsId).GetUtcOffset(utcNow);
            string minutes = offset.Minutes == 0 ? "" : ":" + Math.Abs(offset.Minutes).ToString("00");
            return name + "（GMT" + (offset < TimeSpan.Zero ? "-" : "+") + Math.Abs(offset.Hours) + minutes + "）";
        }

        private static ILookup<string, string> BuildIanaLookup()
        {
            return TZConvert.KnownIanaTimeZoneNames
                .Select(name =>
                {
                    string windowsId;
                    return new { Name = name, WindowsId = TZConvert.TryIanaToWindows(name, out windowsId) ? windowsId : null };
                })
                .Where(z => z.WindowsId != null)
                .ToLookup(z => z.WindowsId, z => z.Name);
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

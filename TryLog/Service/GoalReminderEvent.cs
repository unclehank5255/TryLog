using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web;
using TryLog.Models;

namespace TryLog.Service
{
    /// <summary>
    /// 把目標的提醒時間變成行事曆的重複事件：Google 日曆連結和 .ics 檔。
    /// 線上關掉了自動提醒，使用者靠自己的行事曆收提醒。
    /// </summary>
    public class GoalReminderEvent
    {
        private const int DurationMinutes = 15;
        private const int MaxLineBytes = 75;
        private static readonly string[] DayCodes = { "MO", "TU", "WE", "TH", "FR", "SA", "SU" };

        private readonly string name;
        private readonly DateTime start;
        private readonly DateTime today;
        private readonly string frequencyText;
        private readonly string rule;

        private GoalReminderEvent(Goal goal, DateTime today)
        {
            // 改了頻率、下週一才生效時用新的；行事曆只能放一種重複方式
            GoalSchedule schedule = GoalPageService.LatestSchedule(goal);
            DateTime first = new[] { today, goal.StartDate, schedule.EffectiveDate }.Max();
            // 第一天要是有排的日子，不然行事曆會多出一筆沒排的
            first = Enumerable.Range(0, GoalCalendar.DaysInWeek)
                .Select(i => first.AddDays(i))
                .First(d => GoalCalendar.IsScheduled(schedule, d));

            List<string> days = Enumerable.Range(0, GoalCalendar.DaysInWeek)
                .Where(i => GoalCalendar.IsScheduled(schedule, GoalCalendar.WeekStart(first).AddDays(i)))
                .Select(i => DayCodes[i])
                .ToList();
            bool isDaily = days.Count == GoalCalendar.DaysInWeek;

            name = goal.Name;
            this.today = today;
            start = first + goal.ReminderTime.Value;
            // 「一週 N 天」哪天做都可以，所以每天提醒
            frequencyText = isDaily ? "每天" : GoalCalendar.FrequencyText(schedule);
            rule = isDaily ? "FREQ=DAILY" : "FREQ=WEEKLY;BYDAY=" + string.Join(",", days);
        }

        /// <summary>組出目標的提醒事件；沒設提醒時間就回傳 null。</summary>
        public static GoalReminderEvent For(Goal goal, DateTime today)
        {
            return goal.ReminderTime == null ? null : new GoalReminderEvent(goal, today);
        }

        /// <summary>給使用者看的一句話，例如「從今天起，每天 22:30」。</summary>
        public string Text
        {
            get
            {
                string from = start.Date == today ? "從今天起" : "從 " + start.Month + "/" + start.Day + " 起";
                return from + "，" + frequencyText + " " + start.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>打開 Google 日曆、內容先填好的連結。</summary>
        public string GoogleUrl
        {
            get
            {
                return "https://calendar.google.com/calendar/render?action=TEMPLATE"
                    + "&text=" + HttpUtility.UrlEncode(name)
                    + "&dates=" + LocalTime(start) + "/" + LocalTime(start.AddMinutes(DurationMinutes))
                    + "&recur=" + HttpUtility.UrlEncode("RRULE:" + rule);
            }
        }

        /// <summary>產生 .ics 檔的內容（格式照 RFC 5545）。</summary>
        public string ToIcs(DateTime utcNow)
        {
            string title = Escape(name);
            string[] lines =
            {
                "BEGIN:VCALENDAR",
                "VERSION:2.0",
                "PRODID:-//TryLog//Goal Reminder//ZH",
                "BEGIN:VEVENT",
                // 每次都給新的：畫面請使用者刪掉舊的再加，用同一個 UID 有些行事曆會當成已經刪掉的那筆
                "UID:" + Guid.NewGuid().ToString("D"),
                "DTSTAMP:" + LocalTime(utcNow) + "Z",
                // 時間後面不寫時區，行事曆就照手機當地時間提醒
                "DTSTART:" + LocalTime(start),
                "DTEND:" + LocalTime(start.AddMinutes(DurationMinutes)),
                "RRULE:" + rule,
                "SUMMARY:" + title,
                "BEGIN:VALARM",
                "ACTION:DISPLAY",
                "DESCRIPTION:" + title,
                "TRIGGER:PT0S",
                "END:VALARM",
                "END:VEVENT",
                "END:VCALENDAR"
            };
            return string.Concat(lines.Select(line => Fold(line) + "\r\n"));
        }

        private static string LocalTime(DateTime time)
        {
            return time.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);
        }

        private static string Escape(string text)
        {
            // 反斜線要最先換，不然會把後面加上去的反斜線再換一次
            string escaped = text.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
                .Replace("\r\n", "\\n").Replace("\r", "\\n").Replace("\n", "\\n");
            return new string(escaped.Where(c => !char.IsControl(c)).ToArray());
        }

        // 一行最多 75 bytes，超過要換行再空一格；用整個字切，中文和 emoji 才不會被切成兩半
        private static string Fold(string line)
        {
            var folded = new StringBuilder();
            int bytes = 0;
            TextElementEnumerator characters = StringInfo.GetTextElementEnumerator(line);
            while (characters.MoveNext())
            {
                string character = characters.GetTextElement();
                int size = Encoding.UTF8.GetByteCount(character);
                if (bytes + size > MaxLineBytes)
                {
                    folded.Append("\r\n ");
                    bytes = 1;
                }
                folded.Append(character);
                bytes += size;
            }
            return folded.ToString();
        }
    }
}

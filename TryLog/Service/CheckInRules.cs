using System;
using System.Collections.Generic;
using System.Linq;
using TryLog.Models;

namespace TryLog.Service
{
    /// <summary>
    /// 打卡的規則：哪一天還能記、為什麼鎖住、沒排的日子能記什麼。
    /// 前端只是照著顯示，真正擋下來的是後端，所以規則集中在這裡，頁面和存檔用同一套。
    /// </summary>
    public static class CheckInRules
    {
        /// <summary>今天往前幾天還能補記（2 = 到前天）。</summary>
        public const int BackfillDays = 2;

        /// <summary>還能補記的最早一天。</summary>
        public static DateTime EarliestEditable(DateTime today)
        {
            return today.AddDays(-BackfillDays);
        }

        /// <summary>這一天不能記的原因；可以記就回傳 null。</summary>
        public static string LockReason(Goal goal, DateTime date, DateTime today)
        {
            if (date > today)
            {
                return "還沒到這一天，不能打卡";
            }
            if (date < goal.StartDate)
            {
                return "目標還沒開始，不能打卡";
            }
            if (date < EarliestEditable(today))
            {
                return "只能補記前天以內的日子";
            }

            // 評估過的方法，數字已經定了，事後補記會讓評估結果對不上
            Attempt attempt = AttemptOn(goal.Attempts, date);
            if (attempt != null && attempt.Result != null)
            {
                return "這天屬於「" + attempt.Content + "」，已經評估完了，不能再改";
            }
            return null;
        }

        /// <summary>這一天屬於哪個方法；不在任何方法期間就回傳 null。</summary>
        public static Attempt AttemptOn(IEnumerable<Attempt> attempts, DateTime date)
        {
            return attempts.FirstOrDefault(a => a.StartDate <= date && date <= a.EndDate);
        }

        /// <summary>這一天屬於「試完了還沒評估」的方法時，回傳方法名稱。</summary>
        public static string PendingAttemptOn(IEnumerable<Attempt> attempts, DateTime date, DateTime today)
        {
            Attempt attempt = AttemptOn(attempts, date);
            return attempt != null && attempt.Result == null && attempt.EndDate < today ? attempt.Content : null;
        }

        /// <summary>這個結果能不能記在這一天：沒排的日子只能記做到。</summary>
        public static bool AllowsStatus(bool isScheduled, CheckInStatus? status)
        {
            return isScheduled || status == null || status == CheckInStatus.Done;
        }
    }
}

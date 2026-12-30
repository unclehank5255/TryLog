using System;
using System.Collections.Generic;

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// Goal 頁最上面的橫幅：引導到第幾步，或每天還有幾個沒記。
    /// 永遠是今天的，打卡後整塊由後端重算再換掉，表情和數字才會一起變。
    /// </summary>
    public class GoalHeroViewModel
    {
        public GoalHeroStage Stage { get; set; }
        public DateTime Today { get; set; }
        public string Greeting { get; set; }
        public string UserName { get; set; }
        public int ArchivedCount { get; set; }

        /// <summary>橫幅在講的那個目標：第 2 步要加方法的、第 3 步在試的、等評估的。</summary>
        public int? GoalId { get; set; }
        public string GoalName { get; set; }

        /// <summary>等評估的方法和它試了幾天；沒有等評估的是 null。每天的橫幅都記完時也會用到。</summary>
        public string PendingAttemptContent { get; set; }
        public int PendingAttemptDays { get; set; }

        /// <summary>今天有排的目標裡，各種結果幾個。</summary>
        public int TodayDone { get; set; }
        public int TodayMissed { get; set; }
        public int TodaySkipped { get; set; }
        public int TodayLeft { get; set; }

        /// <summary>還沒記的目標裡，下一個要提醒的時間；都過了或沒設是 null。</summary>
        public TimeSpan? NextReminder { get; set; }

        /// <summary>離下一個提醒不到一小時，擺爛獸會開始緊張。</summary>
        public bool IsReminderSoon { get; set; }

        /// <summary>右邊那幾列，最多 3 個。</summary>
        public List<GoalHeroRowViewModel> Rows { get; set; }

        /// <summary>產生畫面時是當天第幾分鐘（使用者時區），前端用來接著算時間。</summary>
        public int NowMinutes { get; set; }

        /// <summary>到第幾分鐘橫幅會變樣子（開始緊張、提醒時間過了），前端到時候重抓；不會變是 null。</summary>
        public int? RefreshAtMinutes { get; set; }
    }
}

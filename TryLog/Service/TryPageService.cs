using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using TryLog.Models;
using TryLog.ViewModels;
using TryLog.ViewModels.Trys;

namespace TryLog.Service
{
    /// <summary>
    /// 查 Try 頁要的資料並算好每一列的期間、點點和做到天數。
    /// 方法狀態不存，每次用日期和評估結果算，所以計算集中在這裡。
    /// </summary>
    public class TryPageService
    {
        /// <summary>沿用中的方法只看最近幾天（design.md 11/19）。</summary>
        public const int AdoptedWindowDays = 21;

        private readonly TryLogContext db;

        public TryPageService(TryLogContext db)
        {
            this.db = db;
        }

        /// <summary>組出 Try 頁的全部資料。</summary>
        public async Task<TryIndexViewModel> BuildIndexAsync(AppUser user, DateTime utcNow)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);

            List<Goal> goals = await LoadGoalsAsync(user.Id);
            ILookup<int, DayRecord> records = await LoadRecordsAsync(user.Id);

            List<NoAttemptGoalViewModel> noAttemptGoals = goals
                .Where(g => HasNoAttempt(g, today))
                .Select(g => new NoAttemptGoalViewModel
                {
                    Id = g.Id,
                    Name = g.Name,
                    TriedCount = g.Attempts.Count(a => a.StartDate <= today),
                    HasStarted = g.StartDate <= today,
                    StartDate = g.StartDate,
                    DayNumber = (today - g.StartDate).Days + 1
                })
                .ToList();

            List<AttemptRowViewModel> attemptRows = goals
                .Where(g => !HasNoAttempt(g, today))
                .Select(g => BuildAttemptRow(g, records[g.Id], today))
                .OrderBy(t => t.Status)
                .ThenBy(t => t.Status == StatusEnum.StillInUse ? 0 : t.EndDate.Ticks)
                .ToList();

            List<AttemptRowViewModel> running = attemptRows.Where(t => t.Status == StatusEnum.InProgress).ToList();
            return new TryIndexViewModel
            {
                PendingCount = attemptRows.Count(t => t.Status == StatusEnum.PendingEvaluation),
                InProgressCount = attemptRows.Count(t => t.Status != StatusEnum.PendingEvaluation),
                NoAttemptGoalCount = noAttemptGoals.Count,
                SoonestDaysLeft = running.Count == 0 ? (int?)null : running.Min(t => t.DayCount),
                HasGoals = goals.Count > 0,
                Attempts = attemptRows,
                NoAttemptGoals = noAttemptGoals,
                Today = today,
                Choices = goals.Select(g => BuildChoice(g, today)).ToList()
            };
        }

        /// <summary>這個目標現在不能開新方法的原因；可以開就回傳 null。</summary>
        public static string BlockedReason(Goal goal, DateTime today)
        {
            if (goal.StartDate > today)
            {
                return goal.StartDate.Month + "/" + goal.StartDate.Day + " 才開始";
            }

            Attempt current = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            switch (GoalCalendar.StatusOf(current, today))
            {
                case AttemptStatus.InProgress:
                    return "正在試：" + current.Content;
                case AttemptStatus.Pending:
                    return "待評估：" + current.Content;
                default:
                    return null;
            }
        }

        private static NewAttemptChoiceViewModel BuildChoice(Goal goal, DateTime today)
        {
            Attempt last = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            DateTime scheduleDate = goal.StartDate > today ? goal.StartDate : today;
            return new NewAttemptChoiceViewModel
            {
                GoalId = goal.Id,
                Name = goal.Name,
                BlockedReason = BlockedReason(goal, today),
                IsAdopted = GoalCalendar.StatusOf(last, today) == AttemptStatus.Adopted,
                NextAttemptNo = NextAttemptNo(goal),
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(goal.Schedules, scheduleDate)),
                LastAttemptContent = last?.Content,
                LastMinus = last?.Minus
            };
        }

        /// <summary>下一個方法的編號；今天取消的方法已經刪掉，不會佔號碼。</summary>
        public static int NextAttemptNo(Goal goal)
        {
            return goal.Attempts.Count == 0 ? 1 : goal.Attempts.Max(a => a.AttemptNo) + 1;
        }

        private Task<List<Goal>> LoadGoalsAsync(int userId)
        {
            // 名字交給資料庫排，才會照定序（筆畫）；C# 排出來的順序不一樣
            return db.Goals
                .AsNoTracking()
                .Include(g => g.Schedules)
                .Include(g => g.Attempts)
                .Where(g => g.UserId == userId && g.ArchivedAt == null)
                .OrderBy(g => g.Name)
                .ThenBy(g => g.Id)
                .ToListAsync();
        }

        private async Task<ILookup<int, DayRecord>> LoadRecordsAsync(int userId)
        {
            return (await db.CheckIns
                .Where(c => c.Goal.UserId == userId && c.Goal.ArchivedAt == null && c.Status != null)
                .Select(c => new DayRecord { GoalId = c.GoalId, Date = c.Date, Status = c.Status.Value })
                .ToListAsync())
                .ToLookup(c => c.GoalId);
        }

        private static AttemptRowViewModel BuildAttemptRow(Goal goal, IEnumerable<DayRecord> records, DateTime today)
        {
            Attempt attempt = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            StatusEnum status = MapStatus(GoalCalendar.StatusOf(attempt, today));
            Dictionary<DateTime, CheckInStatus> byDate = records.ToDictionary(r => r.Date, r => r.Status);

            var row = new AttemptRowViewModel
            {
                GoalId = goal.Id,
                GoalName = goal.Name,
                AttemptContent = attempt.Content,
                AttemptNo = attempt.AttemptNo,
                Status = status,
                StartDate = attempt.StartDate,
                EndDate = attempt.EndDate
            };

            DateTime from = attempt.StartDate;
            DateTime to = attempt.EndDate;
            switch (status)
            {
                case StatusEnum.InProgress:
                    row.DayCount = (attempt.EndDate - today).Days;
                    break;
                case StatusEnum.PendingEvaluation:
                    row.DayCount = (today - attempt.EndDate).Days;
                    break;
                default:
                    // 範圍跟這輪紀錄視窗（BuildRecordAsync）共用同一套算法
                    row.AdoptedFrom = AdoptedFrom(attempt, today);
                    row.DayCount = (today - row.AdoptedFrom).Days + 1;
                    from = AdoptedWindowStart(row.AdoptedFrom, today);
                    to = today;
                    break;
            }

            row.Dots = Enumerable.Range(0, (to - from).Days + 1)
                .Select(i => DotStatusOf(byDate, from.AddDays(i), today))
                .ToList();
            CountDone(goal, byDate, from, to, today, row);
            return row;
        }

        /// <summary>
        /// 從 from 開始每 7 天一段，分別算應該做幾天、做到幾天，再加總。
        /// 一段的算法跟 GoalCalendar.WeekTarget 一樣，只是從方法開始日起算，不是週一。
        /// </summary>
        private static void CountDone(Goal goal, Dictionary<DateTime, CheckInStatus> byDate, DateTime from, DateTime to, DateTime today, AttemptRowViewModel row)
        {
            for (DateTime chunk = from; chunk <= to; chunk = chunk.AddDays(GoalCalendar.DaysInWeek))
            {
                DateTime chunkEnd = chunk.AddDays(GoalCalendar.DaysInWeek - 1) < to ? chunk.AddDays(GoalCalendar.DaysInWeek - 1) : to;
                GoalSchedule schedule = GoalCalendar.ScheduleOn(goal.Schedules, chunkEnd);
                if (schedule == null)
                {
                    continue;
                }

                List<DateTime> days = Enumerable.Range(0, (chunkEnd - chunk).Days + 1)
                    .Select(i => chunk.AddDays(i))
                    .Where(d => d >= goal.StartDate && GoalCalendar.IsScheduled(schedule, d))
                    .ToList();

                int daysPerWeek = schedule.DaysPerWeek ?? GoalCalendar.DaysInWeek;
                // 一週幾天的目標不足 7 天的段也照設定天數，不打折（跟 WeekTarget 一樣）
                int target = schedule.FrequencyType == FrequencyType.DaysPerWeek && daysPerWeek < GoalCalendar.DaysInWeek
                    ? daysPerWeek
                    : days.Count;
                int done = days.Count(d => d <= today && byDate.TryGetValue(d, out CheckInStatus s) && s == CheckInStatus.Done);

                row.TargetCount += target;
                row.DoneCount += Math.Min(done, target);
            }
        }
        /// <summary>評估視窗的顯示資料；找不到或不是本人的就回傳 null。</summary>
        public async Task<TryEvaluateViewModel> BuildEvaluateAsync(AppUser user, int goalId, int attemptNo, DateTime utcNow)
        {
            // 1. 算出使用者的今天
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            // 2. 撈出 Attempt（要 Include Goal 和 Goal.Schedules，等一下算頻率和完成率要用）
            //    條件跟 Evaluate 第 107 行一樣：GoalId、AttemptNo、本人、沒封存
            Attempt attempt = await db.Attempts
            .AsNoTracking()
            .Include(a => a.Goal)
            .Include(a => a.Goal.Schedules)
            .SingleOrDefaultAsync(a => a.GoalId == goalId && a.AttemptNo == attemptNo && a.Goal.UserId == user.Id && a.Goal.ArchivedAt == null);

            // 3. 找不到 → 回傳 null
            if (attempt == null)
            {
                return null;
            }
            // 4. 填欄位
            // 4-1. 這個目標的打卡紀錄，整理成「日期 → 狀態」（跟 LoadRecordsAsync 一樣的格式，CountDone 要用）
            Dictionary<DateTime, CheckInStatus> byDate = await db.CheckIns
                .Where(c => c.GoalId == goalId && c.Status != null)
                .ToDictionaryAsync(c => c.Date, c => c.Status.Value);

            // 4-2. 算到哪一天：已經結束（待評估）算到 EndDate；還在進行（提前評估）只算到昨天
            DateTime to = attempt.EndDate < today ? attempt.EndDate : today.AddDays(-1);

            // 每日紀錄跟「這輪紀錄」視窗共用同一個方法，範圍是 StartDate～to
            List<RecordDayViewModel> days = await BuildRecordDaysAsync(user, goalId, attempt.StartDate, to);

            // 4-3. 借 CountDone 來算，跟列表用同一套規則，數字才會一致
            //      CountDone 會把結果寫進 row 的 TargetCount、DoneCount
            var counts = new AttemptRowViewModel();
            CountDone(attempt.Goal, byDate, attempt.StartDate, to, today, counts);

            // 4-4. 組出評估視窗要的資料（new 是立刻完成的，不用 await）
            return new TryEvaluateViewModel
            {
                GoalId = attempt.GoalId,
                AttemptNo = attempt.AttemptNo,
                GoalName = attempt.Goal.Name,
                AttemptContent = attempt.Content,
                StartDate = attempt.StartDate,
                EndDate = attempt.EndDate,
                FrequencyText = GoalCalendar.FrequencyText(GoalCalendar.ScheduleOn(attempt.Goal.Schedules, today)),   // today，不是 utcNow
                DoneCount = counts.DoneCount,
                TargetCount = counts.TargetCount,
                // 事實列跟清單同一段：StartDate～to（只到昨天或 EndDate）
                Facts = BuildFacts(days, attempt.StartDate, to, true),
                RecordDays = days,
                Plus = attempt.Plus,      // 把上次存的 Plus 放進評估視窗
                Minus = attempt.Minus     // 把上次存的 Minus 放進評估視窗
            };
        }
        /// <summary>「這輪紀錄」視窗的圓環和每日紀錄；找不到、不是本人、不是目標目前的方法就回傳 null。</summary>
        public async Task<TryRecordViewModel> BuildRecordAsync(AppUser user, int goalId, int attemptNo, DateTime utcNow)
        {
            // 1. 算出使用者的今天
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);

            // 2. 撈出 Attempt，條件跟 BuildEvaluateAsync 一樣：GoalId、AttemptNo、本人、沒封存
            Attempt attempt = await db.Attempts
                .AsNoTracking()
                .Include(a => a.Goal)
                .Include(a => a.Goal.Schedules)
                .SingleOrDefaultAsync(a => a.GoalId == goalId && a.AttemptNo == attemptNo && a.Goal.UserId == user.Id && a.Goal.ArchivedAt == null);
            if (attempt == null)
            {
                return null;
            }

            // 3. 只有列表上那一列（目標目前的方法）有紀錄視窗；舊的方法算「最近 21 天」沒有意義
            //    目標的全部方法另外撈：AsNoTracking 下從 Attempt 再 Include 回 Goal.Attempts，EF6 會丟例外
            List<Attempt> goalAttempts = await db.Attempts
                .AsNoTracking()
                .Where(a => a.GoalId == goalId)
                .ToListAsync();
            Attempt current = GoalCalendar.CurrentAttempt(goalAttempts, today);
            AttemptStatus attemptStatus = GoalCalendar.StatusOf(attempt, today);
            if (current == null || current.Id != attempt.Id
                || attemptStatus == AttemptStatus.NotStarted || attemptStatus == AttemptStatus.Paused)
            {
                return null;
            }

            // 4. 範圍跟列表那一列一樣：進行中 StartDate～今天、待評估 StartDate～EndDate、沿用中最近 21 天
            StatusEnum status = MapStatus(attemptStatus);
            DateTime from = attempt.StartDate;
            DateTime to = attempt.EndDate;
            DateTime adoptedFrom = AdoptedFrom(attempt, today);
            switch (status)
            {
                case StatusEnum.InProgress:
                    to = today;
                    break;
                case StatusEnum.StillInUse:
                    from = AdoptedWindowStart(adoptedFrom, today);
                    to = today;
                    break;
            }

            // 5. 圓環跟列表那一列一樣：進行中用整輪（StartDate～EndDate）當分母，不是只到今天
            //    待評估、沿用中的範圍本來就跟清單一樣
            DateTime countTo = status == StatusEnum.InProgress ? attempt.EndDate : to;
            Dictionary<DateTime, CheckInStatus> byDate = await db.CheckIns
                .Where(c => c.GoalId == goalId && c.Status != null)
                .ToDictionaryAsync(c => c.Date, c => c.Status.Value);
            var counts = new AttemptRowViewModel();
            CountDone(attempt.Goal, byDate, from, countTo, today, counts);

            // 6. 事實列：進行中只算到昨天（今天還沒過完）；待評估到 EndDate；沿用中是最近 21 天，不顯示「試了幾天」
            List<RecordDayViewModel> days = await BuildRecordDaysAsync(user, goalId, from, to);
            DateTime factsTo = status == StatusEnum.InProgress ? today.AddDays(-1) : to;
            AttemptFactsViewModel facts = BuildFacts(days, from, factsTo, status != StatusEnum.StillInUse);

            return new TryRecordViewModel
            {
                GoalId = attempt.GoalId,
                AttemptNo = attempt.AttemptNo,
                Status = status,
                StartDate = attempt.StartDate,
                EndDate = attempt.EndDate,
                AdoptedFrom = adoptedFrom,
                Today = today,
                From = from,
                To = to,
                DoneCount = counts.DoneCount,
                TargetCount = counts.TargetCount,
                Facts = facts,
                RecordDays = days
            };
        }

        /// <summary>
        /// 圓環下面的事實列：試了幾天、成功／沒做到／跳過幾次、平均心情。
        /// 從已經撈好的每日紀錄裡數 from～to 這段，不另外查資料庫。
        /// </summary>
        private static AttemptFactsViewModel BuildFacts(List<RecordDayViewModel> days, DateTime from, DateTime to, bool showTriedDays)
        {
            // to 比 from 早（今天才開始、只算到昨天）就是 0 天，下面也數不到任何一天
            List<RecordDayViewModel> range = days.Where(d => d.Date >= from && d.Date <= to).ToList();
            List<byte> moods = range.Where(d => d.Mood != null).Select(d => d.Mood.Value).ToList();
            return new AttemptFactsViewModel
            {
                TriedDayCount = showTriedDays ? Math.Max(0, (to - from).Days + 1) : (int?)null,
                ActualDoneCount = range.Count(d => d.Status == CheckInStatus.Done),
                MissedCount = range.Count(d => d.Status == CheckInStatus.Missed),
                SkippedCount = range.Count(d => d.Status == CheckInStatus.Skipped),
                // 有記心情的日子取平均，四捨五入成 1～5 才能對到表情；都沒記就是 null
                AverageMood = moods.Count == 0 ? (byte?)null : (byte)Math.Round(moods.Average(m => m), MidpointRounding.AwayFromZero)
            };
        }

        /// <summary>
        /// from～to 每天一筆的紀錄（新的在前），合併打卡和心情。
        /// 評估視窗和這輪紀錄視窗共用，範圍由呼叫的人決定。
        /// </summary>
        private async Task<List<RecordDayViewModel>> BuildRecordDaysAsync(AppUser user, int goalId, DateTime from, DateTime to)
        {
            // 1. 這段期間的心情，整理成「日期 → 心情」
            //     心情屬於人（UserId），不屬於目標，所以用 user.Id 篩
            //     同一人同一天只有一筆（IX_User_Date），日期當鑰匙不會重複
            Dictionary<DateTime, byte> moodByDate = await db.DailyMoods
                .Where(m => m.UserId == user.Id && m.Date >= from && m.Date <= to)
                .ToDictionaryAsync(m => m.Date, m => m.Mood);

            // 2. 這段期間的打卡（整筆），整理成「日期 → 那天的打卡」
            //     打卡屬於目標（GoalId），所以用 goalId 篩
            //     不篩 Status != null：取消結果但留著心得的那天也要顯示
            //     同一目標同一天只有一筆（IX_Goal_Date），日期當鑰匙不會重複
            Dictionary<DateTime, CheckIn> checkInByDate = await db.CheckIns
                .Where(c => c.GoalId == goalId && c.Date >= from && c.Date <= to)
                .ToDictionaryAsync(c => c.Date, c => c);

            // 3. 從 to 往回走到 from，每天做一個便當盒（新的在上面）
            var days = new List<RecordDayViewModel>();
            for (DateTime d = to; d >= from; d = d.AddDays(-1))
            {
                bool hasCheckIn = checkInByDate.TryGetValue(d, out CheckIn checkIn);
                bool hasMood = moodByDate.TryGetValue(d, out byte mood);
                days.Add(new RecordDayViewModel
                {
                    Date = d,
                    Status = hasCheckIn ? checkIn.Status : null,
                    Mood = hasMood ? (byte?)mood : null,
                    Note = hasCheckIn ? checkIn.Note : null,
                    PhotoPath = hasCheckIn ? checkIn.PhotoPath : null
                });
            }
            return days;
        }

        // 評估當天就是 EndDate，那天還算這輪；當天就沿用的話先從今天算第 1 天
        private static DateTime AdoptedFrom(Attempt attempt, DateTime today)
        {
            return attempt.EndDate < today ? attempt.EndDate.AddDays(1) : today;
        }

        // 沿用中只看最近 21 天；沿用還不到 21 天就從開始沿用那天算
        private static DateTime AdoptedWindowStart(DateTime adoptedFrom, DateTime today)
        {
            int dayCount = (today - adoptedFrom).Days + 1;
            return today.AddDays(-Math.Min(dayCount, AdoptedWindowDays) + 1);
        }

        private static StatusEnum MapStatus(AttemptStatus status)
        {
            switch (status)
            {
                case AttemptStatus.Pending:
                    return StatusEnum.PendingEvaluation;
                case AttemptStatus.Adopted:
                    return StatusEnum.StillInUse;
                default:
                    return StatusEnum.InProgress;
            }
        }

        private static DayDotsStatus DotStatusOf(Dictionary<DateTime, CheckInStatus> byDate, DateTime date, DateTime today)
        {
            if (date > today)
            {
                return DayDotsStatus.Future;
            }

            if (byDate.TryGetValue(date, out CheckInStatus status))
            {
                switch (status)
                {
                    case CheckInStatus.Done: return DayDotsStatus.Done;
                    case CheckInStatus.Missed: return DayDotsStatus.Missed;
                    default: return DayDotsStatus.Skipped;
                }
            }
            return date == today ? DayDotsStatus.IsToday : DayDotsStatus.Empty;
        }

        private static bool HasNoAttempt(Goal goal, DateTime today)
        {
            AttemptStatus status = GoalCalendar.StatusOf(GoalCalendar.CurrentAttempt(goal.Attempts, today), today);
            return status == AttemptStatus.NotStarted || status == AttemptStatus.Paused;
        }

        private class DayRecord
        {
            public int GoalId { get; set; }
            public DateTime Date { get; set; }
            public CheckInStatus Status { get; set; }
        }
    }
}

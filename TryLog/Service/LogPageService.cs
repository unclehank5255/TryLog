using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Runtime.Remoting.Metadata.W3cXsd2001;
using System.Threading.Tasks;
using System.Web;
using TryLog.Models;
using TryLog.ViewModels;
using TryLog.ViewModels.Logs;
using TryLog.ViewModels.Trys;

namespace TryLog.Service
{
    public class LogPageService
    {
        private readonly TryLogContext db;
        public LogPageService(TryLogContext db)
        {
            this.db = db;
        }
        public async Task<LogIndexViewModel> BuildIndexAsync(AppUser user, DateTime utcNow, LogFilter filter)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);
            // 1. 撈：這個人的全部目標（含已封存），連同每個目標的方法
            List<Goal> goals = await db.Goals.AsNoTracking()
                .Include(g => g.Attempts)
                .Where(g => g.UserId == user.Id)
                .OrderByDescending(g => g.CreatedAt)
                .ToListAsync();

            // 2. 留：把方法倒成一條清單，只留評估過的
            List<Attempt> evaluated = goals.SelectMany(g => g.Attempts).Where(a => a.Result != null).ToList();

            // 3. 算，然後裝進 ViewModel
            var model = new LogIndexViewModel();
            model.Filter = filter;

            // 數方法
            model.EvaluatedCount = evaluated.Count;
            model.UsefulCount = evaluated.Count(a => a.Result == AttemptResult.Useful);
            model.NotUsefulCount = evaluated.Count(a => a.Result == AttemptResult.NotUseful); model.UnevaluatedCount = goals.SelectMany(g => g.Attempts).Count(a => a.Result == null);
            model.UnevaluatedCount = goals.SelectMany(g => g.Attempts).Count(a => a.Result == null);

            // 數目標
            model.UsefulGoalCount = goals.Count(g => g.Attempts.Any(a => a.Result == AttemptResult.Useful));
            model.EvaluatedGoalCount = goals.Count(g => g.Attempts.Any(a => a.Result != null));

            //翻譯filter
            AttemptResult? wanted = ToWantedResult(filter);

            //裝目標清單
            model.Goals = goals.Where(g => g.Attempts.Any(a => a.Result != null))
                .Where(g => wanted == null || g.Attempts.Any(a => a.Result == wanted))
                .Select(g => new LogGoalRowViewModel
                {
                    GoalId = g.Id,
                    Name = g.Name,
                    IsArchived = g.ArchivedAt != null,
                    EvaluatedCount = g.Attempts.Count(a => a.Result != null),
                    UsefulCount = g.Attempts.Count(a => a.Result == AttemptResult.Useful),
                    NotUsefulCount = g.Attempts.Count(a => a.Result == AttemptResult.NotUseful),
                    LatestResult = g.Attempts.Where(a => a.Result != null).OrderByDescending(a => a.EvaluatedAt).First().Result.Value,
                    // 最近 3 個方法：新的排前面 → 拿 3 個 → 再排回舊到新
                    RecentAttempts = g.Attempts
                        .Where(a => wanted == null || a.Result == wanted)
                        .OrderByDescending(a => a.AttemptNo)
                        .Take(3)
                        .OrderBy(a => a.AttemptNo)
                        .Select(a => new LogRecentAttemptViewModel
                        {
                            AttemptContent = a.Content,

                            // 由上往下問：有用？沒用？還在期間內？都不是就是待評估
                            State = a.Result == AttemptResult.Useful ? LogRecentAttemptState.Useful
                                : a.Result == AttemptResult.NotUseful ? LogRecentAttemptState.NotUseful
                                : today <= a.EndDate ? LogRecentAttemptState.Current
                                : LogRecentAttemptState.Pending,

                            // 沿用中：是這個目標目前的方法（沒有被新方法換掉），而且沒有停用
                            IsAdopted = a == GoalCalendar.CurrentAttempt(g.Attempts, today)
                                && GoalCalendar.StatusOf(a, today) == AttemptStatus.Adopted
                        })
                        .ToList()
                })
                .ToList();
            return model;
        }

        public async Task<LogGoalViewModel> BuildGoalAsync(AppUser user, int goalId, DateTime utcNow, LogFilter filter)
        {
            DateTime today = TimeZoneHelper.GetToday(user, utcNow);

            // 1. 撈：只找這一個目標，連同它的方法和頻率設定
            Goal goal = await db.Goals.AsNoTracking()
                .Include(g => g.Attempts)
                .Include(g => g.ArchivePeriods)
                .Include(g => g.Schedules)
                .Where(g => g.UserId == user.Id && g.Id == goalId)
                .SingleOrDefaultAsync();

            if (goal == null)
            {
                return null;
            }

            // 2. 標題
            var model = new LogGoalViewModel();

            model.Filter = filter;
            model.GoalId = goal.Id;
            model.GoalName = goal.Name;
            model.GoalWhy = goal.Why;
            model.IsArchived = goal.ArchivedAt != null;
            model.GoalStartDate = goal.StartDate;

            // 先找出今天用的頻率，再轉成一句話
            GoalSchedule schedule = GoalCalendar.ScheduleOn(goal.Schedules, today);
            model.FrequencyText = GoalCalendar.FrequencyText(schedule);

            // 3. 統計卡 1：數這個目標的方法
            model.EvaluatedCount = goal.Attempts.Count(a => a.Result != null);
            model.UsefulCount = goal.Attempts.Count(a => a.Result == AttemptResult.Useful);
            model.NotUsefulCount = goal.Attempts.Count(a => a.Result == AttemptResult.NotUseful);


            // 4. 統計卡 2：最好的一次，不算提前評估的；沒有就是 null
            Attempt best = goal.Attempts
                .Where(a => a.Result != null) //不能null 
                .Where(a => !a.IsEarlyEvaluated) //且不能提前評估
                .Where(a => a.TargetCount > 0) // 有成績，而且應做天數不是 0
                .OrderByDescending(a => a.Percent) // 完成率高的在前
                .ThenByDescending(a => a.EvaluatedAt)  // 一樣高，比較新的在前
                .FirstOrDefault();

            if (best != null)
            {
                model.BestPercent = best.Percent;
                model.BestAttemptContent = best.Content;
            }

            //5. 統計卡 3：現在在試
            Attempt current = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            AttemptStatus status = GoalCalendar.StatusOf(current, today);

            var card3 = new LogCurrentAttemptViewModel();
            card3.State = status;

            // 這三種才有方法可以顯示；其他是「目前沒有在試的方法」，下面留空
            if (status == AttemptStatus.InProgress || status == AttemptStatus.Pending || status == AttemptStatus.Adopted)
            {
                card3.AttemptContent = current.Content;
                card3.StartDate = current.StartDate;
                card3.EndDate = current.EndDate;
                card3.AttemptNo = current.AttemptNo;
            }

            // 兩個日期相減後，用 .Days 取出天數
            if (status == AttemptStatus.InProgress)
            {
                card3.DayCount = (current.EndDate - today).Days;     // 還剩幾天
            }
            else if (status == AttemptStatus.Pending)
            {
                card3.DayCount = (today - current.EndDate).Days;     // 已結束幾天
            }
            else if (status == AttemptStatus.Adopted)
            {
                card3.DayCount = (today - GoalCalendar.AdoptedFrom(goal, current, today)).Days + 1;     // 沿用第幾天
            }

            model.Current = card3;

            // 「還在 Try」那一列：選「全部」，而且是進行中或待評估才顯示
            model.ShowTryingRow = filter == LogFilter.All && (status == AttemptStatus.InProgress || status == AttemptStatus.Pending);

            // 6. 表格：評估完的方法，每個做成一列
            AttemptResult? wanted = ToWantedResult(filter);

            model.Attempts = goal.Attempts
                .Where(a => a.Result != null)  // 評估完的
                .Where(a => wanted == null || a.Result == wanted)
                .OrderByDescending(a => a.AttemptNo)
                .Select(a => new LogAttemptRowViewModel
                {
                    AttemptNo = a.AttemptNo,
                    AttemptContent = a.Content,
                    Minus = a.Minus,
                    StartDate = a.StartDate,
                    EndDate = a.EndDate,
                    IsEarlyEvaluated = a.IsEarlyEvaluated,
                    Result = a.Result.Value,

                    // 評估時存好的成績
                    DoneCount = a.DoneCount,
                    TargetCount = a.TargetCount,
                    RecordedDayCount = a.RecordedDayCount,
                    Percent = a.Percent,

                    // 共幾天：頭尾都算，所以要 +1
                    PeriodDayCount = (a.EndDate - a.StartDate).Days + 1,

                    // 沿用中：是目標目前的方法，而且沒有停用
                    IsAdopted = a == current && status == AttemptStatus.Adopted
                })
                .ToList();
            return model;
        }

        /// <summary>「匯出這個目標」的報告；找不到目標就回傳 null。</summary>
        public async Task<LogGoalExportViewModel> BuildGoalExportAsync(AppUser user, int goalId, DateTime utcNow, LogFilter filter)
        {
            LogGoalViewModel goal = await BuildGoalAsync(user, goalId, utcNow, filter);
            if (goal == null)
            {
                return null;
            }
            var model = new LogGoalExportViewModel();
            model.Goal = goal;
            model.ExportDate = TimeZoneHelper.GetToday(user, utcNow);

            foreach (var attempt in goal.Attempts.OrderBy(a => a.AttemptNo))
            {
                LogAttemptDetailViewModel detail = await BuildLogAttemptDetailAsync(user, goalId, attempt.AttemptNo);
                if (detail != null)
                {
                    detail.RecordDays.Reverse();    // 原本新的在前，報告要舊的在前，所以反過來
                    model.Attempts.Add(detail);
                }
            }
            return model;
        }


        /// <summary>把篩選換成要找的結果，null 代表全部都要。</summary>
        private static AttemptResult? ToWantedResult(LogFilter filter)
        {
            if (filter == LogFilter.Useful)
            {
                return AttemptResult.Useful;
            }
            if (filter == LogFilter.NotUseful)
            {
                return AttemptResult.NotUseful;
            }
            return null;
        }

        /// <summary>組出 Log 詳細視窗。找不到、不是本人、還沒評估的回傳 null。</summary>
        public async Task<LogAttemptDetailViewModel> BuildLogAttemptDetailAsync(AppUser user, int goalId, int attemptNo)
        {
            // 1. 撈：這個目標的第幾次方法，連同目標和頻率
            Attempt attempt = await db.Attempts.AsNoTracking()
                .Include(a => a.Goal)
                .Include(a => a.Goal.Schedules)
                .Where(a => a.Goal.UserId == user.Id && a.GoalId == goalId && a.AttemptNo == attemptNo)
                .Where(a => a.Result != null) // 只能看評估過的
                .SingleOrDefaultAsync();

            if (attempt == null)
            {
                return null;
            }

            // 2. 每天的紀錄：用 Try 現成的，範圍是整段期間
            TryPageService tryService = new TryPageService(db);
            List<RecordDayViewModel> recordDays = await tryService.BuildRecordDaysAsync(user, attempt.GoalId, attempt.StartDate, attempt.EndDate);

            // 3. 頻率：用結束那天的，才對得上當時「應該做到幾天」
            GoalSchedule schedule = GoalCalendar.ScheduleOn(attempt.Goal.Schedules, attempt.EndDate);

            //4. 裝
            var model = new LogAttemptDetailViewModel();
            model.GoalId = attempt.GoalId;
            model.GoalName = attempt.Goal.Name;
            model.AttemptNo = attempt.AttemptNo;
            model.AttemptContent = attempt.Content;
            model.Result = attempt.Result.Value;

            model.StartDate = attempt.StartDate;
            model.EndDate = attempt.EndDate;
            model.PeriodDayCount = (attempt.EndDate - attempt.StartDate).Days + 1;
            model.FrequencyText = GoalCalendar.FrequencyText(schedule);

            model.DoneCount = attempt.DoneCount;
            model.TargetCount = attempt.TargetCount;
            model.Percent = attempt.Percent;
            model.IsEarlyEvaluated = attempt.IsEarlyEvaluated;

            model.Plus = attempt.Plus;
            model.Minus = attempt.Minus;

            model.Facts = TryPageService.BuildFacts(recordDays, attempt.StartDate, attempt.EndDate, showTriedDays: true);
            model.RecordDays = recordDays;
            return model;   
        }
    }
}

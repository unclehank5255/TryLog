using System;
using System.Collections.Generic;
using System.Linq;
using TryLog.Models;
using TryLog.ViewModels;
using TryLog.ViewModels.Trends;

namespace TryLog.Service
{
    /// <summary>
    /// 「你的規律」四張卡的算法，用全部紀錄算。
    /// 只算不查資料庫，要用的資料由 TrendsPageService 一次查好傳進來。
    /// </summary>
    public class TrendsInsights
    {
        private const int NoAttemptMaxDays = 14;
        private const int BaselineMinDays = 7;

        private readonly List<Goal> goals;
        private readonly Dictionary<int, Dictionary<DateTime, CheckInStatus>> statusByGoal;
        private readonly AppUser user;
        private readonly DateTime today;

        /// <summary>statusByGoal 是「目標 Id → 日期 → 結果」，只放有結果的打卡。</summary>
        public TrendsInsights(List<Goal> goals, Dictionary<int, Dictionary<DateTime, CheckInStatus>> statusByGoal, AppUser user, DateTime today)
        {
            this.goals = goals;
            this.statusByGoal = statusByGoal;
            this.user = user;
            this.today = today;
        }

        /// <summary>心情好、不好的日子，成功率各是多少。</summary>
        public TrendsMoodInsightViewModel BuildMood(Dictionary<DateTime, byte> moodByDate)
        {
            List<Result> results = CountedResults().Where(r => moodByDate.ContainsKey(r.Date)).ToList();
            List<Result> good = results.Where(r => moodByDate[r.Date] >= 4).ToList();
            List<Result> bad = results.Where(r => moodByDate[r.Date] <= 2).ToList();
            return new TrendsMoodInsightViewModel
            {
                MoodDayCount = DayCount(results),
                GoodDayCount = DayCount(good),
                BadDayCount = DayCount(bad),
                GoodPercent = DonePercent(good),
                BadPercent = DonePercent(bad)
            };
        }

        /// <summary>跳過的隔天，跟其他日子的成功率比。</summary>
        public TrendsRestInsightViewModel BuildRest()
        {
            // 同一個目標的前一天是跳過，今天才算「休息後的隔天」
            ILookup<bool, Result> byRest = CountedResults().ToLookup(r =>
                statusByGoal[r.GoalId].TryGetValue(r.Date.AddDays(-1), out CheckInStatus before) && before == CheckInStatus.Skipped);
            List<Result> afterRest = byRest[true].ToList();
            return new TrendsRestInsightViewModel
            {
                SkippedCount = statusByGoal.Values.Sum(days => days.Values.Count(s => s == CheckInStatus.Skipped)),
                AfterRestDayCount = DayCount(afterRest),
                AfterRestPercent = DonePercent(afterRest),
                UsualPercent = DonePercent(byRest[false].ToList())
            };
        }

        /// <summary>一到日各自的失敗率；firstDate 是開始打卡那天，沒打過卡是 null。</summary>
        public TrendsWeekdayInsightViewModel BuildWeekday(DateTime? firstDate)
        {
            var model = new TrendsWeekdayInsightViewModel();
            if (firstDate == null)
            {
                return model;
            }

            ILookup<int, Result> byWeekday = CountedResults().ToLookup(r => GoalCalendar.WeekdayIndex(r.Date));
            ILookup<int, DateTime> dates = Enumerable.Range(0, (today - firstDate.Value).Days + 1)
                .Select(i => firstDate.Value.AddDays(i))
                .ToLookup(GoalCalendar.WeekdayIndex);
            for (int i = 0; i < GoalCalendar.DaysInWeek; i++)
            {
                model.Days.Add(new TrendsWeekdayViewModel
                {
                    Name = GoalCalendar.WeekdayNames[i],
                    DayCount = dates[i].Count(),
                    MissedCount = byWeekday[i].Count(r => !r.IsDone),
                    ResultCount = byWeekday[i].Count()
                });
            }

            // 1～3 天最高才標；4 天以上同分，或有紀錄的每一天都同分，就是沒有特別容易失敗的那天
            int max = model.Days.Max(d => d.MissedPercent ?? 0);
            List<TrendsWeekdayViewModel> worst = model.Days.Where(d => max > 0 && d.MissedPercent == max).ToList();
            if (worst.Count <= 3 && worst.Count < model.Days.Count(d => d.ResultCount > 0))
            {
                worst.ForEach(d => d.IsWorst = true);
            }
            return model;
        }

        /// <summary>方法有沒有比「沒有方法時」好，和每個目標前後方法的成功率。</summary>
        public TrendsExperimentInsightViewModel BuildExperiment(List<Attempt> attempts)
        {
            var model = new TrendsExperimentInsightViewModel();
            ILookup<int, Attempt> attemptsByGoal = attempts.Where(a => a.StartDate <= today).ToLookup(a => a.GoalId);

            foreach (Goal goal in goals)
            {
                List<Attempt> tried = attemptsByGoal[goal.Id].OrderBy(a => a.StartDate).ThenBy(a => a.AttemptNo).ToList();
                if (tried.Count == 0)
                {
                    continue;
                }

                var row = new TrendsExperimentGoalViewModel
                {
                    GoalId = goal.Id,
                    GoalName = goal.Name,
                    IsArchived = goal.ArchivedAt != null
                };
                FillBaseline(row, goal, tried[0].StartDate);

                int? lastEvaluatedPercent = null;
                for (int i = 0; i < tried.Count; i++)
                {
                    Attempt attempt = tried[i];
                    TrendsExperimentAttemptViewModel item = BuildAttempt(goal, attempt);
                    if (attempt.Result != null)
                    {
                        model.EvaluatedAttemptCount++;
                        lastEvaluatedPercent = item?.Percent ?? lastEvaluatedPercent;
                    }
                    if (item != null)
                    {
                        FillStopped(item, goal, attempt, i + 1 < tried.Count ? tried[i + 1].StartDate : today);
                        row.Attempts.Add(item);
                    }
                }

                if (row.Attempts.Count > 0)
                {
                    model.Goals.Add(row);
                }
                if (lastEvaluatedPercent != null)
                {
                    Vote(model, row, lastEvaluatedPercent.Value);
                }
            }
            return model;
        }

        // 一個目標一票：最近評估完的方法，跟沒有方法時比
        private static void Vote(TrendsExperimentInsightViewModel model, TrendsExperimentGoalViewModel row, int percent)
        {
            if (row.BaselineDayCount == 0)
            {
                model.NoBaselineGoalNames.Add(row.GoalName);
            }
            else if (row.BaselineDayCount < BaselineMinDays || row.BaselinePercent == null)
            {
                model.ShortBaselineGoalNames.Add(row.GoalName);
            }
            else
            {
                model.ComparedGoalCount++;
                if (percent > row.BaselinePercent)
                {
                    model.BetterGoalCount++;
                }
            }
        }

        private void FillBaseline(TrendsExperimentGoalViewModel row, Goal goal, DateTime firstAttemptStart)
        {
            // 封存期間不用打卡，不能算成沒做到，所以跳過它繼續往前找
            var dates = new List<DateTime>();
            for (DateTime date = firstAttemptStart.AddDays(-1); date >= goal.StartDate && dates.Count < NoAttemptMaxDays; date = date.AddDays(-1))
            {
                if (!GoalCalendar.IsArchivedOn(goal, date))
                {
                    dates.Insert(0, date);
                }
            }
            if (dates.Count == 0)
            {
                return;
            }

            // 「一週幾天」不滿一週的零頭會被當成一整週，成功率偏低，所以只取靠近方法的整週
            if (IsWeeklyCount(goal, dates.Last()))
            {
                int wholeDays = dates.Count / GoalCalendar.DaysInWeek * GoalCalendar.DaysInWeek;
                if (wholeDays == 0)
                {
                    row.BaselineDayCount = dates.Count;
                    return;
                }
                dates = dates.Skip(dates.Count - wholeDays).ToList();
            }
            row.BaselineDayCount = dates.Count;
            GoalCalendar.CountDone(goal, StatusByDate(goal), dates, today, out int doneCount, out int targetCount);
            row.BaselinePercent = Percent(doneCount, targetCount);
        }

        // 停用後、還沒有下一個方法的日子；endBefore 是下一個方法開始的那天，沒有就是今天
        private void FillStopped(TrendsExperimentAttemptViewModel item, Goal goal, Attempt attempt, DateTime endBefore)
        {
            // 有用：沿用到 AdoptedUntil，還在沿用就沒有這一段。沒用：評估那天就是沒有方法的第 1 天
            DateTime? from = attempt.Result == AttemptResult.NotUseful && attempt.EvaluatedAt != null
                ? TimeZoneHelper.GetLocalNow(user, attempt.EvaluatedAt.Value).Date
                : attempt.AdoptedUntil?.AddDays(1);
            if (from == null)
            {
                return;
            }

            var dates = new List<DateTime>();
            for (DateTime date = from.Value; date < endBefore && dates.Count < NoAttemptMaxDays; date = date.AddDays(1))
            {
                if (!GoalCalendar.IsArchivedOn(goal, date))
                {
                    dates.Add(date);
                }
            }
            if (dates.Count > 0 && IsWeeklyCount(goal, dates[0]))
            {
                dates = dates.Take(dates.Count / GoalCalendar.DaysInWeek * GoalCalendar.DaysInWeek).ToList();
            }

            GoalCalendar.CountDone(goal, StatusByDate(goal), dates, today, out int doneCount, out int targetCount);
            item.StoppedDayCount = dates.Count;
            item.StoppedPercent = Percent(doneCount, targetCount);
        }

        // 算不出成功率（例如今天才開始）就回傳 null
        private TrendsExperimentAttemptViewModel BuildAttempt(Goal goal, Attempt attempt)
        {
            AttemptStatus status = GoalCalendar.StatusOf(attempt, today);
            DateTime to = attempt.EndDate;
            int? percent = attempt.Percent;    // 評估過的用評估時存的數字，才會跟 Log 一樣
            if (status == AttemptStatus.InProgress)
            {
                to = today.AddDays(-1);
                int partialDays = ((to - attempt.StartDate).Days + 1) % GoalCalendar.DaysInWeek;
                if (partialDays > 0 && IsWeeklyCount(goal, to.AddDays(-partialDays + 1)))
                {
                    to = to.AddDays(-partialDays);    // 還沒過完的實驗週算不出應該做幾天
                }
            }
            if (attempt.Result == null || percent == null)
            {
                percent = CompletionPercent(goal, attempt.StartDate, to);
            }
            if (percent == null)
            {
                return null;
            }

            return new TrendsExperimentAttemptViewModel
            {
                AttemptContent = attempt.Content,
                Percent = percent.Value,
                DayCount = (to - attempt.StartDate).Days + 1,
                Status = status,
                IsEarlyEvaluated = attempt.IsEarlyEvaluated
            };
        }

        private int? CompletionPercent(Goal goal, DateTime from, DateTime to)
        {
            GoalCalendar.CountDone(goal, StatusByDate(goal), from, to, today, out int doneCount, out int targetCount);
            return Percent(doneCount, targetCount);
        }

        private Dictionary<DateTime, CheckInStatus> StatusByDate(Goal goal)
        {
            return statusByGoal.TryGetValue(goal.Id, out Dictionary<DateTime, CheckInStatus> byDate)
                ? byDate
                : new Dictionary<DateTime, CheckInStatus>();
        }

        private static int? Percent(int doneCount, int targetCount)
        {
            return targetCount == 0 ? (int?)null : doneCount * 100 / targetCount;
        }

        private static bool IsWeeklyCount(Goal goal, DateTime date)
        {
            GoalSchedule schedule = GoalCalendar.ScheduleOn(goal.Schedules, date);
            return schedule != null && schedule.FrequencyType == FrequencyType.DaysPerWeek
                && (schedule.DaysPerWeek ?? GoalCalendar.DaysInWeek) < GoalCalendar.DaysInWeek;
        }

        // 算成功率的打卡：只有 ✓ 和 ×，跳過不算；沒排的日子多做的也不算
        private IEnumerable<Result> CountedResults()
        {
            foreach (Goal goal in goals.Where(g => statusByGoal.ContainsKey(g.Id)))
            {
                foreach (KeyValuePair<DateTime, CheckInStatus> day in statusByGoal[goal.Id])
                {
                    if (day.Value != CheckInStatus.Skipped && GoalCalendar.IsScheduled(GoalCalendar.ScheduleOn(goal.Schedules, day.Key), day.Key))
                    {
                        yield return new Result { GoalId = goal.Id, Date = day.Key, IsDone = day.Value == CheckInStatus.Done };
                    }
                }
            }
        }

        private static int? DonePercent(List<Result> results)
        {
            return results.Count == 0 ? (int?)null : results.Count(r => r.IsDone) * 100 / results.Count;
        }

        private static int DayCount(List<Result> results)
        {
            return results.Select(r => r.Date).Distinct().Count();
        }

        private class Result
        {
            public int GoalId { get; set; }
            public DateTime Date { get; set; }
            public bool IsDone { get; set; }
        }
    }
}

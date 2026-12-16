using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using TryLog.Models;
using TryLog.ViewModels.Logs;
using System.Data.Entity;
using System.Threading.Tasks;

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
            model.UsefulGoalCount =goals.Count(g=>g.Attempts.Any(a=>a.Result==AttemptResult.Useful));
            model.EvaluatedGoalCount = goals.Count(g => g.Attempts.Any(a => a.Result != null));

            //翻譯filter
            AttemptResult? wanted = null;
            if (filter == LogFilter.Useful)
            {
                wanted = AttemptResult.Useful;
            }
            else if (filter == LogFilter.NotUseful)
            {
                wanted = AttemptResult.NotUseful;
            }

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

                            // 沿用中：有用，而且是這個目標目前的方法（沒有被新方法換掉）
                            IsAdopted = a.Result == AttemptResult.Useful
                                && a == GoalCalendar.CurrentAttempt(g.Attempts, today)
                        })
                        .ToList()
            })
                .ToList();
            return model;
        }
    }
}
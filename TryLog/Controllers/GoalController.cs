using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels.Goals;

namespace TryLog.Controllers
{
    /// <summary>
    /// Goal 頁：看這一週的目標、新增目標、打卡、寫心得和記心情。
    /// 查詢和計算放在 GoalPageService，這裡只處理請求和存檔。
    /// </summary>
    public class GoalController : AppController
    {
        /// <summary>顯示 Goal 頁；week=prev 時看上一週（補記週末用）。</summary>
        [HttpGet]
        public async Task<ActionResult> Index(string week)
        {
            GoalIndexViewModel model = await new GoalPageService(db).BuildAsync(CurrentUser, DateTime.UtcNow, week == "prev");
            model.Form = new GoalFormViewModel { StartDate = model.Today };
            return View(model);
        }

        /// <summary>新增目標，連同第一筆頻率設定一起存。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Prefix = "Form")] GoalFormViewModel form)
        {
            if (form == null)
            {
                // 一個欄位都沒送時，MVC 給的是 null，而且 ModelState 還是有效
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            if (!ModelState.IsValid)
            {
                GoalIndexViewModel model = await BuildPageAsync();
                model.Form = form;
                model.ShowForm = true;
                return View("Index", model);
            }

            bool isCount = form.FrequencyType == FrequencyType.DaysPerWeek;
            DateTime startDate = form.StartDate.Value.Date;

            db.Goals.Add(new Goal
            {
                UserId = CurrentUser.Id,
                Name = form.Name.Trim(),
                Why = string.IsNullOrWhiteSpace(form.Why) ? null : form.Why.Trim(),
                StartDate = startDate,
                ReminderTime = form.ReminderTime,
                CreatedAt = DateTime.UtcNow,
                Schedules = new List<GoalSchedule>
                {
                    new GoalSchedule
                    {
                        EffectiveDate = startDate,
                        FrequencyType = form.FrequencyType,
                        DaysPerWeek = isCount ? form.DaysPerWeek : (int?)null,
                        Weekdays = isCount ? WeekdayFlags.None : form.ToWeekdayFlags()
                    }
                }
            });
            await db.SaveChangesAsync();

            // 不轉址的話，重新整理會再新增一次
            return RedirectToAction("Index");
        }

        /// <summary>記下或清除某一天的結果，回傳重畫好的那一列。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> CheckIn(CheckInForm form)
        {
            if (form == null || !ModelState.IsValid || (form.Status != null && !Enum.IsDefined(typeof(CheckInStatus), form.Status.Value)))
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }

            DateTime utcNow = DateTime.UtcNow;
            DateTime date = form.Date.Value.Date;
            Goal goal = await FindGoalAsync(form.GoalId.Value);
            if (goal == null)
            {
                return HttpNotFound();
            }

            string reason = CheckInRules.LockReason(goal, date, TimeZoneHelper.GetToday(CurrentUser, utcNow));
            if (reason != null)
            {
                return Rejected(reason);
            }
            bool isScheduled = GoalCalendar.IsScheduled(GoalCalendar.ScheduleOn(goal.Schedules, date), date);
            if (!CheckInRules.AllowsStatus(isScheduled, form.Status))
            {
                return Rejected("沒排的日子只能記做到");
            }

            CheckIn record = await FindOrAddCheckInAsync(goal.Id, date);
            record.Status = form.Status;
            string error = await SaveCheckInAsync(record, utcNow);
            if (error != null)
            {
                return Rejected(error);
            }

            GoalRowViewModel row = await new GoalPageService(db).BuildRowAsync(CurrentUser, goal.Id, GoalCalendar.WeekStart(date), utcNow);
            return PartialView("_GoalRow", row);
        }

        /// <summary>自動儲存某一天的心得。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Note(CheckInNoteForm form)
        {
            if (form == null || form.GoalId == null || form.Date == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            if (!ModelState.IsValid)
            {
                return Rejected(ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage);
            }

            DateTime utcNow = DateTime.UtcNow;
            DateTime date = form.Date.Value.Date;
            Goal goal = await FindGoalAsync(form.GoalId.Value);
            if (goal == null)
            {
                return HttpNotFound();
            }
            string reason = CheckInRules.LockReason(goal, date, TimeZoneHelper.GetToday(CurrentUser, utcNow));
            if (reason != null)
            {
                return Rejected(reason);
            }

            CheckIn record = await FindOrAddCheckInAsync(goal.Id, date);
            record.Note = string.IsNullOrWhiteSpace(form.Note) ? null : form.Note.Trim();
            string error = await SaveCheckInAsync(record, utcNow);
            return error == null ? new HttpStatusCodeResult(HttpStatusCode.NoContent) : Rejected(error);
        }

        /// <summary>記下或改掉某一天的心情。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Mood(MoodForm form)
        {
            if (form == null || !ModelState.IsValid)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }

            DateTime date = form.Date.Value.Date;
            string reason = GoalPageService.MoodLockReason(date, TimeZoneHelper.GetToday(CurrentUser, DateTime.UtcNow));
            if (reason != null)
            {
                return Rejected(reason);
            }

            DailyMood mood = await db.DailyMoods.SingleOrDefaultAsync(m => m.UserId == CurrentUser.Id && m.Date == date);
            if (mood == null)
            {
                mood = db.DailyMoods.Add(new DailyMood { UserId = CurrentUser.Id, Date = date });
            }
            mood.Mood = form.Mood.Value;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // 兩個分頁同時記同一天時，第二次新增會撞到 (UserId, Date) 唯一索引
                return Rejected("剛剛同時存了兩次，請再試一次");
            }
            return new HttpStatusCodeResult(HttpStatusCode.NoContent);
        }

        /// <summary>打卡後重畫今天卡和本週卡；week=prev 時本週卡是上週。</summary>
        [HttpGet]
        public async Task<ActionResult> Hero(string week)
        {
            GoalHeroViewModel hero = await new GoalPageService(db).BuildHeroAsync(CurrentUser, DateTime.UtcNow, week == "prev");
            return PartialView("_GoalHero", hero);
        }

        private Task<GoalIndexViewModel> BuildPageAsync()
        {
            return new GoalPageService(db).BuildAsync(CurrentUser, DateTime.UtcNow, false);
        }

        private Task<Goal> FindGoalAsync(int goalId)
        {
            // 只找自己的、沒封存的目標，別人的目標當作不存在
            return db.Goals
                .Include(g => g.Schedules)
                .Include(g => g.Attempts)
                .SingleOrDefaultAsync(g => g.Id == goalId && g.UserId == CurrentUser.Id && g.ArchivedAt == null);
        }

        private async Task<CheckIn> FindOrAddCheckInAsync(int goalId, DateTime date)
        {
            CheckIn record = await db.CheckIns.SingleOrDefaultAsync(c => c.GoalId == goalId && c.Date == date);
            if (record == null)
            {
                record = db.CheckIns.Add(new CheckIn { GoalId = goalId, Date = date });
            }
            return record;
        }

        /// <summary>存檔；結果、心得、照片都沒了就整筆刪掉。失敗時回傳給使用者看的訊息。</summary>
        private async Task<string> SaveCheckInAsync(CheckIn record, DateTime utcNow)
        {
            bool isEmpty = record.Status == null && record.Note == null && record.PhotoPath == null;
            if (isEmpty)
            {
                db.CheckIns.Remove(record);
            }
            else
            {
                record.UpdatedAt = utcNow;
            }

            try
            {
                await db.SaveChangesAsync();
                return null;
            }
            catch (DbUpdateException)
            {
                // 同一格同時送兩次時，第二次新增會撞到 (GoalId, Date) 唯一索引
                return "剛剛同時存了兩次，請再試一次";
            }
        }

        private ActionResult Rejected(string message)
        {
            Response.StatusCode = (int)HttpStatusCode.BadRequest;
            // 不設的話，IIS 會把 400 換成它自己的錯誤頁，前端就拿不到訊息
            Response.TrySkipIisCustomErrors = true;
            return Content(message, "text/plain");
        }
    }
}

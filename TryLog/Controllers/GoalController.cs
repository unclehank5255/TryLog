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
using TryLog.ViewModels;
using TryLog.ViewModels.Goals;

namespace TryLog.Controllers
{
    /// <summary>
    /// Goal 頁：看這一週的目標、新增和管理目標（編輯、釘選、排序、封存、刪除）、打卡、寫心得和記心情。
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

            DateTime startDate = form.StartDate.Value.Date;
            var schedule = new GoalSchedule { EffectiveDate = startDate };
            ApplyFrequency(schedule, form);

            db.Goals.Add(new Goal
            {
                UserId = CurrentUser.Id,
                Name = form.Name.Trim(),
                Why = string.IsNullOrWhiteSpace(form.Why) ? null : form.Why.Trim(),
                StartDate = startDate,
                ReminderTime = form.ReminderTime,
                CreatedAt = DateTime.UtcNow,
                Schedules = new List<GoalSchedule> { schedule }
            });
            await db.SaveChangesAsync();

            // 不轉址的話，重新整理會再新增一次
            return RedirectToAction("Index");
        }

        /// <summary>編輯目標：名稱、為什麼、提醒馬上改；頻率從下週一生效（還沒開始的目標直接改）。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(int id, [Bind(Prefix = "Form")] GoalFormViewModel form)
        {
            Goal goal = await FindGoalAsync(id);
            if (goal == null)
            {
                return HttpNotFound();
            }
            if (form == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }

            DateTime today = TimeZoneHelper.GetToday(CurrentUser, DateTime.UtcNow);
            // 開始日期建立後不能改，編輯視窗不會送這個欄位
            ModelState.Remove("Form.StartDate");
            form.StartDate = goal.StartDate;
            if (!ModelState.IsValid)
            {
                GoalIndexViewModel model = await BuildPageAsync();
                model.Form = form;
                model.ShowForm = true;
                model.EditGoalId = goal.Id;
                model.EditGoalStarted = goal.StartDate <= today;
                return View("Index", model);
            }

            goal.Name = form.Name.Trim();
            goal.Why = string.IsNullOrWhiteSpace(form.Why) ? null : form.Why.Trim();
            goal.ReminderTime = form.ReminderTime;
            ChangeFrequency(goal, form, today);
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>釘選或取消釘選；釘選的目標永遠排最上面。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Pin(int id)
        {
            Goal goal = await FindGoalAsync(id);
            if (goal == null)
            {
                return HttpNotFound();
            }
            goal.IsPinned = !goal.IsPinned;
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>換排序方式（照提醒時間或照名字），記在帳號上。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Sort(GoalSortMode? mode)
        {
            if (mode == null || !Enum.IsDefined(typeof(GoalSortMode), mode.Value))
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            CurrentUser.SortMode = mode.Value;
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>封存：只寫 ArchivedAt，不動方法的日期；實驗第一天封存就取消那個實驗。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Archive(int id)
        {
            Goal goal = await FindGoalAsync(id);
            if (goal == null)
            {
                return HttpNotFound();
            }

            DateTime utcNow = DateTime.UtcNow;
            DateTime today = TimeZoneHelper.GetToday(CurrentUser, utcNow);
            Attempt method = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            if (GoalCalendar.StatusOf(method, today) == MethodStatus.InProgress && method.StartDate == today)
            {
                db.Attempts.Remove(method);
            }
            goal.ArchivedAt = utcNow;
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>恢復封存的目標：只把 ArchivedAt 清掉，紀錄本來就都在。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Restore(int id)
        {
            Goal goal = await db.Goals.SingleOrDefaultAsync(g => g.Id == id && g.UserId == CurrentUser.Id && g.ArchivedAt != null);
            if (goal == null)
            {
                return HttpNotFound();
            }
            goal.ArchivedAt = null;
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>刪除目標，打卡、心得、頻率、方法由資料庫的串聯刪除一起刪掉。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(int id)
        {
            // 封存的也可以刪（從已封存列表）
            Goal goal = await db.Goals.SingleOrDefaultAsync(g => g.Id == id && g.UserId == CurrentUser.Id);
            if (goal == null)
            {
                return HttpNotFound();
            }
            db.Goals.Remove(goal);
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        private static void ApplyFrequency(GoalSchedule schedule, GoalFormViewModel form)
        {
            bool isCount = form.FrequencyType == FrequencyType.DaysPerWeek;
            schedule.FrequencyType = form.FrequencyType;
            schedule.DaysPerWeek = isCount ? form.DaysPerWeek : (int?)null;
            schedule.Weekdays = isCount ? WeekdayFlags.None : form.ToWeekdayFlags();
        }

        private static bool SameFrequency(GoalSchedule schedule, GoalFormViewModel form)
        {
            var wanted = new GoalSchedule();
            ApplyFrequency(wanted, form);
            return schedule.FrequencyType == wanted.FrequencyType
                && schedule.DaysPerWeek == wanted.DaysPerWeek
                && schedule.Weekdays == wanted.Weekdays;
        }

        /// <summary>改頻率：已經開始的目標新增一筆下週一生效的設定，這週和過去的數字才不會變。</summary>
        private void ChangeFrequency(Goal goal, GoalFormViewModel form, DateTime today)
        {
            GoalSchedule latest = GoalPageService.LatestSchedule(goal);
            if (SameFrequency(latest, form))
            {
                return;
            }
            if (goal.StartDate > today)
            {
                // 還沒開始就沒有紀錄，直接改原本那筆（12/6 決定）
                ApplyFrequency(latest, form);
                return;
            }

            DateTime nextMonday = GoalCalendar.WeekStart(today).AddDays(GoalCalendar.DaysInWeek);
            if (latest.EffectiveDate != nextMonday)
            {
                var schedule = new GoalSchedule { GoalId = goal.Id, EffectiveDate = nextMonday };
                ApplyFrequency(schedule, form);
                db.GoalSchedules.Add(schedule);
                return;
            }

            // 這週已經改過一次：改回現在生效的設定就取消變更，否則覆蓋下週一那筆
            GoalSchedule current = goal.Schedules.Where(s => s.EffectiveDate < nextMonday).OrderByDescending(s => s.EffectiveDate).FirstOrDefault();
            if (current != null && SameFrequency(current, form))
            {
                db.GoalSchedules.Remove(latest);
            }
            else
            {
                ApplyFrequency(latest, form);
            }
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

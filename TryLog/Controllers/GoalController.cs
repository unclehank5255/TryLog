using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels;
using TryLog.ViewModels.Goals;

namespace TryLog.Controllers
{
    /// <summary>
    /// Goal 頁：看這一週的目標、新增和管理目標（編輯、釘選、排序、封存、刪除）、打卡、寫心得、加照片和記心情。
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

        /// <summary>封存：記下封存期間，沿用中的方法只用到昨天；不動方法的日期。實驗第一天封存就取消那個實驗。</summary>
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
            Attempt attempt = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            if (GoalCalendar.StatusOf(attempt, today) == AttemptStatus.InProgress && attempt.StartDate == today)
            {
                db.Attempts.Remove(attempt);
                // 取消後會回到上一個方法，它可能還在沿用，也要一起結束
                attempt = GoalCalendar.CurrentAttempt(goal.Attempts.Where(a => a != attempt), today);
            }
            if (GoalCalendar.StatusOf(attempt, today) == AttemptStatus.Adopted)
            {
                attempt.AdoptedUntil = today.AddDays(-1);
            }
            goal.ArchivedAt = utcNow;
            db.GoalArchivePeriods.Add(new GoalArchivePeriod { GoalId = goal.Id, ArchivedOn = today });
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>恢復封存的目標：清掉 ArchivedAt、記下恢復日；停用的方法不會自己回來。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Restore(int id)
        {
            Goal goal = await db.Goals
                .Include(g => g.ArchivePeriods)
                .SingleOrDefaultAsync(g => g.Id == id && g.UserId == CurrentUser.Id && g.ArchivedAt != null);
            if (goal == null)
            {
                return HttpNotFound();
            }
            goal.ArchivedAt = null;

            DateTime today = TimeZoneHelper.GetToday(CurrentUser, DateTime.UtcNow);
            // 連點兩次封存可能留下兩筆，還沒恢復的都要處理
            foreach (GoalArchivePeriod period in goal.ArchivePeriods.Where(p => p.RestoredOn == null).ToList())
            {
                if (today <= period.ArchivedOn)
                {
                    db.GoalArchivePeriods.Remove(period);   // 同一天恢復，等於沒封存過
                }
                else
                {
                    period.RestoredOn = today;
                }
            }
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>刪除目標，打卡、心得、頻率、方法由資料庫的串聯刪除一起刪掉，照片檔另外刪。</summary>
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
            List<string> photoPaths = await db.CheckIns
                .Where(c => c.GoalId == id && c.PhotoPath != null)
                .Select(c => c.PhotoPath)
                .ToListAsync();
            db.Goals.Remove(goal);
            await db.SaveChangesAsync();

            // 資料庫刪成功才刪檔案，失敗的話照片還在
            var photos = new PhotoService();
            photoPaths.ForEach(photos.Delete);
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

        /// <summary>上傳某一天的照片：縮小、檢查通過才存，回傳重畫好的那一列。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> UploadPhoto(CheckInKeyForm form, HttpPostedFileBase photo)
        {
            if (form == null || !ModelState.IsValid || photo == null || photo.ContentLength == 0)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            if (photo.ContentLength > PhotoService.MaxUploadBytes)
            {
                return Rejected("照片太大了，請換一張");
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
            CheckIn record = await db.CheckIns.SingleOrDefaultAsync(c => c.GoalId == goal.Id && c.Date == date);
            if (record != null && record.PhotoPath != null)
            {
                // 照片可以刪、不能換（11/22）
                return Rejected("這天已經有照片了，要換的話先刪掉原本那張");
            }

            byte[] jpeg;
            try
            {
                jpeg = PhotoService.Shrink(photo.InputStream);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)
            {
                // GDI+ 遇到壞掉或不支援的圖，會丟 OutOfMemoryException 或 ExternalException，不是真的記憶體不夠
                return Rejected("這個檔案打不開，請換一張 JPG 或 PNG 照片");
            }

            var photos = new PhotoService();
            PhotoCheck check = await photos.CheckAsync(jpeg);
            if (check == PhotoCheck.Unavailable)
            {
                return Rejected("現在沒辦法檢查照片，請稍後再試");
            }
            if (check == PhotoCheck.Blocked)
            {
                // 標記帳號，之後後台才查得到誰傳過不當照片
                if (CurrentUser.MarkedAt == null)
                {
                    CurrentUser.MarkedAt = utcNow;
                    await db.SaveChangesAsync();
                }
                return Rejected("這張照片無法上傳，請換一張");
            }

            string path = photos.Save(CurrentUser.Id, jpeg);
            if (record == null)
            {
                record = db.CheckIns.Add(new CheckIn { GoalId = goal.Id, Date = date });
            }
            record.PhotoPath = path;
            string error = await SaveCheckInAsync(record, utcNow);
            if (error != null)
            {
                photos.Delete(path);
                return Rejected(error);
            }

            GoalRowViewModel row = await new GoalPageService(db).BuildRowAsync(CurrentUser, goal.Id, GoalCalendar.WeekStart(date), utcNow);
            return PartialView("_GoalRow", row);
        }

        /// <summary>刪掉某一天的照片，回傳重畫好的那一列。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeletePhoto(CheckInKeyForm form)
        {
            if (form == null || !ModelState.IsValid)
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

            // 照片在任何看得到的地方都能刪（11/22），所以不檢查補記範圍
            CheckIn record = await db.CheckIns.SingleOrDefaultAsync(c => c.GoalId == goal.Id && c.Date == date);
            if (record != null && record.PhotoPath != null)
            {
                string path = record.PhotoPath;
                record.PhotoPath = null;
                string error = await SaveCheckInAsync(record, utcNow);
                if (error != null)
                {
                    return Rejected(error);
                }
                new PhotoService().Delete(path);
            }

            GoalRowViewModel row = await new GoalPageService(db).BuildRowAsync(CurrentUser, goal.Id, GoalCalendar.WeekStart(date), utcNow);
            return PartialView("_GoalRow", row);
        }

        /// <summary>在 Try、Log 的視窗刪掉某一天的照片；封存的目標也能刪。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteRecordPhoto(CheckInKeyForm form)
        {
            if (form == null || !ModelState.IsValid)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            int goalId = form.GoalId.Value;
            DateTime date = form.Date.Value.Date;

            CheckIn record = await db.CheckIns
                .SingleOrDefaultAsync(c => c.GoalId == goalId && c.Date == date && c.Goal.UserId == CurrentUser.Id);

            if (record == null || record.PhotoPath == null)
            {
                return HttpNotFound();
            }

            string path = record.PhotoPath;
            record.PhotoPath = null;
            string error = await SaveCheckInAsync(record, DateTime.UtcNow);
            if (error != null)
            {
                return Rejected(error);   // 資料庫沒存成功，檔案就不要刪
            }
            new PhotoService().Delete(path);

            return new HttpStatusCodeResult(HttpStatusCode.NoContent);
        }


        /// <summary>下載目標提醒的 .ics；不是自己的、已封存或沒設提醒時間的都當作不存在。</summary>
        [HttpGet]
        public async Task<ActionResult> Calendar(int id)
        {
            Goal goal = await FindGoalAsync(id);
            DateTime utcNow = DateTime.UtcNow;
            GoalReminderEvent reminder = goal == null
                ? null
                : GoalReminderEvent.For(goal, TimeZoneHelper.GetToday(CurrentUser, utcNow));
            if (reminder == null)
            {
                return HttpNotFound();
            }

            return File(Encoding.UTF8.GetBytes(reminder.ToIcs(utcNow)), "text/calendar; charset=utf-8", "trylog-" + goal.Id + ".ics");
        }

        /// <summary>給本人看某一天的照片。</summary>
        [HttpGet]
        public async Task<ActionResult> Photo(int goalId, DateTime date)
        {
            string path = await db.CheckIns
                .Where(c => c.GoalId == goalId && c.Date == date && c.Goal.UserId == CurrentUser.Id)
                .Select(c => c.PhotoPath)
                .SingleOrDefaultAsync();
            string file = path == null ? null : new PhotoService().FullPath(path);
            if (file == null || !System.IO.File.Exists(file))
            {
                return HttpNotFound();
            }

            // 網址帶著檔名當版本，同一個網址內容不會變，可以放心讓瀏覽器快取；Private 是不讓中間的代理伺服器存
            Response.Cache.SetCacheability(HttpCacheability.Private);
            Response.Cache.SetMaxAge(TimeSpan.FromDays(30));
            return File(file, "image/jpeg");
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

        /// <summary>打卡後重畫橫幅；justRecordedGoalId 是剛在橫幅上記的那個目標。</summary>
        [HttpGet]
        public async Task<ActionResult> Hero(int? justRecordedGoalId)
        {
            GoalHeroViewModel hero = await new GoalPageService(db).BuildHeroAsync(CurrentUser, DateTime.UtcNow, justRecordedGoalId);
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

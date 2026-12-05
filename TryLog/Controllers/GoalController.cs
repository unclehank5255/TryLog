using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels.Goals;

namespace TryLog.Controllers
{
    /// <summary>
    /// Goal 頁：看這一週的目標、新增目標。
    /// 查詢和計算放在 GoalPageService，這裡只處理請求和存檔。
    /// </summary>
    public class GoalController : AppController
    {
        /// <summary>顯示 Goal 頁。</summary>
        [HttpGet]
        public async Task<ActionResult> Index()
        {
            GoalIndexViewModel model = await BuildPageAsync();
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

        private Task<GoalIndexViewModel> BuildPageAsync()
        {
            return new GoalPageService(db).BuildAsync(CurrentUser, DateTime.UtcNow);
        }
    }
}

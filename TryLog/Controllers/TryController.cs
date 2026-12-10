using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels.Goals;
using TryLog.ViewModels.Trys;
using System.Data.Entity;

namespace TryLog.Controllers
{
    /// <summary>
    /// Try 頁：看每個目標目前的方法、開始新方法、評估。
    /// 計算放在 TryPageService，這裡只處理請求和存檔。
    /// </summary>
    public class TryController : AppController
    {
        /// <summary>Try 頁：統計卡和每個目標目前的方法。</summary>
        public async Task<ActionResult> Index()
        {
            TryIndexViewModel model = await new TryPageService(db).BuildIndexAsync(CurrentUser, DateTime.UtcNow);
            return View(model);
        }

        /// <summary>幫一個目標開始新方法，從今天開始試 1～4 週。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Prefix = "Form")] TryFormViewModel form)
        {
            if (form == null)
            {
                // 一個欄位都沒送時，MVC 給的是 null，而且 ModelState 還是有效
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }

            DateTime today = TimeZoneHelper.GetToday(CurrentUser, DateTime.UtcNow);
            Goal goal = null;
            if (form.GoalId != null)
            {
                goal = await db.Goals
                    .Include(g => g.Attempts)
                    .SingleOrDefaultAsync(g => g.Id == form.GoalId.Value && g.UserId == CurrentUser.Id && g.ArchivedAt == null);
                if (goal == null)
                {
                    return HttpNotFound();
                }

                // 畫面上不能選，但兩個分頁同時開、或直接送請求時，還是會送到這裡
                string blocked = TryPageService.BlockedReason(goal, today);
                if (blocked != null)
                {
                    ModelState.AddModelError("Form.GoalId", "這個目標現在不能開新方法（" + blocked + "）");
                }
            }

            if (!ModelState.IsValid)
            {
                TryIndexViewModel model = await new TryPageService(db).BuildIndexAsync(CurrentUser, DateTime.UtcNow);
                model.Form = form;
                model.ShowForm = true;
                return View("Index", model);
            }

            // 沿用中的目標不用改舊方法的 EndDate：新方法從今天開始，日期就會算到新方法
            db.Attempts.Add(new Attempt
            {
                GoalId = goal.Id,
                AttemptNo = TryPageService.NextAttemptNo(goal),
                Content = form.Action.Trim(),
                StartDate = today,
                EndDate = today.AddDays(form.TrialDays - 1)
            });
            await db.SaveChangesAsync();

            // 不轉址的話，重新整理會再新增一次
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<ActionResult> Evaluate()
        {
            return View();
        }
    }
}
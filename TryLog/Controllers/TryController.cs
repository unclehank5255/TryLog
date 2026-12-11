using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
using TryLog.ViewModels;
using TryLog.ViewModels.Goals;
using TryLog.ViewModels.Trys;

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
                EndDate = today.AddDays(form.AttemptDays - 1)
            });
            await db.SaveChangesAsync();

            // 不轉址的話，重新整理會再新增一次
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Evaluate([Bind(Prefix = "Evaluate")] TryEvaluateViewModel evaluate)
        {
            if (evaluate == null)
            {
                // 一個欄位都沒送時，MVC 給的是 null，而且 ModelState 還是有效
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            if (evaluate.Choice == EvaluateChoice.Undetermined && evaluate.ExtendWeeks == null)
            {
                ModelState.AddModelError("Evaluate.ExtendWeeks", "請選擇再試週數");
            }
            if (!ModelState.IsValid)
            {
                // 暫時版：之後改成重畫 Index 並打開評估視窗、顯示錯誤（待辦）
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            int goalId = evaluate.GoalId;
            int attemptNo = evaluate.AttemptNo;
            DateTime utcNow = DateTime.UtcNow;                              // 時間點：給 EvaluatedAt 用
            DateTime today = TimeZoneHelper.GetToday(CurrentUser, utcNow);  // 使用者的日期：給日期比較用
            Attempt attempt = await db.Attempts
                .SingleOrDefaultAsync(a => a.GoalId == goalId && a.AttemptNo == attemptNo && a.Goal.UserId == CurrentUser.Id && a.Goal.ArchivedAt == null);
            if (attempt == null)
            {
                return HttpNotFound();
            }
            AttemptStatus status = GoalCalendar.StatusOf(attempt, today);
            if (status != AttemptStatus.InProgress && status != AttemptStatus.Pending)
            {
                return new HttpStatusCodeResult(HttpStatusCode.Conflict, "不允許這個操作");
            }
            DateTime yesterday = today.AddDays(-1);
            if (yesterday < attempt.StartDate)
            {
                // 還沒過一天就評估，會讓使用者覺得不合理
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest, "不允許這個操作");
            }
            // 提前評估代表已經知道結果；看不出來就讓它繼續跑，不用評估（12/11 決定）
            if (evaluate.Choice == EvaluateChoice.Undetermined && status == AttemptStatus.InProgress)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest, "不允許這個操作");
            }
            switch (evaluate.Choice.Value)
            {
                case EvaluateChoice.Useful:
                case EvaluateChoice.NotUseful:
                    if (status == AttemptStatus.InProgress)
                    {
                        attempt.EndDate = yesterday;
                    }
                    attempt.Result = evaluate.Choice == EvaluateChoice.Useful
                    ? AttemptResult.Useful
                    : AttemptResult.NotUseful;
                    attempt.EvaluatedAt = utcNow;   // 只有有用／沒用才填（11 月的設計決定）
                    break;
                case EvaluateChoice.Undetermined:
                    // 同一筆延長，不開新的；Result、EvaluatedAt 維持 null
                    // 從今天起算 N 週：今天是第 1 天，所以 -1（例：11/11 + 1 週 → 11/17）
                    attempt.EndDate = today.AddDays(evaluate.ExtendWeeks.Value * 7 - 1);
                    break;
            }
            attempt.Plus = evaluate.Plus;
            attempt.Minus = evaluate.Minus;
            await db.SaveChangesAsync();

            if (evaluate.OpenNewAttempt)
            {
                // 回 Try 頁並告訴它：幫這個目標打開新方法視窗（Index 要接這個參數，待辦）
                return RedirectToAction("Index", new { newTryGoalId = goalId });
            }
            return RedirectToAction("Index");

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Cancel(int goalId, int attemptNo)
        {
            Attempt attempt = await db.Attempts.SingleOrDefaultAsync(a => a.GoalId == goalId && a.AttemptNo == attemptNo && a.Goal.UserId == CurrentUser.Id && a.Goal.ArchivedAt == null);
            if (attempt == null)
            {
                return HttpNotFound();
            }
            DateTime utcNow = DateTime.UtcNow;                              // 時間點
            DateTime today = TimeZoneHelper.GetToday(CurrentUser, utcNow);  // 使用者的日期：給日期比較用
            AttemptStatus status = GoalCalendar.StatusOf(attempt, today);
            if (status != AttemptStatus.InProgress && status != AttemptStatus.Pending)
            {
                return new HttpStatusCodeResult(HttpStatusCode.Conflict, "不允許這個操作");
            }
            if (attempt.StartDate != today)
            {
                // 還沒過一天就取消，因為可能是誤觸
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest, "不允許這個操作");
            }
            db.Attempts.Remove(attempt);
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Rename(int goalId, int attemptNo, string newName)
        {
            Attempt attempt = await db.Attempts.SingleOrDefaultAsync(a => a.GoalId == goalId && a.AttemptNo == attemptNo && a.Goal.UserId == CurrentUser.Id && a.Goal.ArchivedAt == null);
            if (attempt == null)
            {
                return HttpNotFound();
            }
            if (string.IsNullOrWhiteSpace(newName))
            {
                ModelState.AddModelError("newName", "請輸入方法名稱");
            }
            else if (newName.Trim().Length > 30)
            {
                ModelState.AddModelError("newName", "方法名稱最多 30 字");
            }
            if (!ModelState.IsValid)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            attempt.Content = newName.Trim();
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }
    }
}
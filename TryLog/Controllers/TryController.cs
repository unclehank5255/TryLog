using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using System.Xml.Linq;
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
        public async Task<ActionResult> Index(int? newTryGoalId, int? openGoalId, string idea)
        {
            TryIndexViewModel model = await new TryPageService(db).BuildIndexAsync(CurrentUser, DateTime.UtcNow);
            if (newTryGoalId != null
            && model.Choices.Any(c => c.GoalId == newTryGoalId.Value && c.BlockedReason == null))
            {
                model.OpenModal = OpenModal.NewTry;              // 告訴畫面：打開新方法視窗
                model.NewAttempt.GoalId = newTryGoalId.Value;    // 預先選好剛剛評估的那個目標
                model.NewAttempt.AttemptContent = idea;          // Goal 引導挑的那一句，可以再改
            }
            // 列表只有本人、沒封存、有目前方法的目標；不在裡面就當沒帶參數，照常顯示
            if (openGoalId != null && model.Attempts.Any(a => a.GoalId == openGoalId.Value))
            {
                model.OpenRecordGoalId = openGoalId.Value;
            }
            return View(model);
        }

        /// <summary>幫一個目標開始新方法，從今天開始試 1～4 週。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Prefix = "NewAttempt")] TryFormViewModel form)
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
                    ModelState.AddModelError("NewAttempt.GoalId", "這個目標現在不能開新方法（" + blocked + "）");
                }
            }

            if (!ModelState.IsValid)
            {
                TryIndexViewModel model = await new TryPageService(db).BuildIndexAsync(CurrentUser, DateTime.UtcNow);
                model.NewAttempt = form;
                model.OpenModal = OpenModal.NewTry;
                return View("Index", model);
            }

            // 沿用中的目標不用改舊方法的 EndDate：新方法從今天開始，日期就會算到新方法
            db.Attempts.Add(new Attempt
            {
                GoalId = goal.Id,
                AttemptNo = TryPageService.NextAttemptNo(goal),
                Content = form.AttemptContent.Trim(),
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
                // 1. 從資料庫重撈顯示資料（目標名稱、完成率…）
                TryEvaluateViewModel refill = await new TryPageService(db)
                    .BuildEvaluateAsync(CurrentUser, evaluate.GoalId, evaluate.AttemptNo, DateTime.UtcNow);

                // 找不到或不是本人的
                if (refill == null)
                {
                    return HttpNotFound();
                }

                // 2. 把使用者打的放回去，重畫後不用重打
                refill.Choice = evaluate.Choice;
                refill.ExtendWeeks = evaluate.ExtendWeeks;
                refill.NextStep = evaluate.NextStep;
                refill.Minus = evaluate.Minus;
                refill.Plus = evaluate.Plus;

                // 3. 建整頁、放進去、打開評估視窗（跟 Rename 一樣的三行）
                TryIndexViewModel model = await new TryPageService(db).BuildIndexAsync(CurrentUser, DateTime.UtcNow);
                model.Evaluate = refill;
                model.OpenModal = OpenModal.Evaluate;
                return View("Index", model);
            }
            // 畫面上選不到這些組合，但直接送請求還是會送到這裡
            if (evaluate.Choice != EvaluateChoice.Undetermined
                && (evaluate.NextStep == null || !Enum.IsDefined(typeof(EvaluateNextStep), evaluate.NextStep.Value)
                    || (evaluate.Choice == EvaluateChoice.NotUseful && evaluate.NextStep == EvaluateNextStep.KeepUsing)))
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest, "不允許這個操作");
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
                        // EndDate 被改成昨天後，原本預定到哪天就查不到了，只能在這裡記下是提前評估
                        attempt.IsEarlyEvaluated = true;
                    }
                    attempt.Result = evaluate.Choice == EvaluateChoice.Useful
                    ? AttemptResult.Useful
                    : AttemptResult.NotUseful;
                    attempt.EvaluatedAt = utcNow;   // 只有有用／沒用才填（11 月的設計決定）
                    if (evaluate.Choice == EvaluateChoice.Useful && evaluate.NextStep == EvaluateNextStep.Stop)
                    {
                        attempt.AdoptedUntil = yesterday;   // 今天就是沒有方法的第 1 天
                    }

                    // 算成績：跟評估視窗用同一個方法，數字才會跟使用者看到的一樣
                    TryPageService service = new TryPageService(db);
                    TryEvaluateViewModel score = await service.BuildEvaluateAsync(CurrentUser, goalId, attemptNo, utcNow);

                    attempt.DoneCount = score.DoneCount;
                    attempt.TargetCount = score.TargetCount;
                    attempt.RecordedDayCount = score.Facts.ActualDoneCount + score.Facts.MissedCount + score.Facts.SkippedCount;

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

            if (evaluate.NextStep == EvaluateNextStep.TryNew)
            {
                // 回 Try 頁並告訴它：幫這個目標打開新方法視窗
                return RedirectToAction("Index", new { newTryGoalId = goalId });
            }
            return RedirectToAction("Index");

        }
        /// <summary>暫時不試方法：沿用中的方法只用到昨天，今天起是沒有方法的日子。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Stop(int goalId, int attemptNo)
        {
            Goal goal = await db.Goals
                .Include(g => g.Attempts)
                .SingleOrDefaultAsync(g => g.Id == goalId && g.UserId == CurrentUser.Id && g.ArchivedAt == null);
            if (goal == null || goal.Attempts.All(a => a.AttemptNo != attemptNo))
            {
                return HttpNotFound();
            }

            DateTime today = TimeZoneHelper.GetToday(CurrentUser, DateTime.UtcNow);
            // 換過新方法的舊方法也是「有用」，所以要先確認是目標現在的方法
            Attempt current = GoalCalendar.CurrentAttempt(goal.Attempts, today);
            if (current == null || current.AttemptNo != attemptNo || GoalCalendar.StatusOf(current, today) != AttemptStatus.Adopted)
            {
                return new HttpStatusCodeResult(HttpStatusCode.Conflict, "不允許這個操作");
            }
            current.AdoptedUntil = today.AddDays(-1);
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        /// <summary>打開評估視窗時，JS 呼叫這裡拿這一筆的顯示資料（回傳一小塊 HTML）。</summary>
        [HttpGet]
        public async Task<ActionResult> EvaluateForm(int goalId, int attemptNo)
        {
            TryEvaluateViewModel evaluate = await new TryPageService(db).BuildEvaluateAsync(CurrentUser, goalId, attemptNo, DateTime.UtcNow);
            if (evaluate == null)
            {
                return HttpNotFound();
            }
            return PartialView("_EvaluateModal", evaluate);
        }

        /// <summary>打開這輪紀錄視窗時，JS 呼叫這裡拿整個視窗的內容（回傳一小塊 HTML）。</summary>
        [HttpGet]
        public async Task<ActionResult> RecordForm(int goalId, int attemptNo)
        {
            // 找不到、不是本人、已封存都回 404，條件跟 EvaluateForm 一樣
            TryRecordViewModel record = await new TryPageService(db).BuildRecordAsync(CurrentUser, goalId, attemptNo, DateTime.UtcNow);
            if (record == null)
            {
                return HttpNotFound();
            }
            return PartialView("_RecordModal", record);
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
        public async Task<ActionResult> Rename([Bind(Prefix = "Rename")] TryRenameViewModel rename)
        {
            if (rename == null)
            {
                // 一個欄位都沒送時，MVC 給的是 null，而且 ModelState 還是有效
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            Attempt attempt = await db.Attempts.SingleOrDefaultAsync(a => a.GoalId == rename.GoalId && a.AttemptNo == rename.AttemptNo && a.Goal.UserId == CurrentUser.Id && a.Goal.ArchivedAt == null);
            if (attempt == null)
            {
                return HttpNotFound();
            }
            if (!ModelState.IsValid)
            {
                // 重畫這輪紀錄視窗，停在輸入框；換過方法的舊方法沒有紀錄視窗
                TryRecordViewModel record = await new TryPageService(db).BuildRecordAsync(CurrentUser, rename.GoalId, rename.AttemptNo, DateTime.UtcNow);
                if (record == null)
                {
                    return new HttpStatusCodeResult(HttpStatusCode.Conflict, "不允許這個操作");
                }
                TryIndexViewModel model = await new TryPageService(db).BuildIndexAsync(CurrentUser, DateTime.UtcNow);
                model.Record = record;
                model.OpenModal = OpenModal.Rename;
                return View("Index", model);
            }
            attempt.Content = rename.AttemptContent.Trim();
            await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }
    }
}
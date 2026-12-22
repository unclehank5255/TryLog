using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

using System;
using System.Threading.Tasks;
using System.Web.Mvc;
using TryLog.Service;
using TryLog.ViewModels.Logs;
using TryLog.Models;

namespace TryLog.Controllers
{
    /// <summary>Log 頁：回顧試過的方法，只能看不能改。</summary>
    public class LogController : AppController
    {
        /// <summary>Log 第一層：統計卡和目標列表。</summary>
        public async Task<ActionResult> Index(string filter)
        {
            // 1. 收：把網址的文字換成篩選選項，沒帶或亂填就是「全部」
            LogFilter selected = ToLogFilter(filter);

            // 2. 叫：請 Service 算好整頁的資料
            LogPageService service = new LogPageService(db);
            LogIndexViewModel model = await service.BuildIndexAsync(CurrentUser, DateTime.UtcNow, selected);

            // 3. 回：交給 View 畫出來
            return View(model);
        }

        /// <summary>Log 第二層：一個目標試過的所有方法。</summary>
        public async Task<ActionResult> Goal(int? id, string filter)
        {
            if (id == null)
            {
                return HttpNotFound();
            }
            // 1. 收：把網址的文字換成篩選選項，沒帶或亂填就是「全部」
            LogFilter selected = ToLogFilter(filter);

            // 2. 叫：請 Service 算好整頁的資料
            LogPageService service = new LogPageService(db);
            LogGoalViewModel model = await service.BuildGoalAsync(CurrentUser, id.Value, DateTime.UtcNow, selected);
            if (model == null)
            {
                return HttpNotFound();
            }
            // 3. 回：交給 View 畫出來
            return View(model);
        }

        public async Task<ActionResult> AttemptDetail(int? goalId, int? attemptNo)
        {
            if (goalId == null || attemptNo == null)
            {
                return HttpNotFound();
            }
            // 1. 收：把網址的文字換成篩選選項，沒帶或亂填就是「全部」
            LogPageService service = new LogPageService(db);
            LogAttemptDetailViewModel model = await service.BuildLogAttemptDetailAsync(CurrentUser, goalId.Value, attemptNo.Value);
            if (model == null)
            {
                return HttpNotFound();
            }
            // 2. 回：只回視窗裡面那一塊，由 log.js 放進 <dialog>
            return PartialView("_AttemptDetail", model);
        }

        /// <summary>匯出這個目標：給列印用的報告，內容跟著篩選。</summary>
        public async Task<ActionResult> ExportGoal(int? id, string filter)
        {
            // 1. 收：沒帶目標編號就是 404；篩選文字換成選項
            if (id == null)
            {
                return HttpNotFound();
            }
            LogFilter selected = ToLogFilter(filter);

            // 2. 叫：請 Service 組好整份報告
            LogPageService service = new LogPageService(db);
            LogGoalExportViewModel model = await service.BuildGoalExportAsync(CurrentUser, id.Value, DateTime.UtcNow, selected);  

            // 找不到，或不是本人的
            if (model == null)
            {
                return HttpNotFound();
            }

            // 3. 回：畫面還沒做，先把資料印成文字檢查；之後換成 return View(model);
            return Content(Newtonsoft.Json.JsonConvert.SerializeObject(model, Newtonsoft.Json.Formatting.Indented), "application/json");
        }
        private static LogFilter ToLogFilter(string filter)
        {
            if (filter == "useful")
            {
                return LogFilter.Useful;
            }
            if (filter == "notuseful")
            {
                return LogFilter.NotUseful;
            }
            return LogFilter.All;
        }
    }
}
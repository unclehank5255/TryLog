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

namespace TryLog.Controllers
{
    /// <summary>Log 頁：回顧試過的方法，只能看不能改。</summary>
    public class LogController : AppController
    {
        /// <summary>Log 第一層：統計卡和目標列表。</summary>
        public async Task<ActionResult> Index(string filter)
        {
            // 1. 收：把網址的文字換成篩選選項，沒帶或亂填就是「全部」
            LogFilter selected = LogFilter.All;
            if (filter == "useful")
            {
                selected = LogFilter.Useful;
            }
            if (filter == "notuseful")
            {
                selected = LogFilter.NotUseful;
            }

            // 2. 叫：請 Service 算好整頁的資料
            LogPageService service = new LogPageService(db);
            LogIndexViewModel model = await service.BuildIndexAsync(CurrentUser, DateTime.UtcNow, selected);

            // 3. 回：暫時印出數字檢查，畫面做好後改成 return View(model)
            return Json(model, JsonRequestBehavior.AllowGet);
        }
    }
}
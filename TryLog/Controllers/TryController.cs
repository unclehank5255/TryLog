using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using TryLog.Models;
using TryLog.Service;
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

        [HttpPost]
        public async Task<ActionResult> Create()
        {
            return View();
        }

        [HttpPost]
        public async Task<ActionResult> Evaluate()
        {
            return View();
        }
    }
}
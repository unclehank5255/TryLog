using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Mvc;
using TryLog.Service;
using TryLog.ViewModels.Trends;

namespace TryLog.Controllers
{
    /// <summary>Trends 頁：看一個月的變化。</summary>
    public class TrendsController : AppController
    {
        /// <summary>month 的格式是 2026-11；沒帶、亂填、未來的月份都看這個月。</summary>
        public async Task<ActionResult> Index(string month)
        {
            // 1. 收：把網址的文字換成日期
            DateTime utcNow = DateTime.UtcNow;
            DateTime selected = SelectedMonth(month, utcNow);

            // 2. 叫：請 Service 算好整頁的資料
            TrendsPageService service = new TrendsPageService(db);
            TrendsIndexViewModel model = await service.BuildIndexAsync(CurrentUser, utcNow, selected);

            // 3. 回
            return View(model);
        }

        /// <summary>匯出總覽：給列印用的報告，看哪個月就匯出哪個月。</summary>
        public async Task<ActionResult> Export(string month)
        {
            DateTime utcNow = DateTime.UtcNow;
            TrendsPageService service = new TrendsPageService(db);
            TrendsExportViewModel model = await service.BuildExportAsync(CurrentUser, utcNow, SelectedMonth(month, utcNow));
            return View(model);
        }

        // 沒帶、亂填、未來的月份都回到這個月
        private DateTime SelectedMonth(string month, DateTime utcNow)
        {
            DateTime today = TimeZoneHelper.GetToday(CurrentUser, utcNow);
            DateTime selected;
            bool isValid = DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out selected);
            return isValid && selected <= today ? selected : today;
        }
    }
}
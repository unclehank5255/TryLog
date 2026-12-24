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
using TryLog.ViewModels.Settings;

namespace TryLog.Controllers
{
    /// <summary>
    /// 設定視窗的「通知」：開啟和關閉這台裝置、已開啟的裝置列表、傳送測試通知。
    /// 同一台裝置只能屬於一個人，換人登入時要把前一個人的那筆清掉。
    /// 全部用 POST：Endpoint 等於裝置的通行證，放在網址會留在紀錄裡。
    /// </summary>
    public class PushController : AppController
    {
        /// <summary>列出自己已開啟通知的裝置；endpoint 是這台裝置的，用來標「這台」。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<ActionResult> Devices(string endpoint)
        {
            return DeviceListAsync(endpoint);
        }

        /// <summary>開啟這台裝置的通知；這台原本是別人的，就改成現在這個人的。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Subscribe(PushSubscriptionForm form)
        {
            if (!ModelState.IsValid || !PushService.IsAllowedEndpoint(form.Endpoint) || !PushService.AreKeysValid(form.P256dh, form.Auth))
            {
                return Rejected("這個瀏覽器的通知服務不支援，請換一個瀏覽器");
            }

            try
            {
                await SaveDeviceAsync(form);
            }
            catch (DbUpdateException)
            {
                // 同一台同時送兩次時，後新增的會撞到 Endpoint 唯一索引；那筆已經存在了，重查一次改成更新
                foreach (DbEntityEntry entry in db.ChangeTracker.Entries<PushSubscription>().ToList())
                {
                    entry.State = EntityState.Detached;
                }
                await SaveDeviceAsync(form);
            }
            return await DeviceListAsync(form.Endpoint);
        }

        /// <summary>關閉這台裝置的通知。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Unsubscribe(string endpoint)
        {
            db.PushSubscriptions.RemoveRange(await MyDevices().Where(d => d.Endpoint == endpoint).ToListAsync());
            await db.SaveChangesAsync();
            return await DeviceListAsync(endpoint);
        }

        /// <summary>從列表移除一台裝置；不是自己的當作不存在。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Remove(int id, string endpoint)
        {
            PushSubscription device = await MyDevices().SingleOrDefaultAsync(d => d.Id == id);
            if (device == null)
            {
                return HttpNotFound();
            }

            db.PushSubscriptions.Remove(device);
            await db.SaveChangesAsync();
            return await DeviceListAsync(endpoint);
        }

        /// <summary>登入後檢查這台的訂閱是不是自己的；是別人留下的就刪掉，通知才不會再跳出來。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> CheckDevice(string endpoint)
        {
            PushSubscription device = await db.PushSubscriptions.SingleOrDefaultAsync(d => d.Endpoint == endpoint);
            bool isMine = device != null && device.UserId == CurrentUser.Id;
            if (device != null && !isMine)
            {
                // 只有這台瀏覽器知道自己的 Endpoint，送得出來就代表人在這台裝置前
                db.PushSubscriptions.Remove(device);
                await db.SaveChangesAsync();
            }
            return Json(new { isMine });
        }

        /// <summary>傳一則測試通知到這台裝置。</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SendTest(string endpoint)
        {
            PushSubscription device = await MyDevices().SingleOrDefaultAsync(d => d.Endpoint == endpoint);
            if (device == null)
            {
                return Rejected("這台裝置的通知已經失效，請重新開啟", HttpStatusCode.Gone);
            }

            string reason = TestPushLimiter.TryUse(CurrentUser.Id, DateTime.UtcNow);
            if (reason != null)
            {
                return Rejected(reason);
            }

            PushResult result = await new PushService().SendAsync(device, "TryLog 測試通知", "收到這則，代表這台裝置的通知正常");
            if (result == PushResult.Gone)
            {
                db.PushSubscriptions.Remove(device);
                await db.SaveChangesAsync();
                return Rejected("這台裝置的通知已經失效，請重新開啟", HttpStatusCode.Gone);
            }
            return result == PushResult.Sent
                ? new HttpStatusCodeResult(HttpStatusCode.NoContent)
                : Rejected("沒有傳出去，請稍後再試");
        }

        private IQueryable<PushSubscription> MyDevices()
        {
            return db.PushSubscriptions.Where(d => d.UserId == CurrentUser.Id);
        }

        private async Task SaveDeviceAsync(PushSubscriptionForm form)
        {
            // 不限自己的：這台可能是別人開的，改成現在這個人的，前一個人就收不到了
            PushSubscription device = await db.PushSubscriptions.SingleOrDefaultAsync(d => d.Endpoint == form.Endpoint);
            if (device == null)
            {
                device = db.PushSubscriptions.Add(new PushSubscription { Endpoint = form.Endpoint });
            }

            device.User = CurrentUser;
            device.UserId = CurrentUser.Id;
            device.P256dh = form.P256dh;
            device.Auth = form.Auth;
            device.DeviceName = PushService.DeviceNameOf(Request.UserAgent);
            device.CreatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        private async Task<ActionResult> DeviceListAsync(string endpoint)
        {
            DateTime utcNow = DateTime.UtcNow;
            List<PushSubscription> devices = await MyDevices().AsNoTracking().ToListAsync();
            ViewBag.Today = TimeZoneHelper.GetToday(CurrentUser, utcNow);
            return PartialView("_PushDevices", devices
                .OrderByDescending(d => d.Endpoint == endpoint)
                .ThenByDescending(d => d.CreatedAt)
                .Select(d => new PushDeviceViewModel
                {
                    Id = d.Id,
                    Name = d.DeviceName,
                    CreatedOn = TimeZoneHelper.GetLocalNow(CurrentUser, d.CreatedAt).Date,
                    IsCurrent = d.Endpoint == endpoint
                })
                .ToList());
        }

        private ActionResult Rejected(string message, HttpStatusCode status = HttpStatusCode.BadRequest)
        {
            Response.StatusCode = (int)status;
            // 不設的話，IIS 會換成它自己的錯誤頁，前端就拿不到訊息
            Response.TrySkipIisCustomErrors = true;
            return Content(message, "text/plain");
        }
    }
}

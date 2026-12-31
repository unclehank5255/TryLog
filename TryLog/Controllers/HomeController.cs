using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace TryLog.Controllers
{
    public class HomeController : Controller
    {
        /// <summary>首頁：已登入到 Goal 頁，沒登入到註冊頁。</summary>
        [AllowAnonymous]
        public ActionResult Index()
        {
            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Index", "Goal");
            }
            return RedirectToAction("Register", "Account");
        }

        /// <summary>關於頁：沒登入也能看。</summary>
        [AllowAnonymous]
        public ActionResult About()
        {
            return View();
        }

        /// <summary>擺爛獸的介紹頁：沒登入也能看。</summary>
        [AllowAnonymous]
        public ActionResult Monster()
        {
            return View();
        }

    }
}
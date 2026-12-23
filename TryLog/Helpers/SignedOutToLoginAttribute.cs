using System.Web.Mvc;

namespace TryLog
{
    /// <summary>
    /// 登出時登入已經失效，就直接回登入頁，不顯示錯誤頁。
    /// 防偽權杖綁著使用者，別台裝置改密碼後，這台畫面上的舊權杖就對不上了。
    /// </summary>
    public class SignedOutToLoginAttribute : FilterAttribute, IExceptionFilter
    {
        /// <summary>只處理「防偽驗證失敗而且已經沒有登入」；還登入著的照樣擋下。</summary>
        public void OnException(ExceptionContext filterContext)
        {
            if (filterContext.ExceptionHandled
                || !(filterContext.Exception is HttpAntiForgeryException)
                || filterContext.HttpContext.User.Identity.IsAuthenticated)
            {
                return;
            }

            filterContext.ExceptionHandled = true;
            filterContext.Result = new RedirectResult(new UrlHelper(filterContext.RequestContext).Action("Login", "Account"));
        }
    }
}

using System.Web;
using System.Web.Mvc;

namespace TryLog
{
    public class FilterConfig
    {
        public static void RegisterGlobalFilters(GlobalFilterCollection filters)
        {
            // 不加 HandleErrorAttribute：它會先把例外處理掉，Application_Error 就記不到
            filters.Add(new RequireHttpsAttribute());
            filters.Add(new AuthorizeAttribute());
        }
    }
}

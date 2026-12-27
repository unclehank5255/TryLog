using System;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Text;
using System.Web;

namespace TryLog
{
    /// <summary>
    /// 把沒處理到的例外寫進錯誤紀錄（Trace）。
    /// 不直接寫 ex.ToString()，因為有些例外的訊息會帶出使用者輸入的密碼、權杖或 Email。
    /// </summary>
    public static class ErrorLog
    {
        /// <summary>記下例外和網址路徑；網址參數和表單內容都不記。</summary>
        public static void Write(Exception error, HttpRequest request)
        {
            Write(error, request.HttpMethod + " " + request.Url.AbsolutePath);
        }

        /// <summary>記下例外和發生的地方；背景工作沒有網址，用這個。</summary>
        public static void Write(Exception error, string source)
        {
            var text = new StringBuilder(source);
            for (Exception ex = error; ex != null; ex = ex.InnerException)
            {
                text.AppendLine().Append(ex.GetType().FullName).Append("：").Append(SafeMessage(ex));
                text.AppendLine().Append(ex.StackTrace);
            }
            // 用 {0} 帶入，內容裡有大括號才不會被當成格式
            Trace.TraceError("{0}", text);
        }

        private static string SafeMessage(Exception ex)
        {
            if (ex is HttpRequestValidationException)
            {
                return "輸入含有不允許的字元（內容不記）";
            }
            // 資料重複時，訊息會寫出重複的值，例如 Email；用編號就查得到原因
            var sql = ex as SqlException;
            return sql == null ? ex.Message : "SQL 錯誤編號 " + sql.Number;
        }
    }
}

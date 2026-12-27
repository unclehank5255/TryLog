using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;

namespace TryLog.ViewModels.Settings
{
    /// <summary>
    /// 設定視窗改顯示名稱時送出的資料。
    /// 獨立一個類別，才能只對這個欄位放行 &lt; 這類字元。
    /// </summary>
    public class UserNameForm
    {
        // 不放行的話，名稱含 <b 之類的字會變成錯誤頁；顯示時由 Razor 編碼
        [AllowHtml]
        [Required(ErrorMessage = "請輸入顯示名稱")]
        [StringLength(20, ErrorMessage = "顯示名稱最多 20 個字")]
        public string UserName { get; set; }
    }
}

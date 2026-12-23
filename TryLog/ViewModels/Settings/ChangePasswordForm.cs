using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;

namespace TryLog.ViewModels.Settings
{
    /// <summary>
    /// 設定視窗修改密碼時送出的資料。
    /// 三個欄位都放行 &lt; 這類字元：被 ASP.NET 擋下來的話，錯誤紀錄會寫出使用者輸入的密碼。
    /// </summary>
    public class ChangePasswordForm
    {
        [AllowHtml]
        [Required(ErrorMessage = "請輸入目前的密碼")]
        public string CurrentPassword { get; set; }

        [AllowHtml]
        [Required(ErrorMessage = "請輸入新密碼")]
        [PasswordRule(ErrorMessage = "新密碼至少要 {2} 個字")]
        public string NewPassword { get; set; }

        [AllowHtml]
        [Required(ErrorMessage = "請再輸入一次新密碼")]
        [System.ComponentModel.DataAnnotations.Compare("NewPassword", ErrorMessage = "兩次輸入的新密碼不一樣")]
        public string ConfirmPassword { get; set; }
    }
}

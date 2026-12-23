using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;

namespace TryLog.ViewModels.Account
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "請輸入 Email")]
        [EmailAddress(ErrorMessage = "Email 格式不正確")]
        [StringLength(254)]
        public string Email { get; set; }

        // 不放行的話，密碼含 <a 之類的字會變成錯誤頁，錯誤紀錄還會寫出密碼
        [AllowHtml]
        [Required(ErrorMessage = "請輸入密碼")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        public bool RememberMe { get; set; }

        public string ReturnUrl { get; set; }
    }
}

using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;

namespace TryLog.ViewModels.Account
{
    public class RegisterViewModel
    {
        [Required(ErrorMessage = "請輸入使用者名稱")]
        [StringLength(20, ErrorMessage = "使用者名稱最多 20 個字")]
        public string UserName { get; set; }

        [Required(ErrorMessage = "請輸入 Email")]
        [EmailAddress(ErrorMessage = "Email 格式不正確")]
        [StringLength(254, ErrorMessage = "Email 太長了")]
        public string Email { get; set; }

        // 不放行的話，密碼含 <a 之類的字會變成錯誤頁，錯誤紀錄還會寫出密碼
        [AllowHtml]
        [Required(ErrorMessage = "請輸入密碼")]
        [PasswordRule]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Range(typeof(bool), "true", "true", ErrorMessage = "請先閱讀並同意服務條款與隱私權政策")]
        public bool Agree { get; set; }

        [StringLength(64)]
        public string TimeZone { get; set; }
    }
}

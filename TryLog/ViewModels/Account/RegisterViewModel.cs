using System.ComponentModel.DataAnnotations;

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

        [Required(ErrorMessage = "請輸入密碼")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "密碼至少 8 個字元")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Range(typeof(bool), "true", "true", ErrorMessage = "請先閱讀並同意服務條款與隱私權政策")]
        public bool Agree { get; set; }

        [StringLength(64)]
        public string TimeZone { get; set; }
    }
}

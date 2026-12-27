using System.ComponentModel.DataAnnotations;

namespace TryLog.ViewModels.Account
{
    /// <summary>
    /// 忘記密碼頁的表單：只收 Email。
    /// </summary>
    public class ForgotPasswordViewModel
    {
        [Required(ErrorMessage = "請輸入 Email")]
        [EmailAddress(ErrorMessage = "Email 格式不正確")]
        [StringLength(254, ErrorMessage = "Email 太長了")]
        public string Email { get; set; }
    }
}

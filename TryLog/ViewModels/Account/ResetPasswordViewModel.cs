using System.ComponentModel.DataAnnotations;

namespace TryLog.ViewModels.Account
{
    /// <summary>
    /// 設定新密碼頁的表單。
    /// Uid 和 Token 從信裡的連結帶進來，送出時後端會再驗一次，不信任表單上的值。
    /// </summary>
    public class ResetPasswordViewModel
    {
        public int Uid { get; set; }

        public string Token { get; set; }

        [Required(ErrorMessage = "請輸入新密碼")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "密碼至少 8 個字元")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; }

        [Required(ErrorMessage = "請再輸入一次新密碼")]
        [Compare("NewPassword", ErrorMessage = "兩次輸入的密碼不一樣")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; }
    }
}

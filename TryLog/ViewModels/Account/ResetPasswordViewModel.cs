using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;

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

        // 不放行的話，密碼含 <a 之類的字會變成錯誤頁，錯誤紀錄還會寫出密碼
        [AllowHtml]
        [Required(ErrorMessage = "請輸入新密碼")]
        [PasswordRule]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; }

        [AllowHtml]
        [Required(ErrorMessage = "請再輸入一次新密碼")]
        [System.ComponentModel.DataAnnotations.Compare("NewPassword", ErrorMessage = "兩次輸入的密碼不一樣")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; }
    }
}

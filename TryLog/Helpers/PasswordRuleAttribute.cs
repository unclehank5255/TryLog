using System.ComponentModel.DataAnnotations;

namespace TryLog
{
    /// <summary>
    /// 新密碼的規則：8～100 個字。註冊、重設密碼、修改密碼都用這一份。
    /// 各寫各的話，改了一個忘了另一個，就會有地方設得進比較弱的密碼。
    /// </summary>
    public class PasswordRuleAttribute : StringLengthAttribute
    {
        /// <summary>設定長度和預設的錯誤訊息；訊息裡的 {2} 會換成最少字數。</summary>
        public PasswordRuleAttribute() : base(100)
        {
            MinimumLength = 8;
            ErrorMessage = "密碼至少 {2} 個字元";
        }
    }
}

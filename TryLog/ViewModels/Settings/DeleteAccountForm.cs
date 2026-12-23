using System.Web.Mvc;

namespace TryLog.ViewModels.Settings
{
    /// <summary>
    /// 刪除帳號時送出的確認內容：有密碼的帳號填密碼，只用 Google 登入的填自己的 Email。
    /// 要填哪一種由後端看帳號決定，不讓送來的資料自己選。
    /// </summary>
    public class DeleteAccountForm
    {
        // 不放行的話，密碼含 <a 之類的字會變成錯誤頁，錯誤紀錄還會寫出密碼
        [AllowHtml]
        public string Confirmation { get; set; }
    }
}

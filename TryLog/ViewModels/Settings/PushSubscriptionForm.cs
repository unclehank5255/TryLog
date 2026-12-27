using System.ComponentModel.DataAnnotations;

namespace TryLog.ViewModels.Settings
{
    /// <summary>
    /// 開啟通知時，瀏覽器產生的訂閱資料：要送去的網址和加密用的兩把金鑰。
    /// 長度跟資料表一樣，太長的先擋下來，不要等存檔才出錯。
    /// </summary>
    public class PushSubscriptionForm
    {
        [Required]
        [StringLength(500)]
        public string Endpoint { get; set; }

        [Required]
        [StringLength(100)]
        public string P256dh { get; set; }

        [Required]
        [StringLength(50)]
        public string Auth { get; set; }
    }
}

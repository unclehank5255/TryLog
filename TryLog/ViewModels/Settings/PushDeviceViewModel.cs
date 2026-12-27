using System;

namespace TryLog.ViewModels.Settings
{
    /// <summary>
    /// 「已開啟通知的裝置」列表的一列。
    /// 不放 Endpoint：拿到它就能操作那台裝置的訂閱。
    /// </summary>
    public class PushDeviceViewModel
    {
        public int Id { get; set; }

        /// <summary>瀏覽器和系統，例如「Chrome・Windows」。</summary>
        public string Name { get; set; }

        /// <summary>開啟那天（使用者時區）。</summary>
        public DateTime CreatedOn { get; set; }

        /// <summary>是不是正在用的這台。</summary>
        public bool IsCurrent { get; set; }
    }
}

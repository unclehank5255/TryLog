using System.Collections.Generic;

namespace TryLog.ViewModels
{
    /// <summary>
    /// 畫一隻擺爛獸要的資料，給 _Monster 用。
    /// 台詞由各頁給，因為同一個表情在不同頁說的話不一樣。
    /// </summary>
    public class MonsterViewModel
    {
        private const int SmallWidth = 40;

        public MonsterFace Face { get; set; }
        public int Width { get; set; }
        public bool IsFullBody { get; set; }    // 連手腳一起畫；平常只露出上半身
        public List<string> Lines { get; set; } = new List<string>();    // 空的就不說話（徽章、法官）

        /// <summary>小到看不清楚細節，要拿掉頭毛和嘴巴。</summary>
        public bool IsSmall
        {
            get { return Width <= SmallWidth; }
        }

        /// <summary>有第二句可以換，才做成可以戳的按鈕。</summary>
        public bool CanPoke
        {
            get { return Lines.Count > 1; }
        }
    }
}

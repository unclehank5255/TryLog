namespace TryLog.ViewModels
{
    /// <summary>
    /// 畫一個方法圓環要的資料，給 _Ring 用。
    /// 走到哪、接不接起來由狀態決定，各頁不用自己畫。
    /// </summary>
    public class RingViewModel
    {
        public AttemptStatus Status { get; set; }
        public int Percent { get; set; }           // 在試才用：天數過了百分之幾
        public int Width { get; set; }
        public MonsterFace? Face { get; set; }     // 圓環裡的擺爛獸；清單的小圓環沒有
    }
}

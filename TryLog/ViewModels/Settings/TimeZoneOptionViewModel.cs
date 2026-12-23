namespace TryLog.ViewModels.Settings
{
    /// <summary>
    /// 設定視窗時區選單的一個選項。
    /// 時差每次打開時重算，因為有夏令時間的地方一年會變兩次。
    /// </summary>
    public class TimeZoneOptionViewModel
    {
        public string Id { get; set; }
        public string Name { get; set; }
    }
}

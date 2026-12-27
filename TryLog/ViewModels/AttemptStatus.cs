namespace TryLog.ViewModels
{
    /// <summary>
    /// 一個目標目前的方法狀態，Goal、Try、Trends 共用。
    /// 不存資料庫，由 Attempt 的日期和評估結果算出來，才不會跟資料不一致。
    /// </summary>
    public enum AttemptStatus
    {
        NotStarted,
        InProgress,
        Pending,
        Adopted,
        Paused
    }
}

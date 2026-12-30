namespace TryLog.ViewModels.Trys
{
    /// <summary>
    /// 評估完接下來要做什麼（只用在表單，不存資料庫）。
    /// 「沒用」不能選繼續用，由 TryController.Evaluate 擋。
    /// </summary>
    public enum EvaluateNextStep
    {
        KeepUsing,
        Stop,
        TryNew
    }
}

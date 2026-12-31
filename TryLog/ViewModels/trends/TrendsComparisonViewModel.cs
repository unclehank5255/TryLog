namespace TryLog.ViewModels.Trends
{
    /// <summary>「實驗有沒有幫助」翻頁時的一組比較。</summary>
    public class TrendsComparisonViewModel
    {
        public TrendsExperimentAttemptViewModel Attempt { get; set; }
        public TrendsExperimentAttemptViewModel Previous { get; set; }    // 上一個方法；null 是跟沒有方法時比，或這組是停用後
        public bool IsStopped { get; set; }                               // 停用後的日子，跟 Attempt 自己比
    }
}

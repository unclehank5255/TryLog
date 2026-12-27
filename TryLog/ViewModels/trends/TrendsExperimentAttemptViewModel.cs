namespace TryLog.ViewModels.Trends
{
    /// <summary>「實驗有沒有幫助」裡的一個方法。算不出成功率的方法不會列進來。</summary>
    public class TrendsExperimentAttemptViewModel
    {
        public string AttemptContent { get; set; }
        public int Percent { get; set; }
        public int DayCount { get; set; }           // 用幾天算的；進行中只算到昨天
        public AttemptStatus Status { get; set; }   // 進行中、待評估的長條用斜線
        public bool IsEarlyEvaluated { get; set; }  // 提前評估，數字旁標「參考就好」
    }
}

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// Goal 橫幅現在要畫哪一種。
    /// 前五種是新使用者的三步引導，評估過第一個方法的隔天起就一直是 Daily。
    /// </summary>
    public enum GoalHeroStage
    {
        SetGoal,      // 第 1 步：還沒有目標
        AddMethod,    // 第 2 步：有目標，沒試過方法
        Trying,       // 第 3 步：方法還在試
        Evaluate,     // 第 3 步：試完了，等評估
        Completed,    // 剛評估完第一個方法，只有那一天
        Daily
    }
}

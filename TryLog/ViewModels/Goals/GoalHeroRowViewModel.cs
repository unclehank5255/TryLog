using TryLog.Models;

namespace TryLog.ViewModels.Goals
{
    /// <summary>
    /// 橫幅右邊的一列：今天還沒記的目標，按「＋」就記成做到。
    /// 剛記好的那一列會留著（Status 有值），再按一次才能改。
    /// </summary>
    public class GoalHeroRowViewModel
    {
        public int GoalId { get; set; }
        public string GoalName { get; set; }
        public CheckInStatus? Status { get; set; }
    }
}

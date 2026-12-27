using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TryLog.ViewModels.Logs
{
    /// <summary>第一層方法的狀態。</summary>
    public enum LogRecentAttemptState
    {
        Useful,      // ✓
        NotUseful,   // ×
        Current,     // 現在試：…
        Pending      // …・待評估
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TryLog.ViewModels.Logs
{
    /// <summary>Log 的篩選，第一層和第二層各自獨立。</summary>
    public enum LogFilter
    {
        All,        // 全部方法
        Useful,     // 只列 ✓
        NotUseful   // 只列 ×
    }
}
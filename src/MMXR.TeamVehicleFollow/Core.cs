using System;
using BepInEx.Logging;

namespace MMXR.TeamVehicleFollow
{
    /// <summary>本插件唯一的日志出口。关键事件同时写日志文件与 F6 回看缓存。</summary>
    internal static class Core
    {
        internal static ManualLogSource Log;

        internal static void Event(string msg)
        {
            if (Log != null)
            {
                Log.LogInfo(msg);
            }
            MMXR.Shared.MxDiag.Log(msg);
        }
    }
}

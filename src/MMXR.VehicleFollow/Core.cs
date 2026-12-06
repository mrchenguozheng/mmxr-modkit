using System;
using BepInEx.Logging;

namespace MMXR.VehicleFollow
{
    /// <summary>本插件唯一的日志出口。关键事件同时写日志文件与 Ctrl+F8 回看缓存。</summary>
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

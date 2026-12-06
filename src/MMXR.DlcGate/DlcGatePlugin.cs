using System;
using BepInEx;
using HarmonyLib;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.DlcGate
{
    /// <summary>
    /// 拆掉 DLC 的存档闸门：SaveDataHeader.CheckDLC 一律放行，
    /// 免得 DLC 下架/退款/家庭共享失效之后，自己打了几百小时的档被标成不可用。
    /// 只动返回值，不伪造 Aoc.IsHave，不影响 DLC 内容本身的可用性判断。
    /// </summary>
    [BepInPlugin(MxId.DlcGate, "MMXR DLC 闸门", MxVersion.Value)]
    public class DlcGatePlugin : BaseUnityPlugin
    {
        private Harmony _harmony;

        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();

        private void Awake()
        {
            MxDeps.RequireShared("MMXR DLC 闸门", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.DlcGate, "MMXR DLC 闸门", Info.Metadata.Version.ToString(),
                "放行声明过 DLC 的存档，授权失效不锁档");

            Core.Log = Logger;
            if (Core.Log == null)
            {
                Core.Log = BepInEx.Logging.Logger.CreateLogSource("MMXR DLC 闸门");
            }

            // 纯放行补丁：没有开关、没有可感知差异，不登记到插件中心一览
            _harmony = new Harmony(MxId.DlcGate);
            PatchClasses();
            Core.Log.LogInfo("MMXR DLC 闸门 版本 " + Info.Metadata.Version + " 已加载");
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
        }

        private void PatchClasses()
        {
            // 挂载、账本、失败重试全交给 Shared，插件里不留第二份「扫类型 + 试挂 + 轮询」循环。
            MxPatches.PatchAll(_harmony, typeof(DlcGatePlugin).Assembly, "DLC", PendingPatches);
        }
    }
}

using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Mm24f.Character;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.AggroRange
{
    /// <summary>
    /// 警戒的两件事合在一个插件里：
    ///   1. 视距缩放（AggroRange）：主角越强、双方威胁差越大，小怪看见你的距离越短；
    ///      参数热读 mmxr-aggro.json。
    ///   2. 警戒抑制（NoAggroMode）：Ctrl+F10 抑制敌人警戒，只站岗不追不打。
    ///      纯开发期工具，只在 MMXR_DEVTOOLS 构建（deploy.ps1 -Dev）里存在，正式包没有。
    /// 前者原属 MMXR.Vehicle，后者原属 MMXR.Battle；两者改的都是敌人 AI，所以并到一处。
    /// </summary>
    [BepInPlugin(MxId.AggroRange, "MMXR 警戒", MxVersion.Value)]
    public class AggroRangePlugin : BaseUnityPlugin
    {
        private Harmony _harmony;

        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 警戒", Config);
            MxDeps.RequireShared("MMXR 警戒", MxDeps.MinApiVersion);
            string provided = "警戒视距按等级与威胁缩放";
#if MMXR_DEVTOOLS
            provided += "；Ctrl+F10 抑制警戒（开发期）";
#endif
            MxDeps.Provide(MxId.AggroRange, "MMXR 警戒", Info.Metadata.Version.ToString(), provided);

            Core.Log = Logger;
            if (Core.Log == null)
            {
                Core.Log = BepInEx.Logging.Logger.CreateLogSource("MMXR 警戒");
            }

#if MMXR_DEVTOOLS
            MxHotkey.Register("MMXR 警戒", "aggro.freeze", "警戒抑制", KeyCode.F10, true,
                "敌人只站岗，不追不打（开发期）", 50);
            // 介入层：战斗里要能随手按，不必先开 F1 面板
            MxHotkey.SetAlways("aggro.freeze", true);
            MxHotkey.SetState("aggro.freeze", NoAggroMode.Enabled);
#endif

            _harmony = new Harmony(MxId.AggroRange);
#if MMXR_DEVTOOLS
            try
            {
                MethodInfo caution = AccessTools.Method(typeof(EnemyAiController), "UpdateCausionLevel");
                MethodInfo prefix = typeof(NoAggroMode).GetMethod("CautionPrefix",
                    BindingFlags.NonPublic | BindingFlags.Static);
                if (caution != null && prefix != null)
                {
                    _harmony.Patch(caution, prefix: new HarmonyMethod(prefix));
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("敌人警戒补丁未挂上: " + e.Message);
            }
#endif

            PatchClasses();
            Core.Log.LogInfo("MMXR 警戒 版本 " + Info.Metadata.Version + " 已加载");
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
            // 挂载、账本、失败重试全交给 Shared：插件里不再有第二份「扫类型 + 试挂 + 3 秒轮询」循环。
            MxPatches.PatchAll(_harmony, typeof(AggroRangePlugin).Assembly, "AGGRO", PendingPatches);
        }

        private void Update()
        {
            AggroTuning.Tick();

#if MMXR_DEVTOOLS
            if (!MxHotkey.Pressed("aggro.freeze"))
            {
                return;
            }

            NoAggroMode.Enabled = !NoAggroMode.Enabled;
            MxHotkey.SetState("aggro.freeze", NoAggroMode.Enabled);
            string msg = "敌人警戒抑制 " + (NoAggroMode.Enabled
                ? "已开启：敌人只站岗，不追不打"
                : "已关闭：恢复原版");
            Core.Log.LogInfo(msg);
            MxDiag.Log(msg);
#endif
        }

#if MMXR_DEVTOOLS
        private void LateUpdate()
        {
            if (NoAggroMode.Enabled)
            {
                NoAggroMode.Tick();
            }
        }
#endif
    }
}

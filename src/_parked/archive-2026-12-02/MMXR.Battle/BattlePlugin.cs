using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using MMXR.Shared;
using Mm24f.Character;
using UnityEngine;

namespace MMXR.Battle
{
    /// <summary>
    /// 战斗/敌人侧的调试开关。从 MMXR.Vehicle 里独立出来：
    /// 「警戒抑制」是改 EnemyAiController 的行为，跟队友战车跟随没有关系，
    /// 一直挂在 Vehicle 下面只是因为它最早是在调战车时顺手写的。
    /// </summary>
    [BepInPlugin(MxId.Battle, "MMXR 警戒抑制", "1.18.17")]
    public class BattlePlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private Harmony _harmony;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 警戒抑制", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Battle, "MMXR 警戒抑制", Info.Metadata.Version.ToString(), "敌人警戒值冻结，方便潜行与测试");
            Log = Logger;
            if (Log == null)
            {
                Log = BepInEx.Logging.Logger.CreateLogSource("MMXR 警戒抑制");
            }

            MxHotkey.Register("MMXR 警戒抑制", "noaggro.freeze", "警戒抑制", KeyCode.F8, false,
                "敌人只站岗，不追不打（调试用）");
            MxHotkey.SetState("noaggro.freeze", NoAggroMode.Enabled);

            _harmony = new Harmony(MxId.Battle);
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
                Log.LogWarning("敌人警戒补丁未挂上: " + e.Message);
            }

            Log.LogInfo("MMXR 警戒抑制 版本 " + Info.Metadata.Version + " 已加载");
        }

        private void Update()
        {
            if (!MxHotkey.Pressed("noaggro.freeze"))
            {
                return;
            }

            NoAggroMode.Enabled = !NoAggroMode.Enabled;
            MxHotkey.SetState("noaggro.freeze", NoAggroMode.Enabled);
            string msg = "敌人警戒抑制 " + (NoAggroMode.Enabled
                ? "已开启：敌人只站岗，不追不打"
                : "已关闭：恢复原版");
            Log.LogInfo(msg);
            MxDiag.Log(msg);
        }

        private void LateUpdate()
        {
            if (NoAggroMode.Enabled)
            {
                NoAggroMode.Tick();
            }
        }
    }
}

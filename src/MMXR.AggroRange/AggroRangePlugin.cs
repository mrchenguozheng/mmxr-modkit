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
    ///   2. 警戒抑制（NoAggroMode）：F8 冻结敌人警戒值，只站岗不追不打，调试/潜行用。
    /// 前者原属 MMXR.Vehicle，后者原属 MMXR.Battle；两者改的都是敌人 AI，所以并到一处。
    /// </summary>
    [BepInPlugin(MxId.AggroRange, "MMXR 警戒", "1.20.102")]
    public class AggroRangePlugin : BaseUnityPlugin
    {
        private Harmony _harmony;

        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();
        private float _nextPatchRetry;

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 警戒", Config);
            MxDeps.RequireShared("MMXR 警戒", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.AggroRange, "MMXR 警戒", Info.Metadata.Version.ToString(),
                "警戒视距按等级与威胁缩放；F8 冻结警戒值");

            Core.Log = Logger;
            if (Core.Log == null)
            {
                Core.Log = BepInEx.Logging.Logger.CreateLogSource("MMXR 警戒");
            }

            MxHotkey.Register("MMXR 警戒", "aggro.freeze", "警戒抑制", KeyCode.F10, false,
                "敌人只站岗，不追不打（调试用）", 50);
            // 介入层：战斗里要能随手按，不必先开 F1 面板
            MxHotkey.SetAlways("aggro.freeze", true);
            MxHotkey.SetState("aggro.freeze", NoAggroMode.Enabled);

            _harmony = new Harmony(MxId.AggroRange);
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
            PendingPatches.Clear();
            Type[] all = typeof(AggroRangePlugin).Assembly.GetTypes();
            int ok = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Type ty = all[i];
                if (ty == null || !ty.IsClass)
                {
                    continue;
                }
                bool marked;
                try
                {
                    marked = ty.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0;
                }
                catch (Exception)
                {
                    marked = false;
                }
                if (!marked)
                {
                    continue;
                }
                try
                {
                    _harmony.CreateClassProcessor(ty).Patch();
                    ok++;
                }
                catch (Exception e)
                {
                    PendingPatches.Add(ty);
                    Exception inner = e.InnerException ?? e;
                    Core.Log.LogWarning("补丁暂挂 " + ty.Name + ": " + inner.GetType().Name + " " + inner.Message);
                }
            }
            Core.Log.LogInfo("补丁挂载完成 ok=" + ok + " 暂挂=" + PendingPatches.Count);
        }

        private void Update()
        {
            AggroTuning.Tick();

            if (PendingPatches.Count > 0 && Time.unscaledTime >= _nextPatchRetry)
            {
                _nextPatchRetry = Time.unscaledTime + 3f;
                for (int i = PendingPatches.Count - 1; i >= 0; i--)
                {
                    Type ty = PendingPatches[i];
                    try
                    {
                        _harmony.CreateClassProcessor(ty).Patch();
                        PendingPatches.RemoveAt(i);
                        Core.Log.LogInfo("补丁补挂成功 " + ty.Name);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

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

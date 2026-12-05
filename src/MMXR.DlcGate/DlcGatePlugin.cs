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
    [BepInPlugin(MxId.DlcGate, "MMXR DLC 闸门", "1.20.104")]
    public class DlcGatePlugin : BaseUnityPlugin
    {
        private Harmony _harmony;

        internal static readonly System.Collections.Generic.List<Type> PendingPatches =
            new System.Collections.Generic.List<Type>();
        private float _nextPatchRetry;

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
            PendingPatches.Clear();
            Type[] all = typeof(DlcGatePlugin).Assembly.GetTypes();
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
            if (PendingPatches.Count == 0 || Time.unscaledTime < _nextPatchRetry)
            {
                return;
            }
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
    }
}

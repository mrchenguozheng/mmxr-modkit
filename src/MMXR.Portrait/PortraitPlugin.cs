using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using MMXR.Shared;

namespace MMXR.Portrait
{
    /// <summary>
    /// 立绘插件，只干一件事：
    ///   把原版那个"换哪套画"的变量（SaveData 的 _config_visualFlag）在新档出厂时置成织田non。
    ///   不拦截命名逻辑，游戏内视觉模式设置项照旧存在、也能改；老存档一概不碰。
    /// 套件替换（portraits 目录 + skin.ini 的贴图覆盖）已从本插件剥离，代码与工具归档在
    /// src\_parked\portrait-replace\，等重新排期后再接回来。不动任何 bundle，删 dll 即恢复。
    /// </summary>
    [BepInPlugin(MxId.Portrait, "MMXR 立绘", "1.21.4")]
    public class PortraitPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        /// <summary>启动期挂载失败、等待重试的补丁类（正常应为空）。</summary>
        internal static readonly System.Collections.Generic.List<Type> Pending =
            new System.Collections.Generic.List<Type>();
        internal static ConfigEntry<bool> ForceOdanon;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 立绘", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Portrait, "MMXR 立绘", Info.Metadata.Version.ToString(), "新档默认织田non 画风");
            MxHotkey.RegisterPassive("MMXR 立绘", "portrait.passive", "立绘", "MMXR 立绘 被动生效，无按键");
            ForceOdanon = Config.Bind("立绘", "ForceOdanon", true,
                "true = 把视觉模式变量置成织田non 版（_config_visualFlag=true）。false = 不动它，交给游戏内设置。");

            Harmony = new Harmony(MxId.Portrait);
            // NewGame 在"新游戏"按下那一刻就调用，早于进图，所以必须启动期挂，不能推迟。
            MxPatches.PatchAll(Harmony, typeof(PortraitPlugin).Assembly, "PORTRAIT", Pending);
            MxLog.I("立绘 已登记 新档=织田non(" + ForceOdanon.Value + ") 补丁=启动期挂载"
                    + (Pending.Count > 0 ? "，待重试 " + Pending.Count + " 条" : ""));
        }

        private void Update()
        {
            // 启动期挂载失败（类型被延迟加载之类）时，每秒再试一次，别让功能静默失效。
            if (Pending.Count > 0)
            {
                MxPatches.Retry(Harmony, "PORTRAIT", Pending);
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (Harmony != null)
                {
                    Harmony.UnpatchSelf();
                }
            }
            catch (Exception)
            {
            }
        }
    }
}

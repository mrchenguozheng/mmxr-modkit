using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using MMXR.Shared;

namespace MMXR.Portrait
{
    /// <summary>
    /// 立绘插件，两件事：
    ///   ① 视觉模式：把原版那个"换哪套画"的变量按配置置成织田non（不拦截命名逻辑，设置项照旧存在）。
    ///   ② 套件替换：portraits 目录里的 skin.ini 指定一个子文件夹，用里面的图按名字替换当前那套立绘，
    ///      名字对不上或套件缺失就回退原版。
    /// 不动任何 bundle，删 dll 即恢复。
    /// </summary>
    [BepInPlugin(MxId.Portrait, "MMXR 立绘", "1.20.122")]
    public class PortraitPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        /// <summary>进图后挂补丁时，挂失败的类排在这里（本插件只有两条，正常不会失败）。</summary>
        internal static readonly System.Collections.Generic.List<Type> Pending =
            new System.Collections.Generic.List<Type>();
        internal static ConfigEntry<bool> ForceOdanon;
        internal static ConfigEntry<string> OverrideDir;
        internal static ConfigEntry<string> SkinFile;
        internal static ConfigEntry<bool> LogEach;

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 立绘", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Portrait, "MMXR 立绘", Info.Metadata.Version.ToString(), "立绘套装切换与贴图替换");
            MxHotkey.RegisterPassive("MMXR 立绘", "portrait.passive", "立绘", "MMXR 立绘 被动生效，无按键");
            ForceOdanon = Config.Bind("立绘", "ForceOdanon", true,
                "true = 把视觉模式变量置成织田non 版（_config_visualFlag=true）。false = 不动它，交给游戏内设置和套件。");
            OverrideDir = Config.Bind("立绘", "OverrideDir",
                Path.Combine(Paths.BepInExRootPath, "portraits"),
                "套件根目录。里面放 skin.ini，skin.ini 指向的子文件夹里放图。");
            SkinFile = Config.Bind("替换", "SkinFile", "skin.ini",
                "套件设置文件名（相对 OverrideDir）。内容形如 skin = odanon_hd；留空则用原版。");
            LogEach = Config.Bind("替换", "LogEach", true, "每张被替换的图打一行日志（查名字时方便）。");

            try
            {
                Directory.CreateDirectory(OverrideDir.Value);
            }
            catch (Exception e)
            {
                MxLog.W("立绘 目录创建失败 " + e.Message);
            }

            PortraitSkin.Root = OverrideDir.Value;
            PortraitSkin.SettingsName = SkinFile.Value;
            // 只扫一次：目录内容在启动时定下，之后不再监控改动（要换套件就重启游戏）
            PortraitSkin.ScanNow();

            Harmony = new Harmony(MxId.Portrait);
            // 两条补丁（换装变量、立绘贴图）只在进图后才会被调用，推迟到进图再挂：
            // 这台 mono 上一条补丁要 60~110 ms，压在启动期白窗不划算。
            MxPatches.PatchWhenReady(Harmony, typeof(PortraitPlugin).Assembly, "PORTRAIT", Pending, InMap);
            MxLog.I("立绘 已登记 新档=织田non(" + ForceOdanon.Value + ") 根目录=" + OverrideDir.Value
                    + " 设置=" + SkinFile.Value + " 套件图=" + PortraitSkin.Count + "（补丁进图后挂）");
        }

        /// <summary>进图判据：主角实体存在即已在场景里。</summary>
        private static bool InMap()
        {
            try
            {
                Mm24f.Core.GameManager gm = Mm24f.Core.Singleton<Mm24f.Core.GameManager>.Instance;
                return gm != null && gm.GetLeaderHumanEntity() != null;
            }
            catch (Exception)
            {
                return false;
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

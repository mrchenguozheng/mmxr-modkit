using System;
using HarmonyLib;
using Mm24f.Core;
using MMXR.Shared;

namespace MMXR.Portrait
{
    /// <summary>
    /// 新档画风的唯一写点：GameManager.InitializeAsNewGame 返回之后写一次。
    ///
    /// 为什么不在 SaveData.NewGame 上写：NewGame 只把出厂值写成 false，紧接着
    /// InitializeAsNewGame 就调 PostInitializeSaveData(isNewGame: true)，里面有一支
    /// 「systemSaveData._selectMaxDifficulty != NORMAL」的分支会拿
    /// GameConfig.setting_VisualMode 把 _config_visualFlag 再刷一遍。而新游戏那个设置菜单
    /// （GameConfig.Start）里 setting_VisualMode 是无条件先置 false 的，所以只有普通难度
    /// 会留下我们在 NewGame 里写的 true —— 困难/生存这类解锁难度一律被覆盖回原版那套。
    ///
    /// InitializeAsNewGame 是两条新档路径（标题画面 NORMAL 直接开、解锁难度过设置菜单）
    /// 的唯一汇合点，返回时 PostInitializeSaveData 已经跑完，之后没有人再动这个字段，
    /// 所以在这里写一次就够：不接管命名逻辑、不拦截游戏内画风设置。
    /// 读档走的是 InitializeWithSaveData，不经过这里，老存档一概不碰。
    /// </summary>
    [HarmonyPatch(typeof(GameManager), "InitializeAsNewGame")]
    internal static class PatchNewGameVisual
    {
        private static void Postfix(GameManager __instance)
        {
            try
            {
                if (!PortraitPlugin.ForceOdanon.Value || __instance == null)
                {
                    return;
                }
                if (__instance.VisualFlag)
                {
                    return;
                }
                __instance.ConfigVisualFlag(true);
                MxLog.I("立绘 新档默认值 false→织田non（InitializeAsNewGame）");
            }
            catch (Exception e)
            {
                MxLog.W("立绘 新档改值失败 " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}

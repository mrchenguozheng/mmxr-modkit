using System;
using HarmonyLib;
using Mm24f.Core;
using MMXR.Shared;

namespace MMXR.Portrait
{
    /// <summary>
    /// 只改新档的出厂值：SaveData.NewGame 里写的是 _config_visualFlag = false（原版那套），
    /// 这里把它改成 true（织田non 那套）。老存档一概不碰，用存档自己的值。
    /// 装配在数据生成的那一刻，晚于此处的逻辑（含 PostInitializeSaveData 里那支
    /// "解锁难度非普通时抄 GameConfig" 的分支）都不再需要处理：不接管、不兜底。
    /// </summary>
    [HarmonyPatch(typeof(GameManager.SaveData), "NewGame")]
    internal static class PatchNewGameVisual
    {
        private static void Postfix(ref GameManager.SaveData __0)
        {
            try
            {
                if (!PortraitPlugin.ForceOdanon.Value || __0 == null)
                {
                    return;
                }
                if (__0._config_visualFlag)
                {
                    return;
                }
                __0._config_visualFlag = true;
                MxLog.I("立绘 新档默认值 false→织田non（NewGame）");
            }
            catch (Exception e)
            {
                MxLog.W("立绘 NewGame 改值失败 " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}

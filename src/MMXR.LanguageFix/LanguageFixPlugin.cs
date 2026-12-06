using System;
using BepInEx;
using HarmonyLib;
using Mm24f.Core;
using Mm24f.UI;
using MMXR.Shared;

namespace MMXR.LanguageFix
{
    /// <summary>
    /// 原版 <see cref="TitleController.SetRomTypeLanguage"/> 在 FULL 区域按
    /// <c>systemSaveData._newInDefaultConstructor</c> 强制切 ENG。该标志是 [NonSerialized]，
    /// 每次 JsonUtility.FromJson 都会由私有构造置回 true，所以每次启动都会把已保存的语言覆盖成英文。
    ///
    /// 这里只做一件事：如果系统设置槽 save_data10 已经存在，就在原方法执行前把标志清掉，
    /// 让 FULL 分支跳过强制 ENG，保留玩家已经写进存档的语言。首次启动没有存档时不碰，原版行为不变。
    /// </summary>
    [BepInPlugin(MxId.LanguageFix, "MMXR 语言修复", MxVersion.Value)]
    public class LanguageFixPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        /// <summary>启动期挂载失败、等 Shared 统一重试的补丁类（正常应为空）。</summary>
        internal static readonly System.Collections.Generic.List<Type> Pending =
            new System.Collections.Generic.List<Type>();

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 语言修复", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.LanguageFix, "MMXR 语言修复",
                Info.Metadata.Version.ToString(), "阻止 FULL 区域每次启动强制切英文");

            Harmony = new Harmony(MxId.LanguageFix);
            // 走 MxPatches 账本：进账本 = 挂载条数与失败重试都有人管，不会静默失效。
            // SetRomTypeLanguage 在标题画面就会调用，必须启动期挂，不能推迟到进图。
            MxPatches.PatchAll(Harmony, typeof(LanguageFixPlugin).Assembly, "LANGFIX", Pending);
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

    [HarmonyPatch(typeof(TitleController), "SetRomTypeLanguage")]
    internal static class PatchSetRomTypeLanguage
    {
        private static void Prefix()
        {
            try
            {
                var gm = Singleton<GameManager>.Instance;
                if (gm == null || gm.systemSaveData == null)
                {
                    return;
                }

                // 只有系统设置槽真实存在，才认为不是首次启动。
                // 首次启动没有 save_data10 时保持原版：FULL 区域仍按默认切 ENG。
                if (!CommonSaveLoad.IsSaveData((int)SaveManager.Slot.SystemSave))
                {
                    return;
                }

                if (!gm.systemSaveData._newInDefaultConstructor)
                {
                    return;
                }

                gm.systemSaveData._newInDefaultConstructor = false;
                MxLog.I("语言修复 保留存档语言 " + gm.systemSaveData._config_language
                        + "（跳过 FULL 强制 ENG）");
            }
            catch (Exception e)
            {
                MxLog.W("语言修复 跳过 " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}

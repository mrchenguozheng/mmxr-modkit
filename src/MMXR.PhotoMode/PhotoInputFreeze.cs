using System;
using BepInEx;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Core;
using Mm24f.UI;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.PhotoMode
{
    /// <summary>
    /// 拍照模式的输入闸门。
    ///
    /// 为什么不是“锁一下 Input”：本作的移动/互动走 Rewired 并且被 IsUserControlLocked / IsStopped 门控，
    /// 但有一批遗留代码直接读 legacy Input，完全不管玩家控制锁：
    ///   - BattleManager.Update：Input.GetButtonDown("Runaway") 翻转逃跑标记
    ///   - GameManager.Update：战斗里 Input.GetButtonDown(OpenMainMenu) 切自动攻击；Input.GetKeyDown(L) 换 leader
    ///   - MenuCursor.Update：整套菜单光标（指令菜单里的“逃跑”就是这么被按出去的）
    ///   - AimView.Update：瞄准界面里 Decide=Cancel 会真的开火
    /// 这些读取点都在 Unity 的 extern（InternalCall）Input 方法里，Harmony 改不了那些 Native 方法，
    /// 所以只能按“读取者”打补丁：拍照模式激活时让这几个 Update 整帧跳过，退出即恢复。
    /// 只冻结这些组件自身的逻辑，不动组件 enabled、不动游戏状态，比禁用 BattleManager/GameManager 组件安全。
    /// </summary>
    internal static class PhotoInputFreeze
    {
        private static bool _active;
        private static bool _reported;

        internal static bool Active => _active;
        internal static int Blocked { get; private set; }

        internal static void SetActive(bool active)
        {
            if (_active == active)
            {
                return;
            }

            _active = active;
            _reported = false;
            if (active)
            {
                Blocked = 0;
            }
        }

        /// <summary>Harmony 前缀：返回 false 表示跳过原方法这一帧。</summary>
        internal static bool Allow(string site)
        {
            if (!_active)
            {
                return true;
            }

            Blocked++;
            if (!_reported)
            {
                _reported = true;
                MxLog.I("拍照模式 输入闸门：已冻结 " + site + " 等遗留输入读取");
            }
            return false;
        }

        internal static bool Install(Harmony harmony)
        {
            try
            {
                // 走 Shared 账本：这 4 条补丁在这台 mono 上要 ~300 ms，失败也要有人重试。
                MxPatches.PatchAll(harmony, typeof(PhotoInputFreeze).Assembly, "PHOTO", Pending);
                return true;
            }
            catch (System.Exception ex)
            {
                MxLog.E("拍照模式：输入闸门安装失败（游戏按键可能穿透）：" + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        /// <summary>挂载失败等 Shared 统一重试的补丁类（正常应为空）。</summary>
        private static readonly System.Collections.Generic.List<Type> Pending =
            new System.Collections.Generic.List<Type>();
    }

    [HarmonyPatch(typeof(BattleManager), "Update")]
    internal static class PatchBattleManagerUpdate
    {
        private static bool Prefix()
        {
            return PhotoInputFreeze.Allow("BattleManager.Update");
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    internal static class PatchGameManagerUpdate
    {
        private static bool Prefix()
        {
            return PhotoInputFreeze.Allow("GameManager.Update");
        }
    }

    [HarmonyPatch(typeof(MenuCursor), "Update")]
    internal static class PatchMenuCursorUpdate
    {
        private static bool Prefix()
        {
            return PhotoInputFreeze.Allow("MenuCursor.Update");
        }
    }

    [HarmonyPatch(typeof(AimView), "Update")]
    internal static class PatchAimViewUpdate
    {
        private static bool Prefix()
        {
            return PhotoInputFreeze.Allow("AimView.Update");
        }
    }
}

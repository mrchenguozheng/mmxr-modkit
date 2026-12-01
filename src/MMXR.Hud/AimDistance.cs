using System;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Library;
using Mm24f.UI;
using TMPro;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 瞄准界面里的距离数字默认只在「非战斗」时显示：
    /// AimViewMarker.UpdatePosition 里 `if (BattleManager.IsInWar) 隐藏 else 显示`，
    /// 而真正需要读距离的场合（打起来、进炮镜选主炮）恰好都在 IsInWar 为真。
    ///
    /// 这里只做一件事：UpdatePosition 跑完后，只要该 marker 当前被捕获（_captured 为 1 或 2，
    /// 即超射程/在射程内），就把距离数字重新点亮并按同款算法重算数值。
    /// 不动选取逻辑、不动染色、不改战斗判定。
    /// </summary>
    [HarmonyPatch(typeof(AimViewMarker), "UpdatePosition")]
    internal static class PatchAimDistanceAlways
    {
        /// <summary>炮镜里最后一次画出距离的时间；HUD 的常驻距离标签据此让位，避免两个数字重叠。</summary>
        internal static float LastMarkerTime = -999f;

        private static AccessTools.FieldRef<AimViewMarker, TextMeshProUGUI> _fText;
        private static AccessTools.FieldRef<AimViewMarker, ReferenceHelper> _fTarget;
        private static AccessTools.FieldRef<AimViewMarker, CharacterBrainBase> _fVehicle;
        private static AccessTools.FieldRef<AimViewMarker, int> _fCaptured;

        private static bool _ready;
        private static bool _broken;

        private static void Init()
        {
            if (_ready || _broken)
            {
                return;
            }
            try
            {
                _fText = AccessTools.FieldRefAccess<AimViewMarker, TextMeshProUGUI>("_distanceText");
                _fTarget = AccessTools.FieldRefAccess<AimViewMarker, ReferenceHelper>("_target");
                _fVehicle = AccessTools.FieldRefAccess<AimViewMarker, CharacterBrainBase>("_vehicle");
                _fCaptured = AccessTools.FieldRefAccess<AimViewMarker, int>("_captured");
                _ready = true;
            }
            catch (Exception e)
            {
                _broken = true;
                MxLog.W("瞄准距离 字段绑定失败: " + e.Message);
            }
        }

        private static void Postfix(AimViewMarker __instance)
        {
            Init();
            if (!_ready || __instance == null)
            {
                return;
            }
            try
            {
                if (_fCaptured(__instance) <= 0)
                {
                    return;
                }
                ReferenceHelper target = _fTarget(__instance);
                CharacterBrainBase vehicle = _fVehicle(__instance);
                if (target == null || vehicle == null)
                {
                    return;
                }
                CharacterBrainBase enemy = target.CharacterBrain;
                if (enemy == null)
                {
                    return;
                }
                TextMeshProUGUI text = _fText(__instance);
                if (text == null)
                {
                    return;
                }
                if (!text.gameObject.activeSelf)
                {
                    text.gameObject.SetActive(true);
                }
                string want = Utils.GetCharaToCharaDistance(vehicle, enemy).ToString("F2");
                if (text.text != want)
                {
                    text.text = want;
                }
                LastMarkerTime = Time.unscaledTime;
            }
            catch (Exception)
            {
            }
        }
    }
}

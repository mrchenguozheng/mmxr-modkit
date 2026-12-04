using System;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using UnityEngine;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 人形手电（HumanSpotlight）的朝向。
    ///
    /// 原版 Update 把玩家本体那盏灯锁在相机上：位置取「本体 - 相机方向 × 0.35」，朝向取
    /// LookRotation(本体 - 相机)，等于每帧都朝相机正前方打（顺带带俯仰）。
    /// 正常跟随视角下看不出来，因为人和相机几乎同向；一进拍照模式相机脱钩绕人转，
    /// 灯就跟着相机在天上/斜后方甩，人反而没被照到。
    ///
    /// 这里把这条相机依赖掐掉：灯的朝向就是人物本体朝向（HumanBehavior.transform.forward），
    /// 位置保持 prefab 上 __LIGHT 的原始挂点，不再由相机决定。
    /// 队友（partyIndex ≠ 0）走原版那条「局部零位」分支，这里不拦。
    /// </summary>
    [HarmonyPatch(typeof(HumanSpotlight), "Update")]
    internal static class PatchHumanLampAim
    {
        private static AccessTools.FieldRef<HumanSpotlight, Light> _light;
        private static AccessTools.FieldRef<HumanSpotlight, Transform> _target;
        private static AccessTools.FieldRef<HumanSpotlight, string> _entity;
        private static AccessTools.FieldRef<HumanSpotlight, Vector3> _restPos;

        static PatchHumanLampAim()
        {
            _light = AccessTools.FieldRefAccess<HumanSpotlight, Light>("_light");
            _target = AccessTools.FieldRefAccess<HumanSpotlight, Transform>("_target");
            _entity = AccessTools.FieldRefAccess<HumanSpotlight, string>("_entityId");
            _restPos = AccessTools.FieldRefAccess<HumanSpotlight, Vector3>("_initialPosition");
        }

        /// <summary>玩家本体：跳掉原版 Update，灯回到挂点、朝向跟人走。</summary>
        private static bool Prefix(HumanSpotlight __instance)
        {
            Light lamp = _light(__instance);
            Transform hit = _target(__instance);
            string id = _entity(__instance);
            if (lamp == null || hit == null || string.IsNullOrEmpty(id))
            {
                return true;
            }

            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null || gm.GetPartyIndex(id) != 0)
            {
                return true;
            }

            HumanBehavior body = hit.GetComponentInParent<HumanBehavior>();
            if (body == null)
            {
                return true;
            }

            lamp.transform.localPosition = _restPos(__instance);
            lamp.transform.rotation = Quaternion.LookRotation(body.transform.forward, Vector3.up);
            return false;
        }
    }
}

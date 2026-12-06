using System;
using System.Reflection;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Interact;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.VehicleFollow
{
    /// <summary>
    /// 步行上车判定放宽：在原版 ActionDetector 之外，把 <see cref="PatchUpdateFollowState.BoardingReachMeters"/>
    /// 内最近的战车 ActionTarget 直接塞给玩家的检测器，按 Interact 仍走原版 Action 路径（车 FSM 的 INTERACT 事件）。
    ///
    /// 原版上车不看距离函数，只看触发盒：<c>ActionDetector</c>（角色身上，Collider 触发体）碰到车上的
    /// <c>ActionTarget</c> 才算“够得着”。原版非战斗时队友车是 HIDING——collider 转 trigger 并贴在玩家坐标上，
    /// 所以任何距离都“在脚下”。本插件把车改成 FOLLOW 后车有了真实位置，停在身后十几米，
    /// 角色的小触发盒自然够不到，于是必须走到车边才能按 Interact。
    ///
    /// 这里不改车辆位置、不改状态机，也不放宽所有交互（道具/门/NPC 走原版盒）：
    /// 只在检测器当前没有目标时，注入半径内最近的一辆车；原版自己选中别的目标时不抢。
    /// </summary>
    internal static class BoardingReach
    {
        private static readonly FieldInfo FDetector = typeof(HumanUserInput).GetField(
            "_actionDetector", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly PropertyInfo PHandling = typeof(ActionDetector).GetProperty(
            "Handling", BindingFlags.Instance | BindingFlags.NonPublic);

        private static ActionDetector _detector;
        private static ActionTarget _injected;
        private static float _next;
        private static string _lastLog;

        internal static void Tick()
        {
            if (Time.unscaledTime < _next)
            {
                return;
            }
            _next = Time.unscaledTime + 0.2f;
            try
            {
                TickInner();
            }
            catch (Exception e)
            {
                Release();
                Core.Log.LogWarning("上车判定放宽失败: " + e.Message);
            }
        }

        internal static void Reset()
        {
            try
            {
                Release();
            }
            catch (Exception)
            {
            }
            _next = 0f;
        }

        private static void TickInner()
        {
            if (FDetector == null || PHandling == null)
            {
                return;
            }

            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                Release();
                return;
            }

            CharacterBrainBase brain = gm.GetPlayerBrain(nullable: true);
            if (brain == null || brain is VehicleBrain)
            {
                // 在车上：换乘走原版 RideMenu / BoardingMenu，不注入
                Release();
                return;
            }

            HumanUserInput input = brain.GetComponent<HumanUserInput>();
            if (input == null)
            {
                Release();
                return;
            }

            ActionDetector det = FDetector.GetValue(input) as ActionDetector;
            if (det == null)
            {
                // 下车瞬间 HumanUserInput 会重建检测器，旧引用跟着失效
                _detector = null;
                _injected = null;
                return;
            }

            if (det != _detector)
            {
                _detector = det;
                _injected = null;
            }

            ActionTarget current = PHandling.GetValue(det, null) as ActionTarget;
            if (current != null && current != _injected)
            {
                // 原版检测盒已经选中了别的东西（道具、门、NPC），保持原版优先
                _injected = null;
                return;
            }

            ActionTarget best = FindNearest(brain.transform.position, PatchUpdateFollowState.BoardingReachMeters);
            if (best == null)
            {
                if (_injected != null)
                {
                    Clear(det);
                }
                return;
            }

            if (current != best)
            {
                PHandling.SetValue(det, best, null);
                _injected = best;
                string tag = best.transform.parent != null ? best.transform.parent.name : best.name;
                if (tag != _lastLog)
                {
                    _lastLog = tag;
                    Core.Log.LogInfo("上车判定放宽：已选中 " + tag);
                }
            }
        }

        private static ActionTarget FindNearest(Vector3 from, float reach)
        {
            if (reach <= 0f)
            {
                return null;
            }

            VehicleAiInput[] all = VehicleScan.All();
            ActionTarget best = null;
            float bestDist = reach;

            for (int i = 0; i < all.Length; i++)
            {
                VehicleAiInput ai = all[i];
                if (ai == null)
                {
                    continue;
                }
                VehicleBrain brain = ai.GetComponent<VehicleBrain>();
                if (brain == null || brain.GetEntity() == null)
                {
                    continue;
                }
                // HIDING 的车本来就贴在玩家坐标上，原版触发盒够得着，不需要也不该抢注入
                if (ai.AiState == VehicleAiInput.State.HIDING)
                {
                    continue;
                }
                float d = Vector3.Distance(from, brain.transform.position);
                if (d > bestDist)
                {
                    continue;
                }
                ActionTarget target = FindTarget(brain);
                if (target == null)
                {
                    continue;
                }
                best = target;
                bestDist = d;
            }
            return best;
        }

        private static ActionTarget FindTarget(VehicleBrain brain)
        {
            ActionTarget[] targets = brain.GetComponentsInChildren<ActionTarget>(true);
            for (int i = 0; i < targets.Length; i++)
            {
                ActionTarget t = targets[i];
                if (t != null && t.Interactable)
                {
                    return t;
                }
            }
            return null;
        }

        private static void Clear(ActionDetector det)
        {
            try
            {
                if (det != null)
                {
                    PHandling.SetValue(det, null, null);
                }
            }
            catch (Exception)
            {
            }
            _injected = null;
        }

        private static void Release()
        {
            try
            {
                if (_detector != null && _injected != null)
                {
                    PHandling.SetValue(_detector, null, null);
                }
            }
            catch (Exception)
            {
            }
            _injected = null;
            _detector = null;
        }
    }
}

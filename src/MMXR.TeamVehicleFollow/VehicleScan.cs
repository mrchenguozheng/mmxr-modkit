using System;
using Mm24f.Character;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.TeamVehicleFollow
{
    /// <summary>
    /// 场上载具清单，1 Hz 扫一次，登记成共享库服务 <see cref="MxService.WorldVehicles"/>。
    ///
    /// 原来两处各扫一遍 <c>VehicleAiInput</c>：队伍跟随（每 0.5 s，找需要拉回 FOLLOW 的队友车）
    /// 和 HUD 小地图队友箭头（每 1 s，画绿点）。现在只有这份扫描，两边读同一份快照。
    ///
    /// 快照以 object 放在服务槽里，消费方自己 cast 成 <c>VehicleAiInput[]</c>：
    /// 共享库不能引用 Assembly-CSharp，游戏类型只能留在各插件里。
    /// 快照里是活的组件引用，只用一帧（每 1 s 整份换新），跨场景由下一轮扫描自然覆盖。
    /// </summary>
    internal static class VehicleScan
    {
        private static readonly VehicleAiInput[] Empty = new VehicleAiInput[0];
        private static VehicleAiInput[] _all = Empty;
        private static float _next;
        private static int _lastCount = -1;

        internal static VehicleAiInput[] All()
        {
            // 没人要就不扫。队伍跟随自己是消费者，所以正常游玩时恒为 true。
            if (!MxService.Active(MxService.WorldVehicles))
            {
                return Empty;
            }
            if (Time.unscaledTime < _next)
            {
                return _all;
            }
            _next = Time.unscaledTime + 1f;
            try
            {
                _all = UnityEngine.Object.FindObjectsOfType<VehicleAiInput>();
                MxService.Publish(MxService.WorldVehicles, _all);
                if (_all.Length != _lastCount)
                {
                    _lastCount = _all.Length;
                    MxLog.I("场上载具 快照=" + _all.Length + " 辆");
                }
            }
            catch (Exception)
            {
                _all = Empty;
            }
            return _all;
        }

        internal static void Reset()
        {
            _all = Empty;
            _next = 0f;
        }
    }
}

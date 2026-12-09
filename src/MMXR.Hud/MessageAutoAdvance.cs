using System;
using HarmonyLib;
using Mm24f.UI;
using UnityEngine;
using UnityEngine.Events;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 区域切换时 Po-M 的「完全回复程序」播报（<c>sys_0007_0010</c>）会停在对话框等玩家按键。
    /// 只对这一条生效：ShowMessage 后延时调用 pageEjectCallback，等于替玩家按一下 Decide。
    /// 语音约 9.87 秒，这里按「快速过」处理，1.2 秒就翻页。不进白名单的消息一律照原版等按键。
    ///
    /// 回调会被包成一次性：<c>MessageWindow.ObservePageEject</c> 的协程在窗口关闭时不会被停掉
    /// （全工程没有任何 StopCoroutine），它会一直攥着这个回调等下一次 Decide。
    /// 不包一次性的话，玩家日后再按确认键，会对早已推进或已结束的 FSM 再调一次 Finish。
    /// 同一份 guard 既挡住我们自己的一次调用，也挡住玩家手快抢先按的那一次。
    /// </summary>
    [HarmonyPatch(typeof(MessageController), "ShowMessage")]
    internal static class PatchAutoAdvanceSystemMessage
    {
        private const string TargetId = "sys_0007_0010";
        private const float Delay = 1.2f;

        private static UnityAction _pending;
        private static bool[] _state;
        private static float _due;

        private static void Prefix(string msgId, ref UnityAction pageEjectCallback)
        {
            if (msgId != TargetId || pageEjectCallback == null)
            {
                return;
            }
            UnityAction original = pageEjectCallback;
            bool[] fired = new bool[1];
            UnityAction once = () =>
            {
                if (fired[0])
                {
                    return;
                }
                fired[0] = true;
                original();
            };
            pageEjectCallback = once;
            _pending = once;
            _state = fired;
            _due = Time.unscaledTime + Delay;
        }

        /// <summary>由 HudPlugin.Update 驱动，不自己开协程、不建 Update 轮询。</summary>
        internal static void Tick()
        {
            if (_pending == null || Time.unscaledTime < _due)
            {
                return;
            }
            UnityAction cb = _pending;
            bool[] state = _state;
            bool ahead = state[0];
            _pending = null;
            _state = null;
            try
            {
                cb.Invoke();
                MxLog.I(ahead
                    ? "系统播报 sys_0007_0010 已被玩家抢先翻页，本次自动确认空过"
                    : "自动确认系统播报 sys_0007_0010");
            }
            catch (Exception e)
            {
                MxLog.W("自动确认系统播报失败：" + e.Message);
            }
        }
    }
}

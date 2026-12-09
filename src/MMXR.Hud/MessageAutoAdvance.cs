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
    /// 语音约 9.87 秒，这里按「快速过」处理，1.2 秒就翻页，语音由后续状态的关闭流程截断。
    /// 不进白名单的消息一律照原版等按键，剧情 TALK 不受影响。
    /// </summary>
    [HarmonyPatch(typeof(MessageController), "ShowMessage")]
    internal static class PatchAutoAdvanceSystemMessage
    {
        private const string TargetId = "sys_0007_0010";
        private const float Delay = 1.2f;

        private static UnityAction _pending;
        private static float _due;

        private static void Postfix(string msgId, UnityAction pageEjectCallback)
        {
            if (msgId != TargetId || pageEjectCallback == null)
            {
                return;
            }
            _pending = pageEjectCallback;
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
            _pending = null;
            try
            {
                cb.Invoke();
                MxLog.I("自动确认系统播报 sys_0007_0010");
            }
            catch (Exception e)
            {
                MxLog.W("自动确认系统播报失败：" + e.Message);
            }
        }
    }
}

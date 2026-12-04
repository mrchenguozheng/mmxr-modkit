using System;
using HarmonyLib;
using UnityEngine;

namespace MMXR.TitleBgm
{
    /// <summary>
    /// 只做记录：把标题场景里游戏自己发出去的 Wwise 事件名抄下来，
    /// 用来确认原版标题曲到底走的是哪个事件（代码里搜不到 BGM 事件名，都是场景里发的）。
    /// 不改任何行为。
    /// </summary>
    [HarmonyPatch(typeof(AkSoundEngine), "PostEvent", new Type[] { typeof(string), typeof(GameObject) })]
    internal static class PatchPostEventName
    {
        private static void Postfix(string in_pszEventName)
        {
            TitleBgm.NoteEvent(in_pszEventName);
        }
    }
}

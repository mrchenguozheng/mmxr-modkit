using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// 逐类挂补丁 + 失败排队重试。整包 PatchAll 会被单个类的 IL 编译失败整体中断，
    /// 所以每个插件都用这个工具各自挂、各自重试，互不牵连。
    /// </summary>
    public static class MxPatches
    {
        public static void PatchAll(Harmony harmony, Assembly asm, string tag, List<Type> pending)
        {
            if (pending == null)
            {
                pending = new List<Type>();
            }
            pending.Clear();            Type[] all = asm.GetTypes();
            int ok = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Type ty = all[i];
                if (ty == null || !ty.IsClass)
                {
                    continue;
                }
                bool marked;
                try
                {
                    marked = ty.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0;
                }
                catch (Exception)
                {
                    marked = false;
                }
                if (!marked)
                {
                    continue;
                }
                try
                {
                    harmony.CreateClassProcessor(ty).Patch();
                    ok++;
                }
                catch (Exception e)
                {
                    pending.Add(ty);
                    Exception inner = e.InnerException ?? e;
                    MxLog.W(tag + " 补丁暂挂 " + ty.Name + ": " + inner.GetType().Name + " " + inner.Message);
                }
            }
            MxLog.I(tag + " 补丁挂载完成 ok=" + ok + " 暂挂=" + pending.Count);
        }

        /// <summary>每秒最多试一次，成功的从队列移除。返回剩余数量。</summary>
        public static int Retry(Harmony harmony, string tag, List<Type> pending)
        {
            if (pending == null || pending.Count == 0)
            {
                return 0;
            }
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                Type ty = pending[i];
                try
                {
                    harmony.CreateClassProcessor(ty).Patch();
                    pending.RemoveAt(i);
                    MxLog.I(tag + " 补丁补挂成功 " + ty.Name);
                }
                catch (Exception)
                {
                    // 时机未到，下轮再试
                }
            }
            return pending.Count;
        }
    }
}

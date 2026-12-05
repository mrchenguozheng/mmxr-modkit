using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// 逐类挂补丁 + 失败排队重试 + 挂载账本 + 延迟挂载。
    ///
    /// 为什么有「延迟挂载」：这台 Unity mono 不支持 Reflection.Emit（Harmony 启动日志里的
    /// Supports SRE: False），Harmony 只能走 Mono.Cecil 克隆方法体的兜底路径，一条补丁
    /// 实测 55~110 ms。全量 25 条就要 1.5 s 左右，全压在启动期就是那段白窗的来源。
    /// 与标题画面无关的补丁（掉落、战斗、小地图、炮塔、队友跟随、立绘）一律改成
    /// 「进图后再挂」，把那 1.5 s 从启动期挪到载入画面的黑屏里。
    ///
    /// 代价：补丁必须在目标方法第一次执行前挂上。延迟挂载只给「进图后才会被调用」的方法用，
    /// 标题期就会执行的方法（语言、标题曲、开机跳过、DLC 闸门、菜单输入）必须留在启动期。
    /// </summary>
    public static class MxPatches
    {
        /// <summary>启动期挂了多少条、花了多少毫秒。</summary>
        public static int BootOk { get; private set; }
        public static long BootMs { get; private set; }
        /// <summary>延迟到进图后挂了多少条、花了多少毫秒。</summary>
        public static int LaterOk { get; private set; }
        public static long LaterMs { get; private set; }
        /// <summary>还在等触发条件的延迟挂载任务数。</summary>
        public static int Queued
        {
            get { return _deferred.Count; }
        }

        private sealed class Deferred
        {
            public Harmony Harmony;
            public Assembly Asm;
            public string Tag;
            public List<Type> Pending;
            public Func<bool> Ready;
        }

        /// <summary>启动期/进图后挂载失败的那几个补丁类，等 Tick 统一重试。</summary>
        private sealed class Recheck
        {
            public Harmony Harmony;
            public string Tag;
            public List<Type> Pending;
        }

        private static readonly List<Deferred> _deferred = new List<Deferred>();
        private static readonly List<Recheck> _rechecks = new List<Recheck>();
        private static readonly Dictionary<string, long> _lastRetry = new Dictionary<string, long>();

        /// <summary>启动期立即挂：标题画面就会用到的补丁走这个。</summary>
        public static void PatchAll(Harmony harmony, Assembly asm, string tag, List<Type> pending)
        {
            Apply(harmony, asm, tag, pending, false);
        }

        /// <summary>
        /// 进图后再挂：ready 每帧被问一次，返回 true 才真正挂载。
        /// 只给「进图后才被游戏调用」的目标方法用，判据一般就是 GameManager 里有没有主角实体。
        /// </summary>
        public static void PatchWhenReady(Harmony harmony, Assembly asm, string tag,
            List<Type> pending, Func<bool> ready)
        {
            if (pending == null)
            {
                pending = new List<Type>();
            }
            pending.Clear();
            _deferred.Add(new Deferred
            {
                Harmony = harmony,
                Asm = asm,
                Tag = tag,
                Pending = pending,
                Ready = ready
            });
            MxLog.I(tag + " 补丁 推迟到进图后挂载（等触发条件，启动期不挂）");
        }

        /// <summary>
        /// 每帧调一次（由 MxHotkeyHost 驱动）：挂延迟任务，顺带给没挂上的补丁类重试。
        /// 重试只有这一个入口，插件不许自己写 Update 轮询——那样漏一行就永久静默失效。
        /// </summary>
        public static void Tick()
        {
            TickDeferred();
            TickRechecks();
        }

        private static void TickDeferred()
        {
            if (_deferred.Count == 0)
            {
                return;
            }
            for (int i = _deferred.Count - 1; i >= 0; i--)
            {
                Deferred d = _deferred[i];
                bool ready;
                try
                {
                    ready = d.Ready == null || d.Ready();
                }
                catch (Exception)
                {
                    ready = false;
                }
                if (!ready)
                {
                    continue;
                }
                _deferred.RemoveAt(i);
                Apply(d.Harmony, d.Asm, d.Tag, d.Pending, true);
            }
            if (_deferred.Count == 0)
            {
                MxLog.I("补丁账本 启动期 " + BootOk + " 条 " + BootMs + " ms；进图后 " + LaterOk + " 条 " + LaterMs + " ms");
            }
        }

        private static void TickRechecks()
        {
            if (_rechecks.Count == 0)
            {
                return;
            }
            for (int i = _rechecks.Count - 1; i >= 0; i--)
            {
                Recheck r = _rechecks[i];
                if (r.Pending == null || r.Pending.Count == 0)
                {
                    _rechecks.RemoveAt(i);
                    continue;
                }
                Retry(r.Harmony, r.Tag, r.Pending);
                if (r.Pending.Count == 0)
                {
                    _rechecks.RemoveAt(i);
                    MxLog.I(r.Tag + " 补丁补挂完成（无残留）");
                }
            }
        }

        private static void Watch(Harmony harmony, string tag, List<Type> pending)
        {
            if (pending == null || pending.Count == 0)
            {
                return;
            }
            for (int i = 0; i < _rechecks.Count; i++)
            {
                if (_rechecks[i].Tag == tag)
                {
                    return;
                }
            }
            _rechecks.Add(new Recheck { Harmony = harmony, Tag = tag, Pending = pending });
        }

        private static void Apply(Harmony harmony, Assembly asm, string tag, List<Type> pending, bool later)
        {
            if (pending == null)
            {
                pending = new List<Type>();
            }
            pending.Clear();
            Type[] all = asm.GetTypes();
            int ok = 0;
            Stopwatch sw = Stopwatch.StartNew();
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
            sw.Stop();
            if (later)
            {
                LaterOk += ok;
                LaterMs += sw.ElapsedMilliseconds;
            }
            else
            {
                BootOk += ok;
                BootMs += sw.ElapsedMilliseconds;
            }
            MxLog.I(tag + " 补丁挂载完成 ok=" + ok + " 暂挂=" + pending.Count
                + " 用时=" + sw.ElapsedMilliseconds + "ms" + (later ? "（进图后）" : string.Empty));
            Watch(harmony, tag, pending);
        }

        /// <summary>
        /// 每秒最多试一次（按 tag 独立计），成功的从队列移除。返回剩余数量。
        /// 故意不是 public：插件调不到，重试只能由 Tick 统一驱动（漏写 Update 就静默失效的老坑）。
        /// </summary>
        private static int Retry(Harmony harmony, string tag, List<Type> pending)
        {
            if (pending == null || pending.Count == 0)
            {
                return 0;
            }
            long now = Stopwatch.GetTimestamp();
            long last;
            if (_lastRetry.TryGetValue(tag, out last) && now - last < Stopwatch.Frequency)
            {
                return pending.Count;
            }
            _lastRetry[tag] = now;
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

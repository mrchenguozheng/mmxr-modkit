using System;
using System.Collections.Generic;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>宿主：每帧轮询所有登记键，另外负责画快捷键一览。</summary>
    internal sealed class MxHotkeyHost : MonoBehaviour
    {
        /// <summary>F1 一览离屏幕边缘的距离，由面板自己给（排版中心不再额外加边距）。</summary>
        private const float PanelInset = 8f;

        /// <summary>面板默认收起：它只是查询用的，不该一进游戏就压在左上角。</summary>
        private bool _visible = false;

        // 同一帧内同一键重复上报只认一次：PostMessage/队列里 down 可能被算两遍，一次按键翻两下
        private static int _lastFireFrame = -1;

        private void Start()
        {
            // 面板默认收起，这里同步它的开关色
            MxHotkey.SetState("center.panel", _visible);
            // 先把 MMXR 各插件的 BepInEx 日志灌进日志缓存（F6 回看里能直接看到全部，不用翻 .log）
            MxDiag.AttachLogListener();
            MxLog.I("调试历史 已接管 MMXR 日志（含 BepInEx 行，F6 可回看）");
            // 所有插件的 Awake 都已经跑完，这里统一核对依赖声明
            MxDeps.VerifyAll();
            // 所有消费者声明都到位了，这里统一算服务引用计数：谁在提供、谁在消费、启用还是跳过
            MxService.ResolveAll();
        }

        internal void SetVisible(bool visible)
        {
            _visible = visible;
            MxHotkey.SetState("center.panel", _visible);
        }

        private void Update()
        {
            // 拍照模式会把键全部冻住（它自己直接读 Input）；日志回看只压面板，键照常轮询，否则 F6 关不掉自己
            if (MxHotkey.KeysFrozen)
            {
                return;
            }

            try
            {
                List<MxHotkeyEntry> list = MxHotkey.Entries();
                for (int i = 0; i < list.Count; i++)
                {
                    MxHotkeyEntry e = list[i];
                    if (e.Key == KeyCode.None)
                    {
                        continue;
                    }
                    // 自动重复保护：键没抬起来就不算新的按下。松开后 Released 置回 true，
                    // 下一次真正的按下才会再次触发（按住不放不会连环开/关）。
                    if (!Input.GetKey(e.Key))
                    {
                        e.Released = true;
                        continue;
                    }
                    if (!e.Released || !Input.GetKeyDown(e.Key))
                    {
                        continue;
                    }
                    e.Released = false;
                    bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                    if (ctrl != e.Ctrl || shift != e.Shift || alt != e.Alt)
                    {
                        continue;
                    }
                    // 只有 F1 一览开着时，其它快捷键才响应（F1 本身、以及标了 Always 的排错键除外）
                    if (!_visible && e.Id != "center.panel" && !e.Always)
                    {
                        continue;
                    }
                    if (Time.frameCount == _lastFireFrame)
                    {
                        continue;
                    }
                    _lastFireFrame = Time.frameCount;
                    if (e.Id == "center.panel")
                    {
                        // 面板让位期间（日志回看/拍照）F1 不抢回画面，免得两层叠在一起
                        if (MxHotkey.PanelSuppressed)
                        {
                            continue;
                        }
                        // 全屏一页：F1 只做开/关
                        e.HasState = true;
                        _visible = !_visible;
                        e.State = _visible;
                    }
                    else
                    {
                        e.Fired = true;
                    }
                }
            }
            catch (Exception)
            {
            }

            // 面板交给 uGUI 版画：字体与键帽贴图都用游戏自己的资产（MxHotkeyPanel）
            MxHotkeyPanel.Tick(_visible);
        }
    }
}


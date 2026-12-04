using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>一条快捷键登记：插件名 + 动作 id + 显示名 + 当前键位。</summary>
    internal sealed class MxHotkeyEntry
    {
        public string Plugin;
        public string Id;
        public string Label;
        public string Hint;

        public KeyCode Key;
        public bool Ctrl;
        public bool Shift;
        public bool Alt;

        public bool Fired;

        /// <summary>
        /// 上一帧这个键是否处于抬起状态。用来掐掉操作系统的自动重复：
        /// 只有「先抬起、再按下」才算一次触发，否则按住 F8 会被重复事件刷成一串开/关。
        /// </summary>
        public bool Released = true;

        /// <summary>该动作有没有「开/关」状态（一次性动作没有），面板据此上色。</summary>
        public bool HasState;
        public bool State;

        /// <summary>多态动作的档位名（null 表示只有开/关或一次性）；面板显示 [档位名]，按一次往下走一格。</summary>
        public string[] States;

        /// <summary>多态动作当前档位，0..States.Length-1。</summary>
        public int StateIndex;

        /// <summary>被动生效：插件不需要按键，只是声明「我在运行、常驻生效」。不占键位，面板也只列名字。</summary>
        public bool Passive;

        /// <summary>
        /// 不受「F1 一览开着才响应」这条限制：排错用的键（日志回看）必须能在 F1 收起时直接按。
        /// </summary>
        public bool Always;

        /// <summary>
        /// 组在面板键表里的位次：小的在上。按功能排（信息显示 → 画面 → 日志 → 战斗 → 开发），
        /// 同组的插件给同一个值，组内保持动作登记顺序。
        /// </summary>
        public int Order;
    }
}

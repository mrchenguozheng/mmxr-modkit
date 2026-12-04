using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// F1 一览的主题表：颜色、缩进、行高、字号集中一处，等价于 CSS/SCSS 里的变量层。
    ///
    /// 颜色是常量（改色就改这里一处）；数值类走 mmxr-tuning.json 热读，
    /// 键名 PanelRowH / PanelGroupX / PanelPurposeX / PanelEntryX / PanelMinLabel / PanelRightPad，
    /// 改完保存即生效，不用重编译。
    /// </summary>
    internal static class MxTheme
    {
        /// <summary>面板正文字号。取 19 是为了跟上半截「原版按键」键面上那行动作名（「前进」「乘降菜单」）同号：
        /// 那块按 9.5 * s 画，s 按面板宽高算且封顶 2，实测恒为 2 → 19。两截字一样大，键表不再比按键图小一号。</summary>
        internal const int FontSize = 19;

        // 背景与文字
        internal static readonly Color Backdrop = new Color(0.04f, 0.05f, 0.07f, 0.80f);
        internal static readonly Color Title = Color.white;
        internal static readonly Color Group = new Color(1f, 190f / 255f, 0f, 1f);
        internal static readonly Color Purpose = new Color(0.62f, 0.66f, 0.72f);
        internal static readonly Color Text = new Color(0.9f, 0.91f, 0.94f);

        // 状态色：绿=开/非零档，灰=关/零档，浅灰=一次性动作
        internal static readonly Color InkOn = new Color(0.55f, 0.94f, 0.62f);
        internal static readonly Color InkOff = new Color(0.58f, 0.59f, 0.62f);
        internal static readonly Color InkNeutral = new Color(0.9f, 0.91f, 0.94f);


        // 数值：每帧绘制前只读这几个属性，值本身一秒查一次文件
        /// <summary>行高跟着字号走（留 8px 行距），字号一改不用再手调数字；mmxr-tuning.json 里写 PanelRowH 可覆盖。</summary>
        internal static float RowHeight { get { return MxTuning.Get("PanelRowH", FontSize + 8f); } }
        internal static float GroupX { get { return MxTuning.Get("PanelGroupX", 8f); } }
        internal static float PurposeX { get { return MxTuning.Get("PanelPurposeX", 16f); } }
        internal static float EntryX { get { return MxTuning.Get("PanelEntryX", 22f); } }
        internal static float MinLabel { get { return MxTuning.Get("PanelMinLabel", 160f); } }
        internal static float RightPad { get { return MxTuning.Get("PanelRightPad", 16f); } }
        internal static float HeaderHeight { get { return MxTuning.Get("PanelHeaderH", 28f); } }
        /// <summary>主题数值的指纹：mmxr-tuning.json 改了行高/缩进，面板重建一次布局。</summary>
        internal static int Signature
        {
            get
            {
                int h = FontSize;
                h = h * 31 + (int)(RowHeight * 10f);
                h = h * 31 + (int)(GroupX * 10f);
                h = h * 31 + (int)(PurposeX * 10f);
                h = h * 31 + (int)(EntryX * 10f);
                h = h * 31 + (int)(MinLabel * 10f);
                h = h * 31 + (int)(RightPad * 10f);
                h = h * 31 + (int)(HeaderHeight * 10f);
                return h;
            }
        }    }
}

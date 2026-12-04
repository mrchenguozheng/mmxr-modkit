using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// F1 面板里的一段自定义内容（例如原版按键图）。
    ///
    /// 面板按 Order 从小到大纵向排布，宽度由面板给定，高度自己按宽度算出来；
    /// 这样面板本身不认识任何具体内容，插件往里挂一段就行，卸掉插件那段自然消失。
    /// </summary>
    public interface IMxPanelBlock
    {
        /// <summary>小的先画（原版按键图这类"底子"给 0，插件自己的附加块往后排）。</summary>
        int Order { get; }

        /// <summary>在给定宽度下需要多高（像素，未缩放）。</summary>
        float MeasureWidth(float width);

        /// <summary>在 area 里画，左上角原点、area 已经是最终屏幕像素。</summary>
        void Draw(Rect area);
    }
}

using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// IMGUI 自绘面板的像素基准。
    ///
    /// 原生界面走 CanvasScaler，按参考分辨率 1920×1080 整体放大；自绘面板不经过 Canvas，
    /// 尺寸又是写死的设计像素，换 4K 就会相对原生 UI 缩水一半、换 720p 又偏大。
    /// 所有自绘尺寸都过一遍这里，跟原生保持同一套比例。
    ///
    /// 纯换算，不引用游戏程序集。
    /// </summary>
    public static class MxUi
    {
        /// <summary>设计基准高度，与原生 CanvasScaler 的参考分辨率一致。</summary>
        public const float ReferenceHeight = 1080f;

        /// <summary>
        /// 当前缩放系数 = 屏幕高度 / 1080。
        /// 下限 0.75 给 720p 兜底（再小文字会挤成一团），上限 2.5 防超宽屏把卡片拉得过大。
        /// </summary>
        public static float Scale
        {
            get
            {
                float s = Screen.height / ReferenceHeight;
                if (float.IsNaN(s) || s <= 0f)
                {
                    return 1f;
                }
                return Mathf.Clamp(s, 0.75f, 2.5f);
            }
        }

        /// <summary>设计像素 → 屏幕像素，取整。非整数像素会让文字与 1px 细线发虚，4K 尤其明显。</summary>
        public static float Px(float design)
        {
            return Mathf.Round(design * Scale);
        }

        /// <summary>同 <see cref="Px"/>，取整到 int，给字号和 RectOffset 用。</summary>
        public static int Int(float design)
        {
            return Mathf.RoundToInt(design * Scale);
        }

        /// <summary>字号：按比例放大，但不低于 floor，避免小屏出现读不清的字。</summary>
        public static int Font(float design, int floor)
        {
            return Mathf.Max(floor, Mathf.RoundToInt(design * Scale));
        }
    }
}

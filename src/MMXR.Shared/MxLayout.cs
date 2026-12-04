using System;
using System.Collections.Generic;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>屏幕被切成九块：上/中/下 × 左/中/右。插件声明自己占哪一块，由这里统一排版。</summary>
    public enum MxRegion
    {
        TopLeft = 0,
        TopCenter = 1,
        TopRight = 2,
        MiddleLeft = 3,
        Center = 4,
        MiddleRight = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8
    }

    /// <summary>
    /// 面板贴在本格子的哪个角/哪条边：严格贴边，0 就是格子边界本身。
    /// 中间值（TopCenter / MiddleLeft / Center …）表示在该方向上居中，同样不留额外边距。
    /// </summary>
    public enum MxAnchor
    {
        TopLeft = 0,
        TopCenter = 1,
        TopRight = 2,
        MiddleLeft = 3,
        Center = 4,
        MiddleRight = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8
    }

    /// <summary>
    /// 极简的区域排版：插件声明「哪个格子 + 哪个锚点 + 多大 + 自己让多少」，坐标由这里算。
    ///
    /// 规则：
    ///   格子 = 屏幕三等分，格子边界即屏幕边界，中心不留任何边距；
    ///   锚点 = 严格贴边，面板的边与格子边界重合，不留空隙；
    ///   偏移 = 插件自己给的 inset，中心不替任何面板做避让；
    ///   叠放 = 同格同锚点的面板完全重合，后登记的画在上面（GUI.depth 取更负的值），从不推开。
    /// 隐藏的面板调 SetVisible(false)，位置不动、只是不参与绘制。
    /// 全部只活在内存里，跟快捷键一样不落盘。
    /// </summary>
    public static class MxLayout
    {
        private sealed class Slot
        {
            public string Key;
            public MxRegion Region;
            public MxAnchor Anchor;
            public Vector2 Size;
            public Vector2 Offset;
            public bool Visible = true;
            public Rect Rect = new Rect(0f, 0f, 0f, 0f);
            public int Order;
        }

        private static readonly List<Slot> _slots = new List<Slot>();
        private static int _order;

        /// <summary>声明/更新一块占位（锚点取该格子默认角、偏移为 0），返回这一帧应该画在哪（屏幕像素）。</summary>
        public static Rect Place(string plugin, string id, MxRegion region, Vector2 size)
        {
            return Place(plugin, id, region, size, DefaultAnchor(region), Vector2.zero);
        }

        /// <summary>声明/更新一块占位，显式指定锚点，偏移为 0：面板边与格子边界重合。</summary>
        public static Rect Place(string plugin, string id, MxRegion region, Vector2 size, MxAnchor anchor)
        {
            return Place(plugin, id, region, size, anchor, Vector2.zero);
        }

        /// <summary>
        /// 声明/更新一块占位。offset 是插件自己要求的 inset（屏幕像素，朝格子内部为正方向），
        /// 例如想离屏幕边 8px 就传 (8, 8)；中心不会再额外加任何边距。
        /// </summary>
        public static Rect Place(string plugin, string id, MxRegion region, Vector2 size, MxAnchor anchor, Vector2 offset)
        {
            try
            {
                Slot s = Find(plugin, id);
                if (s == null)
                {
                    s = new Slot { Key = plugin + "|" + id, Order = _order++ };
                    _slots.Add(s);
                }
                s.Region = region;
                s.Anchor = anchor;
                s.Size = size;
                s.Offset = offset;
                s.Visible = true;

                // 后登记的叠在上面：IMGUI 的 depth 越小越靠前
                GUI.depth = -s.Order;

                Arrange(s);
                return s.Rect;
            }
            catch (Exception ex)
            {
                MxLog.E("区域排版失败 " + plugin + " · " + id + "：" + ex.Message);
                return new Rect(offset.x, offset.y, size.x, size.y);
            }
        }

        /// <summary>面板暂时不画时调用；位置保持不变，不参与本帧排布。</summary>
        public static void SetVisible(string plugin, string id, bool visible)
        {
            Slot s = Find(plugin, id);
            if (s == null || s.Visible == visible)
            {
                return;
            }
            s.Visible = visible;
            if (visible)
            {
                Arrange(s);
            }
        }

        /// <summary>同区域里谁先登记，谁先占位置；这个顺序用来给叠放的面板排前后。</summary>
        public static int OrderOf(string plugin, string id)
        {
            Slot s = Find(plugin, id);
            return s == null ? 0 : s.Order;
        }

        private static Slot Find(string plugin, string id)
        {
            string key = plugin + "|" + id;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Key == key)
                {
                    return _slots[i];
                }
            }
            return null;
        }

        private static void Arrange(Slot s)
        {
            float w = Screen.width;
            float h = Screen.height;
            float cellW = w / 3f;
            float cellH = h / 3f;

            int col = (int)s.Region % 3;
            int row = (int)s.Region / 3;

            float ax = AnchorX(s.Anchor);
            float ay = AnchorY(s.Anchor);

            // 严格贴边：ax=0 贴左、ax=1 贴右、0.5 左右居中，格子边界就是屏幕边界，不加任何中心边距
            float x = col * cellW + ax * (cellW - s.Size.x);
            float y = row * cellH + ay * (cellH - s.Size.y);

            // 插件自己的 inset：朝格子内部为正，贴右/贴下时反号
            x += ax >= 1f ? -s.Offset.x : s.Offset.x;
            y += ay >= 1f ? -s.Offset.y : s.Offset.y;

            // 只挡在屏幕外，不做任何避让
            x = Mathf.Clamp(x, 0f, Mathf.Max(0f, w - s.Size.x));
            y = Mathf.Clamp(y, 0f, Mathf.Max(0f, h - s.Size.y));

            s.Rect = new Rect(x, y, s.Size.x, s.Size.y);
        }

        /// <summary>不写锚点时按格子所在行给默认角：上排贴左上、中排贴左中、下排贴左下。</summary>
        private static MxAnchor DefaultAnchor(MxRegion r)
        {
            if (r == MxRegion.BottomLeft || r == MxRegion.BottomCenter || r == MxRegion.BottomRight)
            {
                return MxAnchor.BottomLeft;
            }
            if (r == MxRegion.MiddleLeft || r == MxRegion.Center || r == MxRegion.MiddleRight)
            {
                return MxAnchor.MiddleLeft;
            }
            return MxAnchor.TopLeft;
        }

        private static float AnchorX(MxAnchor a)
        {
            switch (a)
            {
                case MxAnchor.TopCenter:
                case MxAnchor.Center:
                case MxAnchor.BottomCenter:
                    return 0.5f;
                case MxAnchor.TopRight:
                case MxAnchor.MiddleRight:
                case MxAnchor.BottomRight:
                    return 1f;
                default:
                    return 0f;
            }
        }

        private static float AnchorY(MxAnchor a)
        {
            switch (a)
            {
                case MxAnchor.MiddleLeft:
                case MxAnchor.Center:
                case MxAnchor.MiddleRight:
                    return 0.5f;
                case MxAnchor.BottomLeft:
                case MxAnchor.BottomCenter:
                case MxAnchor.BottomRight:
                    return 1f;
                default:
                    return 0f;
            }
        }
    }

    /// <summary>
    /// 全局的"现在不该画 UI"闸门：读图/场景切换的 Loading 期间，所有常驻面板一起收起来。
    /// 具体判据由各插件注入（HUD 插件查游戏的 LoadingPanel），Shared 不直接依赖游戏程序集。
    /// </summary>
    public static class MxUiGate
    {
        private static Func<bool> _probe;

        /// <summary>
        /// 拍照模式是否开着。由 PhotoMode 插件维护，供只想在自家画面上收手的插件单独查询；
        /// 不并进 <see cref="Hidden"/>，否则一拍就地把所有常驻面板一起关掉。
        /// </summary>
        public static bool PhotoMode;

        public static void SetProbe(Func<bool> probe)
        {
            _probe = probe;
        }

        public static bool Hidden
        {
            get
            {
                try
                {
                    return _probe != null && _probe();
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }
    }
}

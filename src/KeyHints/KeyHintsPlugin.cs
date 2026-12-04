using System;
using System.IO;
using System.Reflection;
using BepInEx;
using Mm24f.Battle;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.KeyHints
{
    [BepInPlugin(MxId.KeyHints, "MMXR 按键提示", "1.20.49")]
    public class KeyHintsPlugin : BaseUnityPlugin
    {
        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 按键提示", Config);
            MxDeps.RequireShared("MMXR 按键提示", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.KeyHints, "MMXR 按键提示", Info.Metadata.Version.ToString(), "键鼠可用按键提示面板");
            var go = new GameObject("MMXR.KeyHints");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<KeyHintsBehaviour>();
            Logger.LogInfo("KeyHud 已加载，开关见快捷键面板");
        }
    }

    /// <summary>
    /// F1 面板顶部的「原版按键」一块。
    ///
    /// 图借原版「鍵盤操作」页那张 <c>ControllerSteam_Keybord</c>（1768×648：橙色键帽 + 每条后面的黑条），
    /// 直接按面板宽度等比缩放贴上去；黑条上的功能名自己写（原版那张图里这块是空的，由游戏的本地化文本填）。
    /// 不再自己按键盘物理位置画键位图 —— 键帽位置、行距、间距全部照原版，我们只补字。
    ///
    /// 槽位坐标是量图得来的（1768×648 基准像素），键名以原版图为准固定，不随玩家改键变化：
    /// 这一段就是「原版默认怎么按」的参照，玩家的自定义键位在下面的插件表里。
    /// </summary>
    public class KeyHintsBehaviour : MonoBehaviour, IMxPanelBlock
    {
        private const float PanelPad = 12f;
        private const float HeaderH = 36f;
        private const float ImgW = 1768f;
        private const float ImgH = 648f;
        private const float BaseFont = 44f;   // 1768 宽基准下的字号；1180 面板下算出来正好落在 RenderPx
        /// <summary>
        /// 实际交给字体的字号。游戏这套字体是 dynamic font，字形只在几档尺寸下稳定，
        /// 28 号已实测正确；换字号（包括用 GUI.matrix 放大，它也会按缩放后的尺寸重建字形）
        /// 都会让字形索引错位，「刹车」画成「刹牛」、「左转」画成「石转」。所以这里钉死。
        /// </summary>
        private const int RenderPx = 28;
        private const float RowH = 39f;       // 键帽行高（基准像素）

        /// <summary>一条说明：x/y 是黑条左边与行中心（1768×648 基准像素），w 是能写多宽，id 决定写什么。</summary>
        private struct Slot
        {
            public float X;
            public float Y;
            public float W;
            public int Id;
        }

        private static readonly Slot[] Slots =
        {
            // 左列：移动 + 交互（X = 键帽右边界 + 30）
            new Slot { X = 179f, Y = 68f, W = 420f, Id = 1 },   // W / ↑
            new Slot { X = 179f, Y = 130f, W = 420f, Id = 2 },  // S / ↓
            new Slot { X = 179f, Y = 192f, W = 420f, Id = 3 },  // A / ←
            new Slot { X = 179f, Y = 254f, W = 420f, Id = 4 },  // D / →
            new Slot { X = 223f, Y = 334f, W = 350f, Id = 5 },  // J / Space
            new Slot { X = 200f, Y = 396f, W = 380f, Id = 6 },  // H / Esc

            // 中列：镜头 + 单键
            new Slot { X = 879f, Y = 68f, W = 290f, Id = 7 },   // Shift+↑
            new Slot { X = 879f, Y = 130f, W = 290f, Id = 8 },  // Shift+↓
            new Slot { X = 879f, Y = 192f, W = 290f, Id = 9 },  // Shift+←
            new Slot { X = 879f, Y = 254f, W = 290f, Id = 10 }, // Shift+→
            new Slot { X = 764f, Y = 316f, W = 420f, Id = 11 }, // R
            new Slot { X = 764f, Y = 398f, W = 420f, Id = 12 }, // Q
            new Slot { X = 764f, Y = 460f, W = 420f, Id = 13 }, // P
            new Slot { X = 764f, Y = 522f, W = 420f, Id = 14 }, // K
            new Slot { X = 764f, Y = 584f, W = 420f, Id = 15 }, // L

            // 右列：菜单（X = 键帽右边界 + 30）
            new Slot { X = 1379f, Y = 68f, W = 380f, Id = 16 },  // V
            new Slot { X = 1379f, Y = 130f, W = 380f, Id = 17 }, // C
            new Slot { X = 1379f, Y = 192f, W = 380f, Id = 18 }, // I
            new Slot { X = 1379f, Y = 254f, W = 380f, Id = 19 }, // E
            new Slot { X = 1379f, Y = 316f, W = 380f, Id = 20 }, // U
            new Slot { X = 1379f, Y = 440f, W = 380f, Id = 21 }, // H（虚线以下）
            new Slot { X = 1379f, Y = 502f, W = 380f, Id = 22 }  // O
        };

        private Texture2D _img;
        private bool _imgTried;
        private GUIStyle _stTitle, _stState, _stText;

        private bool _inVehicle;
        private bool _inWar;
        private int _sig = -1;
        private float _panelW;
        private float _panelH;

        private void Start()
        {
            // 这一段不占键位：跟着 F1 面板一起出现
            MxHotkey.RegisterPassive("MMXR 按键提示", "keypanel.panel", "原版按键图", "并进 F1 面板顶部，随 F1 一起显示");
            MxHotkey.AddPanelBlock(this);
        }

        private void Update()
        {
            // 只在 F1 面板展开时维护内容：收起时不查 GameManager
            if (!MxHotkey.PanelOpen) { return; }

            var veh = false;
            var war = false;
            var alive = false;
            try
            {
                var leader = Singleton<GameManager>.Instance.GetLeaderHumanEntity();
                if (leader != null)
                {
                    alive = true;
                    veh = leader.IsRiding;
                    war = BattleManager.IsInWar;
                }
            }
            catch
            {
                alive = false;
            }

            var sig = alive ? ((veh ? 1 : 0) + (war ? 2 : 0) + 4) : 0;
            if (sig != _sig)
            {
                _sig = sig;
                _inVehicle = veh;
                _inWar = war;
            }
        }

        // ---------- 文字 ----------

        /// <summary>每个槽位写什么：车载与步行两套，战斗里多一条逃跑。</summary>
        private string LabelOf(int id)
        {
            switch (id)
            {
                case 1: return _inVehicle ? "加速" : "前进";
                case 2: return _inVehicle ? "刹车" : "后退";
                case 3: return _inVehicle ? "左转" : "左移";
                case 4: return _inVehicle ? "右转" : "右移";
                case 5: return "交互 / 决定";
                case 6: return "取消 / 返回";
                case 7: return "镜头上";
                case 8: return "镜头下";
                case 9: return "镜头左";
                case 10: return "镜头右";
                case 11: return "镜头回中";
                case 12: return "-"; // 原版：Q（快照里没有对应动作，只标一道横线不猜）
                case 13: return _inVehicle ? "刹车" : "步行 / 奔跑";
                case 14: return _inVehicle ? "炮塔左转" : "瞄准缩小";
                case 15: return _inVehicle ? "炮塔右转" : "瞄准放大";
                case 16: return "主菜单";
                case 17: return "系统菜单";
                case 18: return "行动菜单";
                case 19: return "乘降菜单";
                case 20: return "换人";
                case 21: return _inWar ? "逃跑开关" : "-";
                case 22: return _inVehicle ? "加速" : "行动说明";
                default: return "";
            }
        }

        // ---------- 作为 F1 面板的一块 ----------

        /// <summary>排最前：原版按键是底子，插件的键位表接在下面。</summary>
        public int Order { get { return 0; } }

        public float MeasureWidth(float width)
        {
            EnsureGui();
            if (!EnsureImage()) { return 0f; }
            _panelW = width;
            _panelH = HeaderH + ImgH * ((width - PanelPad * 2f) / ImgW) + 6f;
            return _panelH;
        }

        public void Draw(Rect area)
        {
            if (!EnsureImage()) { return; }
            var wide = area.width - PanelPad * 2f;
            var s = wide / ImgW;
            if (s <= 0f) { return; }

            // 左侧情境色条：战车橙 / 步行绿，与 F1 面板里其他区块同一套语义
            GUI.DrawTexture(new Rect(area.x, area.y, 3f, area.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, false, 0f,
                _inVehicle ? new Color(0.86f, 0.62f, 0.28f, 0.95f) : new Color(0.42f, 0.78f, 0.55f, 0.95f), 0f, 0f);

            GUI.Label(new Rect(area.x + PanelPad, area.y + 6f, 200f, 22f), "原版按键", _stTitle);

            _stState.normal.textColor = _inVehicle
                ? new Color(0.96f, 0.72f, 0.36f, 1f)
                : new Color(0.50f, 0.88f, 0.64f, 1f);
            GUI.Label(new Rect(area.x + area.width - 178f, area.y + 6f, 166f, 22f),
                _inVehicle ? (_inWar ? "战车 · 战斗中" : "战车") : (_inWar ? "步行 · 战斗中" : "步行"), _stState);

            GUI.DrawTexture(new Rect(area.x + PanelPad, area.y + 31f, area.width - PanelPad * 2f, 1f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(1f, 1f, 1f, 0.18f), 0f, 0f);

            // 原版键帽图整张贴上去：键帽位置、黑条、行距都照原版，效果等于游戏自己的操作说明页
            var imgX = area.x + PanelPad;
            var img = new Rect(imgX, area.y + HeaderH, wide, ImgH * s);
            GUI.color = Color.white;
            GUI.DrawTexture(img, _img, ScaleMode.StretchToFill, true);

            // 黑条上补中文功能名：字号钉死 RenderPx（见常量注释），不随面板缩放
            _stText.fontSize = RenderPx;
            var h = RowH * s;
            for (var i = 0; i < Slots.Length; i++)
            {
                var text = LabelOf(Slots[i].Id);
                if (string.IsNullOrEmpty(text)) { continue; }
                var r = new Rect(imgX + Slots[i].X * s, img.y + (Slots[i].Y - RowH * 0.5f) * s,
                    Slots[i].W * s, h);
                // 逐字自绘（字距、描边都在 DrawSlotText 里）；「-」= 该格没有动作，画淡不抢眼
                DrawSlotText(text, r, text == "-" ? new Color(1f, 1f, 1f, 0.30f) : Color.white);
            }
            GUI.color = Color.white;
        }

        /// <summary>
        /// 逐字画。这个字库对个别汉字的 advance 不准（「上」「下」会凭空多出半个字宽），
        /// 用 Label 整串排版就会出现「镜头　上」这种断口，所以按字号自己步进，间距全由我们定。
        /// 全角按 1 个字宽、半角按 0.56、空格 0.5，够这几条固定文案用。
        /// </summary>
        private void DrawSlotText(string text, Rect r, Color ink)
        {
            var cw = (float)RenderPx;
            var x = r.x;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (ch == ' ')
                {
                    x += cw * 0.5f;
                    continue;
                }
                var w = ch < 0x2E80 ? cw * 0.56f : cw;
                var g = new Rect(x, r.y, w + 2f, r.height);
                if (text != "-")
                {
                    // 左右各偏一像素再压一遍黑，笔画才不至于在描边下虚掉
                    GUI.color = new Color(0f, 0f, 0f, 0.85f);
                    GUI.Label(new Rect(g.x + 1f, g.y + 1f, g.width, g.height), ch.ToString(), _stText);
                    GUI.Label(new Rect(g.x - 1f, g.y + 1f, g.width, g.height), ch.ToString(), _stText);
                }
                GUI.color = ink;
                GUI.Label(g, ch.ToString(), _stText);
                x += w * 1.02f;
            }
            GUI.color = Color.white;
        }

        // ---------- 资源 ----------

        /// <summary>原版按键图编在 dll 里，第一次用到时解一张 Texture2D，之后复用。</summary>
        private bool EnsureImage()
        {
            if (_img != null) { return true; }
            if (_imgTried) { return false; }
            _imgTried = true;
            try
            {
                using (Stream st = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("MMXR.KeyHints.keystrip.png"))
                {
                    if (st == null)
                    {
                        MxLog.W("原版按键图：嵌入资源缺失");
                        return false;
                    }
                    var bytes = new byte[st.Length];
                    var read = 0;
                    while (read < bytes.Length)
                    {
                        var n = st.Read(bytes, read, bytes.Length - read);
                        if (n <= 0) { break; }
                        read += n;
                    }
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!tex.LoadImage(bytes))
                    {
                        MxLog.W("原版按键图：PNG 解码失败");
                        return false;
                    }
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    _img = tex;
                }
                MxLog.I("原版按键图 已载入 " + _img.width + "x" + _img.height);
                return true;
            }
            catch (Exception e)
            {
                MxLog.E("原版按键图 载入失败：" + e.Message);
                return false;
            }
        }

        private void EnsureGui()
        {
            // 标题/状态行跟面板表格同一字体；键帽文字在 ApplyTextFont 里另用自己的实例
            var baseFont = GUI.skin != null ? GUI.skin.font : null;

            if (_stTitle != null) { return; }

            _stTitle = new GUIStyle(GUI.skin.label);
            _stTitle.font = baseFont;
            _stTitle.fontSize = 15;
            _stTitle.wordWrap = false;
            _stTitle.normal.textColor = new Color(0.96f, 0.96f, 0.96f, 1f);

            _stState = new GUIStyle(_stTitle);
            _stState.alignment = TextAnchor.MiddleRight;

            _stText = new GUIStyle(GUI.skin.label);
            _stText.font = baseFont;
            _stText.fontSize = 16;
            _stText.wordWrap = false;
            _stText.alignment = TextAnchor.MiddleLeft;
            _stText.normal.textColor = new Color(0.93f, 0.94f, 0.96f, 1f);
        }
    }
}

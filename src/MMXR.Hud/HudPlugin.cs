using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 纯 HUD 插件：敌人信息卡 + 常驻距离 + 小地图敌人标记 + 队友箭头 + 小地图实心。
    /// 不碰任何游戏状态，坏了只影响显示，跟车辆逻辑完全解耦。
    /// 热键由 MxHotkey 统一分配（默认 F2 敌人信息三档、F3 小地图三档）。
    /// </summary>
    [BepInPlugin(MxId.Hud, "MMXR 信息界面", MxVersion.Value)]
    public class HudPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly List<Type> Pending = new List<Type>();

        // 消费者标签：只影响日志与面板文字，改字不改结构
        private const string BarConsumer = "信息界面·血条";
        internal const string MinimapConsumer = "信息界面·小地图";
        private const string TagConsumer = "信息界面·距离";
        /// <summary>敌人信息档位：0 仅距离（默认）、1 不显示、2 信息卡（面板血条不含数值）、3 全部。</summary>
        internal static int Mode = 0;

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 信息界面", Config);
            MxDeps.RequireShared("MMXR 信息界面", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.Hud, "MMXR 信息界面", Info.Metadata.Version.ToString(), "信息卡、距离、小地图与属性图标");
            Harmony = new Harmony(MxId.Hud);
            // 商店排序记忆启动期就挂：它只认 ItemMenu 里的列表，别的清单（图鉴、合成）一律不管，
            // 所以不需要等进图。挂在 Awake 里可以保证进图后第一次打开商店就一定生效。
            SortMemory.Install(Harmony);
            // 多态声明：插件自己说清有几档、每档叫什么，面板直接显示 [档位名]
            MxHotkey.RegisterCycle("MMXR 信息界面", "unitinfo.mode", "敌人信息",
                new string[] { "距离", "不显示", "信息卡", "全部" }, KeyCode.F2, false,
                "F2 四档循环：距离 / 不显示 / 信息卡（血条无数字） / 全部（含血量数值），默认距离", 10);
            MxHotkey.RegisterCycle("MMXR 信息界面", "unitinfo.minimap", "小地图",
                new string[] { "原版", "实心", "隐藏" }, KeyCode.F3, false,
                "F3 三档循环：原版 / 实心（去半透明） / 隐藏", 10);
            // 介入层：这两个是游戏里随手切的显示档，不必先开 F1 面板
            MxHotkey.SetAlways("unitinfo.mode", true);
            MxHotkey.SetAlways("unitinfo.minimap", true);
            // 敌人清单登记成共享库服务：信息显示切到「不显示」时两个消费者都释放，扫描随之停掉
            MxService.Provide(MxService.EnemyTargets, "MMXR 信息界面", "敌人目标",
                "全场景敌人清单（1 Hz 扫描），血条与距离标签共用");
            // 小地图图标常驻：敌人图标与队友箭头都要这两份数据，不随信息显示档位停
            MxService.Demand(MxService.EnemyTargets, MinimapConsumer);
            MxService.Demand(MxService.WorldVehicles, MinimapConsumer);
            Mode = 0;
            ApplyMode(false);
            MxHotkey.SetState("unitinfo.minimap", PatchMiniMapSolid.Mode);
            // Loading/读图期间所有常驻面板一起收起来：判据放在 HUD 插件里，其它插件只需要问 MxUiGate
            MxUiGate.SetProbe(IsLoading);
            MxPatches.PatchWhenReady(Harmony, GetType().Assembly, "HUD", Pending, InMap);
        }

        /// <summary>进图判据：有主角实体才说明进了场景，标题/读图期不挂 HUD 补丁。</summary>
        private static bool InMap()
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                return gm != null && gm.GetLeaderHumanEntity() != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>游戏的 LoadingPanel 只在读图时 Show（GameObject 激活），其余时间 Hide。</summary>
        private static bool IsLoading()
        {
            try
            {
                LoadingPanel lp = Singleton<LoadingPanel>.Instance;
                return lp != null && lp.gameObject.activeInHierarchy;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Update()
        {

            // 键位由快捷键中心统一分配，这里只问"这一帧按了没有"
            if (MxHotkey.Pressed("unitinfo.mode"))
            {
                Mode = (Mode + 1) % 4;
                ApplyMode(true);
            }
            if (MxHotkey.Pressed("unitinfo.minimap"))
            {
                int mode = PatchMiniMapSolid.Cycle();
                MxHotkey.SetState("unitinfo.minimap", mode);
                MxLog.I("小地图 档位：" + PatchMiniMapSolid.ModeName(mode));
            }
            // 准星目标只挑一次，血条与距离标签都读这一份
            HudAimTarget.Tick();
            EnemyHpBar.Tick();
            TargetDistanceTag.Tick();
            NativeEnemyInfoPanel.Tick();
            NativeKeyBar.Tick();
            PatchAutoAdvanceSystemMessage.Tick();
        }

        /// <summary>
        /// 四档：0 只显示距离（默认）、1 不显示、2 信息卡（血条不含数值）、3 全部（血条带数值）。
        /// 档位是单调叠加的，所以用 >= 判断：2、3 都要扫描与血条，只有 3 画数字。
        /// 距离优先，信息卡见到距离已在画就自己往下让，两个开关不再各自翻转。
        /// </summary>
        private static void ApplyMode(bool announce)
        {
            EnemyHpBar.Enabled = Mode >= 2;
            TargetDistanceTag.Enabled = Mode != 1;
            SyncServiceDemand();
            MxHotkey.SetState("unitinfo.mode", Mode);
            if (announce)
            {
                MxLog.I("敌人信息 档位：" + ModeName(Mode));
            }
        }

        /// <summary>把两个消费方的开关同步成服务引用计数；服务自己会按 0 → 停、>0 → 启 打日志。</summary>
        private static void SyncServiceDemand()
        {
            if (EnemyHpBar.Enabled)
            {
                MxService.Demand(MxService.EnemyTargets, BarConsumer);
            }
            else
            {
                MxService.Release(MxService.EnemyTargets, BarConsumer);
            }
            if (TargetDistanceTag.Enabled)
            {
                MxService.Demand(MxService.EnemyTargets, TagConsumer);
            }
            else
            {
                MxService.Release(MxService.EnemyTargets, TagConsumer);
            }
        }

        private static string ModeName(int mode)
        {
            switch (mode)
            {
                case 0: return "距离";
                case 1: return "不显示";
                case 2: return "信息卡（血条无数字）";
                default: return "全部（信息卡+距离+血量数值）";
            }
        }

        private void OnGUI()
        {
            // 血条是纯展示，只画 Repaint 这一遍
            if (Event.current.type != EventType.Repaint) { return; }
            // 拍照模式要干净画面：这里画的血条与数字走 IMGUI，不受 Canvas 隐藏影响，得自己收手
            if (MxUiGate.Hidden || MxUiGate.PhotoMode) { return; }
            // 距离先画（它优先）；敌人信息只走原版大面板，旧 IMGUI 小卡不再回退
            TargetDistanceTag.Draw();
            DrawPanelHpBar();
        }

        private static Texture2D _barTex;

        private static Texture2D BarTex()
        {
            if (_barTex == null)
            {
                _barTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _barTex.SetPixel(0, 0, Color.white);
                _barTex.Apply();
                _barTex.hideFlags = HideFlags.HideAndDontSave;
            }
            return _barTex;
        }

        /// <summary>
        /// 把血量条画进原版信息面板底部那条空白带（描述与耐性下面、面板下沿之上）。
        /// 位置和尺寸全部按面板实际屏幕矩形等比算，换分辨率/改面板缩放都跟着走。
        /// 面板自己没有血条，也不画血量数字，所以这里补「条 + 数字」两样。
        /// </summary>
        private static void DrawPanelHpBar()
        {
            if (!EnemyHpBar.Enabled || !NativeEnemyInfoPanel.Ready)
            {
                return;
            }
            Rect panel;
            if (!NativeEnemyInfoPanel.TryGetPanelScreenRect(out panel))
            {
                return;
            }
            EnemyBrain brain = NativeEnemyInfoPanel.Target;
            if (brain == null)
            {
                return;
            }
            EnemyEntity e = null;
            try
            {
                e = brain.GetEntity();
            }
            catch (Exception)
            {
            }
            if (e == null || e.HpMax <= 0)
            {
                return;
            }
            float alpha = Mathf.Clamp01(NativeEnemyInfoPanel.Alpha);
            if (alpha <= 0.01f)
            {
                return;
            }

            // 面板画布是 560×588；空带在耐性/状态栏下方、面板底边之上（实测 531~585）。
            // 三行排下来：招式属性图标（529~561）→ 血条（562~583）→ 数字跟图标同一行右对齐。
            float barW = panel.width * (470f / 560f);
            float barH = Mathf.Max(4f, panel.height * (21f / 588f));
            float barX = panel.x + (panel.width - barW) * 0.5f;
            float barY = panel.y + panel.height * (562f / 588f);
            float pct = Mathf.Clamp01((float)e.Hp / Mathf.Max(1, e.HpMax));

            Texture2D tex = BarTex();
            Color old = GUI.color;
            GUI.depth = 1;

            // 外框压一圈暗边，满血的白条不会和面板底色糊在一起
            GUI.color = new Color(0f, 0f, 0f, 0.65f * alpha);
            GUI.DrawTexture(new Rect(barX - 1f, barY - 1f, barW + 2f, barH + 2f), tex);
            GUI.color = new Color(0f, 0f, 0f, 0.55f * alpha);
            GUI.DrawTexture(new Rect(barX, barY, barW, barH), tex);
            GUI.color = new Color(0.92f, 0.93f, 0.95f, 0.9f * alpha);
            GUI.DrawTexture(new Rect(barX, barY, barW * pct, barH), tex);
            // 已损失的那一段压一层暗红，方便一眼看出掉了多少
            if (pct < 0.999f)
            {
                GUI.color = new Color(0.55f, 0.12f, 0.12f, 0.55f * alpha);
                GUI.DrawTexture(new Rect(barX + barW * pct, barY, barW * (1f - pct), barH), tex);
            }
            GUI.color = old;

            // 血条上方那一行：这只怪配置里有哪些非物理属性的招式，只画图标、最多三个、不写字。
            // 图标边长直接取原版耐性图标的实测尺寸（_iconBlue[0]），不额外缩小。
            float rowTop = panel.y + panel.height * (529f / 588f);
            float rowH2 = panel.height * (32f / 588f);
            float designIcon = NativeEnemyInfoPanel.AttrIconDesignSize();
            float icon = designIcon > 0f ? panel.height * (designIcon / 588f) : panel.height * (30f / 588f);
            float gap = icon * 0.3f;
            int[] attack = EnemyHpBar.AttackIcons(e);
            if (attack.Length > 0)
            {
                float iy = rowTop + (rowH2 - icon) * 0.5f;
                float ix = barX + panel.width * (6f / 560f);
                GUI.color = new Color(0.88f, 0.91f, 0.96f, 0.9f * alpha);
                for (int i = 0; i < attack.Length; i++)
                {
                    GUI.DrawTexture(new Rect(ix, iy, icon, icon), AttributeIcons.Get(attack[i]), ScaleMode.ScaleToFit);
                    ix += icon + gap;
                }
            }

            // 当前血量数字压在条上，不做右侧独立块：字色随条的填充翻转，
            // 亮条上（pct≥0.5，字心落在白色填充里）用深字 + 淡白边，暗条上用亮字 + 黑边。
            // 只有第 4 档（全部）画数字，第 3 档（信息卡）只有条与图标。
            if (Mode >= 3)
            {
                GUIStyle st = HpTextStyle(panel.height * (16f / 588f));
                Rect numR = new Rect(barX, barY, barW, barH);
                string num = Mathf.RoundToInt(Mathf.Max(0f, e.Hp)).ToString()
                    + " / " + Mathf.RoundToInt(Mathf.Max(0f, e.HpMax)).ToString();
                bool onWhite = pct >= 0.5f;
                Color halo = onWhite
                    ? new Color(1f, 1f, 1f, 0.32f * alpha)
                    : new Color(0f, 0f, 0f, 0.8f * alpha);
                Color glyph = onWhite
                    ? new Color(0.08f, 0.09f, 0.11f, 0.96f * alpha)
                    : new Color(0.96f, 0.97f, 0.99f, 0.95f * alpha);
                GUI.color = halo;
                GUI.Label(new Rect(numR.x - 1f, numR.y - 1f, numR.width, numR.height), num, st);
                GUI.Label(new Rect(numR.x + 1f, numR.y + 1f, numR.width, numR.height), num, st);
                GUI.color = glyph;
                GUI.Label(numR, num, st);
                GUI.color = old;
            }
        }

        private static GUIStyle _hpText;

        private static GUIStyle HpTextStyle(float px)
        {
            if (_hpText == null)
            {
                _hpText = new GUIStyle(GUI.skin.label);
                _hpText.alignment = TextAnchor.MiddleCenter;
                _hpText.padding = new RectOffset(0, 0, 0, 0);
                _hpText.fontStyle = FontStyle.Bold;
                try
                {
                    _hpText.font = Font.CreateDynamicFontFromOSFont(
                        new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Meiryo", "Yu Gothic UI", "MS Gothic" }, 12);
                }
                catch (Exception)
                {
                }
            }
            _hpText.fontSize = Mathf.Max(10, Mathf.RoundToInt(px));
            return _hpText;
        }

        private void OnDestroy()
        {
            try
            {
                if (Harmony != null)
                {
                    Harmony.UnpatchSelf();
                }
            }
            catch (Exception)
            {
            }
            MxService.Release(MxService.EnemyTargets, BarConsumer);
            MxService.Release(MxService.EnemyTargets, TagConsumer);
            MxService.Release(MxService.EnemyTargets, MinimapConsumer);
            MxService.Release(MxService.WorldVehicles, MinimapConsumer);
            PatchMiniMapEnemyIcons.Cleanup();
            PatchMiniMapPartyIcons.Cleanup();
            TargetDistanceTag.Reset();
            HudAimTarget.Reset();
            NativeEnemyInfoPanel.Reset();
            NativeKeyBar.Reset();
        }
    }
}

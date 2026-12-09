using System.Collections.Generic;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Library;
using Mm24f.Master;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 准星指着的那只敌人头顶一张小信息卡：名字 + 血条 + 五项属性耐性 + 距离档 + 敌对状态。
    /// 数据口径跟游戏自己的敌人信息面板（ActionMenuInfomation）一致：
    ///   耐性取 FireResistance/LightningResistance/SonicResistance/ColdResistance/BeamResistance，
    ///   条长 = clamp(-耐性 / PARAMETER_MAX_RESISTANCE, 0, 1)（越弱条越长），
    ///   < ATTRIBUTE_EFFECTIVE_ENEMY_RED 标红，< ATTRIBUTE_EFFECTIVE_ENEMY_BLUE 标蓝；
    ///   Range 按玩家到敌人的距离分 Near(&lt;11m) / Medium(&lt;51m) / Distant；
    ///   Condition = 战斗中或警戒等级>0 为 Hostile，否则 Non-hostile。
    /// 只有被准星指着时才出现，移开 1.5 s 淡出，不做常驻 HUD。
    /// </summary>
    internal static class EnemyHpBar
    {
        private static EnemyBrain _target;
        private static float _showUntil;
        private static Texture2D _white;
        private static GUIStyle _label;
        private static GUIStyle _name;
        private static GUIStyle _hpText;
        private static GUIStyle _row;
        private static Font _font;
        private static GUIStyle _foot;
        private static readonly Dictionary<int, float> _topCache = new Dictionary<int, float>();
        // 每只怪配了哪些非物理属性招式：按 EnemyId 缓存一次，招式表是只读的，不必每帧重算
        private static readonly Dictionary<string, int[]> _attackCache = new Dictionary<string, int[]>();
        // 每帧都在画的字符串：血条文字按 hp 变化缓存，数字走 -200..200 的查表
        private static string _hpTextCached;
        private static int _hpTextHp = int.MinValue;
        private static int _hpTextMax = int.MinValue;
        private static readonly string[] _numText = BuildNumText();
        // 样式是按当前缩放建的，缩放一变整批作废重建
        private static float _builtS = -1f;

        private static string[] BuildNumText()
        {
            string[] a = new string[401];
            for (int i = 0; i < a.Length; i++)
            {
                a[i] = (i - 200).ToString();
            }
            return a;
        }

        private static string NumText(int v)
        {
            return (v >= -200 && v <= 200) ? _numText[v + 200] : v.ToString();
        }

        private static string HpText(EnemyEntity e)
        {
            if (e.Hp != _hpTextHp || e.HpMax != _hpTextMax)
            {
                _hpTextHp = e.Hp;
                _hpTextMax = e.HpMax;
                _hpTextCached = e.Hp + " / " + e.HpMax;
            }
            return _hpTextCached;
        }
        private static readonly Dictionary<int, float> _topStamp = new Dictionary<int, float>();

        private static readonly List<int> _pruneScratch = new List<int>();

        private static void PruneTop()
        {
            _pruneScratch.Clear();
            float now = Time.unscaledTime;
            foreach (KeyValuePair<int, float> kv in _topStamp)
            {
                if (now - kv.Value > 30f)
                {
                    _pruneScratch.Add(kv.Key);
                }
            }
            for (int i = 0; i < _pruneScratch.Count; i++)
            {
                _topStamp.Remove(_pruneScratch[i]);
                _topCache.Remove(_pruneScratch[i]);
            }
            _pruneScratch.Clear();
        }

        private const float CardW = 184f;
        private const float BarH = 5f;
        private const float RowH = 12f;

        internal static bool Enabled = true;

        // 玩家脑与 IsInsight 遮挡判定都挪进 HudAimTarget 了（含标题画面的重试退避），这里不再留一份。

        /// <summary>
        /// 目标由 <see cref="HudAimTarget"/> 每帧统一挑一次，锥角、距离阈值都与距离标签共用
        /// （AimTargetDeg / AimTargetRange），这里只负责 1.5 s 停留和把目标转给原版信息面板。
        /// </summary>
        internal static void Tick()
        {
            if (!Enabled || MxTuning.Get("EnemyHpBar", 1f) < 0.5f)
            {
                _target = null;
                NativeEnemyInfoPanel.SetTarget(null);
                return;
            }

            EnemyBrain found = HudAimTarget.Available ? HudAimTarget.Brain : null;

            _target = found;
            NativeEnemyInfoPanel.SetTarget(found);
            if (found != null)
            {
                _showUntil = Time.unscaledTime + 1.5f;
            }
        }

        internal static void Draw()
        {
            if (_target == null || Time.unscaledTime > _showUntil)
            {
                return;
            }
            EnemyBrain b = _target;
            if (b == null || !b.isActiveAndEnabled)
            {
                _target = null;
                return;
            }
            EnemyEntity e = b.GetEntity();
            if (e == null || e.Hp <= 0)
            {
                _target = null;
                return;
            }
            Camera cam = Cam();
            if (cam == null)
            {
                return;
            }
            float alpha = Mathf.Clamp01((_showUntil - Time.unscaledTime) / 0.3f);
            if (alpha <= 0f)
            {
                return;
            }
            Vector3 anchor = new Vector3(b.transform.position.x, TopY(b) + 0.9f, b.transform.position.z);
            Vector3 sp = cam.WorldToScreenPoint(anchor);
            if (sp.z <= 0f)
            {
                return;
            }
            float cx = sp.x;
            float bottom = Screen.height - sp.y;

            // 原生界面按 1920×1080 放大，自绘卡片得跟同一套比例，否则换分辨率就和原生 UI 错位
            float s = MxUi.Scale;
            EnsureStyles(s);
            int[] atkIcons = AttackIcons(e);

            float cardW = MxUi.Px(CardW);
            float barH = MxUi.Px(BarH);
            float rowH = MxUi.Px(RowH);
            float nameH = MxUi.Px(15f);
            float hpLineH = barH + MxUi.Px(15f);
            float attackH = atkIcons.Length > 0 ? rowH : 0f;
            float resistH = 5f * rowH;
            float footH = MxUi.Px(13f);
            float cardH = nameH + hpLineH + attackH + resistH + footH + MxUi.Px(6f);
            float left = cx - cardW * 0.5f;
            float top = bottom - cardH;
            // 距离优先：优先把卡片贴到数字上方；上方放不下才退到下方，都不行就贴屏幕上沿
            if (TargetDistanceTag.Showing)
            {
                float above = TargetDistanceTag.Top - cardH - MxUi.Px(3f);
                if (above >= MxUi.Px(2f))
                {
                    top = Mathf.Min(top, above);
                }
                else
                {
                    float below = TargetDistanceTag.Bottom + MxUi.Px(3f);
                    if (below <= Screen.height - cardH - MxUi.Px(2f))
                    {
                        top = Mathf.Max(top, below);
                    }
                }
            }
            top = Mathf.Max(MxUi.Px(2f), Mathf.Min(top, Screen.height - cardH - MxUi.Px(2f)));

            Texture2D tex = Tex();
            GUI.depth = 1;
            Color old = GUI.color;

            // 背板：淡黑圆角感靠两层矩形做出来，不加边框线，避免抢视线
            GUI.color = new Color(0f, 0f, 0f, 0.42f * alpha);
            GUI.DrawTexture(new Rect(left - MxUi.Px(4f), top - MxUi.Px(3f), cardW + MxUi.Px(8f), cardH + MxUi.Px(6f)), tex);
            GUI.color = new Color(0f, 0f, 0f, 0.30f * alpha);
            GUI.DrawTexture(new Rect(left - MxUi.Px(2f), top - MxUi.Px(1f), cardW + MxUi.Px(4f), cardH + MxUi.Px(2f)), tex);

            // 名字
            GUI.color = new Color(0.94f, 0.95f, 0.97f, alpha);
            GUI.Label(new Rect(left, top, cardW, nameH), e.MasterData.Name, NameStyle());

            float y = top + nameH;

            // 血条
            float pct = Mathf.Clamp01((float)e.Hp / Mathf.Max(1, e.HpMax));
            GUI.color = new Color(0f, 0f, 0f, 0.7f * alpha);
            GUI.DrawTexture(new Rect(left, y, cardW, barH), tex);
            GUI.color = new Color(0.92f, 0.93f, 0.95f, 0.92f * alpha);
            GUI.DrawTexture(new Rect(left, y, cardW * pct, barH), tex);
            GUI.color = new Color(0.92f, 0.93f, 0.95f, 0.9f * alpha);
            // 数字不再压在白色填充条上，改到条下面一行，避免白底白字
            GUI.Label(new Rect(left + MxUi.Px(1f), y + barH + MxUi.Px(1f), cardW - MxUi.Px(2f), MxUi.Px(12f)), HpText(e), HpTextStyle());
            y += hpLineH + MxUi.Px(3f);

            // 血条正下方一行：这只怪配了哪些非物理属性的招式（最多三个图标，不写字）
            AttackRow(tex, left, ref y, atkIcons, rowH, s, alpha);

            // 五项耐性：条越长为越弱
            int maxRes = Const.GetInt("PARAMETER_MAX_RESISTANCE");
            int redAt = Const.GetInt("ATTRIBUTE_EFFECTIVE_ENEMY_RED");
            int blueAt = Const.GetInt("ATTRIBUTE_EFFECTIVE_ENEMY_BLUE");
            ResistRow(tex, left, ref y, 0, e.FireResistance, maxRes, redAt, blueAt, alpha, s, cardW, rowH);
            ResistRow(tex, left, ref y, 1, e.LightningResistance, maxRes, redAt, blueAt, alpha, s, cardW, rowH);
            ResistRow(tex, left, ref y, 2, e.SonicResistance, maxRes, redAt, blueAt, alpha, s, cardW, rowH);
            ResistRow(tex, left, ref y, 3, e.ColdResistance, maxRes, redAt, blueAt, alpha, s, cardW, rowH);
            ResistRow(tex, left, ref y, 4, e.BeamResistance, maxRes, redAt, blueAt, alpha, s, cardW, rowH);

            // 原版这两栏的标题（Range / Condition）不画，只留带色的值和状态。
            // 数字距离只留在头顶常驻标签和炮镜里，卡片不重复：卡片本身按原版面板的字段走
            // （Range 用表面距分档，Condition 用交战/警戒等级）。
            float dist = NativeDistance(b);
            string range = RangeText(dist);
            string cond = ConditionText(b);
            GUIStyle fs = FootStyle();

            GUI.color = new Color(255f / 255f, 190f / 255f, 0f, alpha);      // 琥珀色：Near/Medium/Distant
            GUI.Label(new Rect(left, y + MxUi.Px(1f), MxUi.Px(84f), MxUi.Px(12f)), range, fs);

            GUI.color = new Color(255f / 255f, 76f / 255f, 74f / 255f, alpha);  // 原版面板的红：Hostile / Non-hostile
            GUI.Label(new Rect(left + MxUi.Px(88f), y + MxUi.Px(1f), cardW - MxUi.Px(88f), MxUi.Px(12f)), cond, fs);

            GUI.color = old;
        }

        private static void ResistRow(Texture2D tex, float left, ref float y, int icon, int value, int max, int redAt, int blueAt, float alpha, float s, float cardW, float rowH)
        {
            float pctRes = Mathf.Clamp01((float)(-value) / Mathf.Max(1, max));
            Color ink;
            Texture2D glyph = AttributeIcons.Get(icon);
            if (value < redAt)
            {
                // 原版 UiUtils.ColorType.RED：255,141,141
                ink = new Color(1f, 141f / 255f, 141f / 255f, alpha);
            }
            else if (value < blueAt)
            {
                // 原版 UiUtils.ColorType.BLUE：124,242,255
                ink = new Color(124f / 255f, 242f / 255f, 1f, alpha);
            }
            else
            {
                ink = new Color(1f, 1f, 1f, alpha);
            }
            float iconSize = MxUi.Px(11f);
            GUI.color = ink;
            GUI.DrawTexture(new Rect(left, y - MxUi.Px(1f), iconSize, iconSize), glyph, ScaleMode.ScaleToFit);
            float nx = left + iconSize + MxUi.Px(4f);
            float nameW = MxUi.Px(44f);
            GUI.Label(new Rect(nx, y - MxUi.Px(1f), nameW, rowH + MxUi.Px(2f)), NameOf(icon), RowStyle());
            float bx = nx + nameW;
            float bw = cardW - (bx - left) - MxUi.Px(24f);
            GUI.color = new Color(0f, 0f, 0f, 0.55f * alpha);
            GUI.DrawTexture(new Rect(bx, y + MxUi.Px(2f), bw, MxUi.Px(4f)), tex);
            GUI.color = ink;
            GUI.DrawTexture(new Rect(bx, y + MxUi.Px(2f), bw * pctRes, MxUi.Px(4f)), tex);
            GUI.Label(new Rect(bx + bw + MxUi.Px(4f), y - MxUi.Px(1f), MxUi.Px(22f), rowH + MxUi.Px(2f)), NumText(value), BarStyle());
            y += rowH;
        }

        /// <summary>
        /// 血条正下方那一行：只画图标，不写字、不带「攻」前缀。
        /// 纯物理的怪返回空数组，那一行整行不占高度（见 Draw 里的 attackH）。
        /// </summary>
        private static void AttackRow(Texture2D tex, float left, ref float y, int[] icons, float rowH, float s, float alpha)
        {
            if (icons == null || icons.Length == 0)
            {
                return;
            }
            float size = MxUi.Px(11f);
            float gap = MxUi.Px(4f);
            float x = left;
            // 中性白、比抗性行略淡：位置和颜色都跟下方五根耐性区分开，不会被当成耐性
            GUI.color = new Color(0.86f, 0.88f, 0.92f, 0.85f * alpha);
            for (int i = 0; i < icons.Length; i++)
            {
                GUI.DrawTexture(new Rect(x, y + MxUi.Px(1f), size, size), AttributeIcons.Get(icons[i]), ScaleMode.ScaleToFit);
                x += size + gap;
            }
            y += rowH;
        }

        /// <summary>
        /// 这只怪配了哪些非物理属性的招式，按 EnemyId 缓存。
        /// 数据链：EnemyEntity.MasterData.EnemyActIds → MasterManager.EnemyActs.Find(id).AttackAttribute。
        /// 只统计「配置里有哪些」，不是这一击会放什么：actPattern 在表里只是个枚举名，算不出权重。
        /// </summary>
        private static int[] AttackIcons(EnemyEntity e)
        {
            string key = e.EnemyId;
            int[] cached;
            if (!string.IsNullOrEmpty(key) && _attackCache.TryGetValue(key, out cached))
            {
                return cached;
            }
            int[] list = new int[3];
            int n = 0;
            try
            {
                MmEnemyAct acts = Singleton<MasterManager>.Instance.EnemyActs;
                var ids = e.MasterData.EnemyActIds;
                if (acts != null && ids != null)
                {
                    for (int i = 0; i < ids.Count; i++)
                    {
                        string actId = ids[i];
                        if (string.IsNullOrEmpty(actId))
                        {
                            continue;
                        }
                        MmEnemyAct.Param param = acts.Find(actId);
                        if (param == null)
                        {
                            continue;
                        }
                        int icon = AttackIconIndex((int)param.AttackAttribute);
                        if (icon < 0)
                        {
                            continue;
                        }
                        bool dup = false;
                        for (int j = 0; j < n; j++)
                        {
                            if (list[j] == icon)
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (dup)
                        {
                            continue;
                        }
                        list[n++] = icon;
                        if (n >= list.Length)
                        {
                            break;
                        }
                    }
                }
            }
            catch (System.Exception)
            {
            }
            int[] result = new int[n];
            System.Array.Copy(list, result, n);
            if (!string.IsNullOrEmpty(key))
            {
                _attackCache[key] = result;
            }
            return result;
        }

        /// <summary>
        /// AttackAttribute 枚举值 → AttributeIcons 下标。
        /// 枚举是 PHYSICAL=0, FIRE=1, BEAM=2, LIGHTNING=3, SONIC=4, COLD=5；
        /// 图标顺序是 火 0 / 电 1 / 音 2 / 冷 3 / 光 4。物理与即死没有图标，返回 -1。
        /// </summary>
        private static int AttackIconIndex(int attribute)
        {
            switch (attribute)
            {
                case 1:
                    return 0;
                case 3:
                    return 1;
                case 4:
                    return 2;
                case 5:
                    return 3;
                case 2:
                    return 4;
                default:
                    return -1;
            }
        }

        private static readonly string[] ResistMsgIds = { "ui_000_00_0030", "ui_000_00_0031", "ui_000_00_0032", "ui_000_00_0033", "ui_000_00_0034" };
        private static readonly string[] ResistFallback = { "Flame", "Electric", "Sonic", "Cold", "Beam" };

        /// <summary>取游戏本地化文案，读不到就退回英文，跟着游戏语言切换。</summary>
        private static string Msg(string id, string fallback)
        {
            try
            {
                string s = TextUtils.GetMessage(id);
                return string.IsNullOrEmpty(s) ? fallback : s;
            }
            catch (System.Exception)
            {
                return fallback;
            }
        }

        private static string NameOf(int icon)
        {
            int i = Mathf.Clamp(icon, 0, ResistFallback.Length - 1);
            return Msg(ResistMsgIds[i], ResistFallback[i]);
        }

        /// <summary>
        /// IMGUI 默认字体没有中日韩字形，切到中日韩语言时名字会变方块。
        /// 这里挂一份系统动态字体（雅黑/黑体/Meiryo），同时不影响英文。
        /// </summary>
        private static Font UiFont()
        {
            if (_font == null)
            {
                try
                {
                    _font = Font.CreateDynamicFontFromOSFont(
                        new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Meiryo", "Yu Gothic UI", "MS Gothic" }, 12);
                }
                catch (System.Exception)
                {
                    _font = null;
                }
            }
            return _font;
        }

        private static string RangeText(float d)
        {
            if (d < 11f)
            {
                return Msg("ui_340_00_0001", "Near");
            }
            return d < 51f ? Msg("ui_340_00_0002", "Medium") : Msg("ui_340_00_0003", "Distant");
        }

        private static Vector3 PlayerPos(EnemyBrain b)
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                if (gm != null)
                {
                    return gm.GetPlayerTransform().position;
                }
            }
            catch (System.Exception)
            {
            }
            return b.transform.position;
        }

        /// <summary>
        /// 炮镜 AimViewMarker 用的就是 Utils.GetCharaToCharaDistance：两角色的 magnitude 减去各自半径，
        /// 即"表面到表面"的米数，比中心距小一点。失败才退回中心距。
        /// </summary>
        private static float NativeDistance(EnemyBrain b)
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                if (gm != null)
                {
                    GameObject player = gm.GetPlayerTransform().gameObject;
                    if (player != null && b != null && b.gameObject != null)
                    {
                        float d = Utils.GetCharaToCharaDistance(player, b.gameObject);
                        return d < 0f ? 0f : d;
                    }
                }
            }
            catch (System.Exception)
            {
            }
            return Vector3.Distance(PlayerPos(b), b.transform.position);
        }

        private static string ConditionText(EnemyBrain b)
        {
            try
            {
                if (BattleManager.IsInWar)
                {
                    return Msg("ui_340_00_0004", "Hostile");
                }
                if (b.GetAi().CautionLevel > 0f)
                {
                    return Msg("ui_340_00_0004", "Hostile");
                }
            }
            catch (System.Exception)
            {
            }
            return Msg("ui_340_00_0005", "Non-hostile");
        }

        /// <summary>卡片挂在模型包围盒顶端上方，大小怪都不会压在身上。</summary>
        private static float TopY(EnemyBrain b)
        {
            int id = b.GetInstanceID();
            float cached;
            if (_topCache.TryGetValue(id, out cached))
            {
                float stamp;
                if (_topStamp.TryGetValue(id, out stamp) && Time.unscaledTime - stamp < 2f)
                {
                    return cached;
                }
            }
            float top = b.transform.position.y + 1.2f;
            Renderer[] rs = b.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] != null && rs[i].enabled)
                {
                    float y = rs[i].bounds.max.y;
                    if (y > top)
                    {
                        top = y;
                    }
                }
            }
            _topCache[id] = top;
            _topStamp[id] = Time.unscaledTime;
            // 敌人实例 id 只增不减，定期清掉 30 s 没再访问的键，避免字典无界增长
            if (_topStamp.Count > 512)
            {
                PruneTop();
            }
            return top;
        }

        private static Camera Cam()
        {
            CamController cc = Singleton<CamController>.Instance;
            return cc != null ? cc.Camera : null;
        }

        private static Texture2D Tex()
        {
            if (_white == null)
            {
                _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
                _white.hideFlags = HideFlags.HideAndDontSave;
            }
            return _white;
        }

        /// <summary>
        /// 缩放变了（窗口化切分辨率、切全屏）就把五个样式一起作废重建。
        /// 原来只在 null 时建一次，字号写死，换分辨率后字号永远停在旧值。
        /// </summary>
        private static void EnsureStyles(float s)
        {
            if (Mathf.Abs(_builtS - s) < 0.001f)
            {
                return;
            }
            _builtS = s;
            _name = null;
            _label = null;
            _row = null;
            _foot = null;
            _hpText = null;
        }

        private static GUIStyle NameStyle()
        {
            if (_name == null)
            {
                _name = new GUIStyle(GUI.skin.label);
                _name.fontSize = MxUi.Font(12f, 12);
                _name.alignment = TextAnchor.UpperLeft;
                _name.padding = new RectOffset(0, 0, 0, 0);
                _name.normal.textColor = Color.white;
                _name.font = UiFont();
                _name.fontStyle = FontStyle.Bold;
            }
            return _name;
        }

        private static GUIStyle BarStyle()
        {
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label);
                _label.fontSize = MxUi.Font(10f, 9);
                _label.alignment = TextAnchor.MiddleCenter;
                _label.padding = new RectOffset(0, 0, 0, 0);
                _label.normal.textColor = Color.white;
                _label.font = UiFont();
            }
            return _label;
        }

        private static GUIStyle RowStyle()
        {
            if (_row == null)
            {
                _row = new GUIStyle(GUI.skin.label);
                _row.fontSize = MxUi.Font(9f, 9);
                _row.alignment = TextAnchor.MiddleLeft;
                _row.padding = new RectOffset(0, 0, 0, 0);
                _row.normal.textColor = Color.white;
                _row.font = UiFont();
            }
            return _row;
        }

        private static GUIStyle FootStyle()
        {
            if (_foot == null)
            {
                _foot = new GUIStyle(GUI.skin.label);
                _foot.fontSize = MxUi.Font(10f, 9);
                _foot.alignment = TextAnchor.MiddleLeft;
                _foot.padding = new RectOffset(0, 0, 0, 0);
                _foot.normal.textColor = Color.white;
                _foot.font = UiFont();
            }
            return _foot;
        }

        private static GUIStyle HpTextStyle()
        {
            if (_hpText == null)
            {
                _hpText = new GUIStyle(GUI.skin.label);
                _hpText.fontSize = MxUi.Font(10f, 9);
                _hpText.alignment = TextAnchor.UpperLeft;
                _hpText.padding = new RectOffset(0, 0, 0, 0);
                // 深色描边，压在浅色半透明背板或亮色地形上都不会糊
                _hpText.normal.textColor = new Color(0.95f, 0.96f, 0.98f);
                _hpText.font = UiFont();
                _hpText.hover.textColor = _hpText.normal.textColor;
                _hpText.border = new RectOffset(0, 0, 0, 0);
            }
            return _hpText;
        }
    }
}








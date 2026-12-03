using System.Collections.Generic;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Library;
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
        // 每帧都在画的字符串：血条文字按 hp 变化缓存，数字走 -200..200 的查表
        private static string _hpTextCached;
        private static int _hpTextHp = int.MinValue;
        private static int _hpTextMax = int.MinValue;
        private static readonly string[] _numText = BuildNumText();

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

        // 标题画面/读盘阶段 GameManager 里没有领队，GetPlayerBrain(nullable: true) 照样抛
        // ArgumentException/NRE（内部先走 GetLeaderHumanEntity）。每帧抛一次会把日志刷爆，
        // 所以失败后按时间退避，别每帧重试。
        private static float _brainRetryAt;
        private static float _brainCacheAt;
        private static CharacterBrainBase _brainCache;

        private static CharacterBrainBase PlayerBrainOrNull()
        {
            if (_brainCache != null && Time.unscaledTime - _brainCacheAt < 2f)
            {
                return _brainCache;
            }
            if (Time.unscaledTime < _brainRetryAt)
            {
                return null;
            }
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                _brainCache = gm == null ? null : gm.GetPlayerBrain(nullable: true);
                _brainCacheAt = Time.unscaledTime;
            }
            catch (System.Exception)
            {
                _brainCache = null;
                _brainRetryAt = Time.unscaledTime + 1f;
            }
            return _brainCache;
        }

        internal static void Tick()
        {
            if (!Enabled || MxTuning.Get("EnemyHpBar", 1f) < 0.5f)
            {
                _target = null;
                NativeEnemyInfoPanel.SetTarget(null);
                return;
            }
            Camera cam = Cam();
            if (cam == null)
            {
                _target = null;
                NativeEnemyInfoPanel.SetTarget(null);
                return;
            }
            float best = MxTuning.Get("EnemyHpBarAimDeg", 8f);
            EnemyBrain found = null;
            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            float maxDist = MxTuning.Get("EnemyHpBarRange", 200f);
            // cos 阈值取代 Vector3.Angle：省掉每个敌人一次 acos
            float cosLimit = Mathf.Cos(best * Mathf.Deg2Rad);
            CharacterBrainBase observer = PlayerBrainOrNull();
            EnemyBrain[] all = EnemyCache.All();
            for (int i = 0; i < all.Length; i++)
            {
                EnemyBrain b = all[i];
                if (b == null || !b.isActiveAndEnabled)
                {
                    continue;
                }
                EnemyEntity e = b.GetEntity();
                if (e == null || e.Hp <= 0)
                {
                    continue;
                }
                Vector3 p = b.transform.position;
                Vector3 delta = p - camPos;
                float d2 = delta.sqrMagnitude;
                if (d2 > maxDist * maxDist || d2 < 0.0001f)
                {
                    continue;
                }
                float cosA = Vector3.Dot(camFwd, delta) / Mathf.Sqrt(d2);
                if (cosA <= cosLimit)
                {
                    continue;
                }
                // 原版 ActionMenuEnemy 用 CharacterBrainBase.IsInsight 判遮挡：
                // 从自己 __CAMERA 到目标 __CAMERA 打一条 Physics.Raycast，
                // 命中 BlindEnemySightLayerMask 就不进敌人列表；结果缓存 10 帧。
                if (observer != null && !observer.IsInsight(b.gameObject))
                {
                    continue;
                }
                cosLimit = cosA;
                found = b;
            }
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

            float nameH = 15f;
            float hpLineH = BarH + 15f;
            float resistH = 5f * RowH;
            float footH = 13f;
            float cardH = nameH + hpLineH + resistH + footH + 6f;
            float left = cx - CardW * 0.5f;
            float top = bottom - cardH;
            // 距离优先：优先把卡片贴到数字上方；上方放不下才退到下方，都不行就贴屏幕上沿
            if (TargetDistanceTag.Showing)
            {
                float above = TargetDistanceTag.Top - cardH - 3f;
                if (above >= 2f)
                {
                    top = Mathf.Min(top, above);
                }
                else
                {
                    float below = TargetDistanceTag.Bottom + 3f;
                    if (below <= Screen.height - cardH - 2f)
                    {
                        top = Mathf.Max(top, below);
                    }
                }
            }
            top = Mathf.Max(2f, Mathf.Min(top, Screen.height - cardH - 2f));

            Texture2D tex = Tex();
            GUI.depth = 1;
            Color old = GUI.color;

            // 背板：淡黑圆角感靠两层矩形做出来，不加边框线，避免抢视线
            GUI.color = new Color(0f, 0f, 0f, 0.42f * alpha);
            GUI.DrawTexture(new Rect(left - 4f, top - 3f, CardW + 8f, cardH + 6f), tex);
            GUI.color = new Color(0f, 0f, 0f, 0.30f * alpha);
            GUI.DrawTexture(new Rect(left - 2f, top - 1f, CardW + 4f, cardH + 2f), tex);

            // 名字
            GUI.color = new Color(0.94f, 0.95f, 0.97f, alpha);
            GUI.Label(new Rect(left, top, CardW, nameH), e.MasterData.Name, NameStyle());

            float y = top + nameH;

            // 血条
            float pct = Mathf.Clamp01((float)e.Hp / Mathf.Max(1, e.HpMax));
            GUI.color = new Color(0f, 0f, 0f, 0.7f * alpha);
            GUI.DrawTexture(new Rect(left, y, CardW, BarH), tex);
            GUI.color = new Color(0.92f, 0.93f, 0.95f, 0.92f * alpha);
            GUI.DrawTexture(new Rect(left, y, CardW * pct, BarH), tex);
            GUI.color = new Color(0.92f, 0.93f, 0.95f, 0.9f * alpha);
            // 数字不再压在白色填充条上，改到条下面一行，避免白底白字
            GUI.Label(new Rect(left + 1f, y + BarH + 1f, CardW - 2f, 12f), HpText(e), HpTextStyle());
            y += hpLineH + 3f;

            // 五项耐性：条越长为越弱
            int maxRes = Const.GetInt("PARAMETER_MAX_RESISTANCE");
            int redAt = Const.GetInt("ATTRIBUTE_EFFECTIVE_ENEMY_RED");
            int blueAt = Const.GetInt("ATTRIBUTE_EFFECTIVE_ENEMY_BLUE");
            ResistRow(tex, left, ref y, 0, e.FireResistance, maxRes, redAt, blueAt, alpha);
            ResistRow(tex, left, ref y, 1, e.LightningResistance, maxRes, redAt, blueAt, alpha);
            ResistRow(tex, left, ref y, 2, e.SonicResistance, maxRes, redAt, blueAt, alpha);
            ResistRow(tex, left, ref y, 3, e.ColdResistance, maxRes, redAt, blueAt, alpha);
            ResistRow(tex, left, ref y, 4, e.BeamResistance, maxRes, redAt, blueAt, alpha);

            // 原版这两栏的标题（Range / Condition）不画，只留带色的值和状态。
            // 数字距离只留在头顶常驻标签和炮镜里，卡片不重复：卡片本身按原版面板的字段走
            // （Range 用表面距分档，Condition 用交战/警戒等级）。
            float dist = NativeDistance(b);
            string range = RangeText(dist);
            string cond = ConditionText(b);
            GUIStyle fs = FootStyle();

            GUI.color = new Color(255f / 255f, 190f / 255f, 0f, alpha);      // 琥珀色：Near/Medium/Distant
            GUI.Label(new Rect(left, y + 1f, 84f, 12f), range, fs);

            GUI.color = new Color(255f / 255f, 76f / 255f, 74f / 255f, alpha);  // 原版面板的红：Hostile / Non-hostile
            GUI.Label(new Rect(left + 88f, y + 1f, CardW - 88f, 12f), cond, fs);

            GUI.color = old;
        }

        private static void ResistRow(Texture2D tex, float left, ref float y, int icon, int value, int max, int redAt, int blueAt, float alpha)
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
            float iconSize = 11f;
            GUI.color = ink;
            GUI.DrawTexture(new Rect(left, y - 1f, iconSize, iconSize), glyph, ScaleMode.ScaleToFit);
            float nx = left + iconSize + 4f;
            GUI.Label(new Rect(nx, y - 1f, 44f, RowH + 2f), NameOf(icon), RowStyle());
            float bx = nx + 44f;
            float bw = CardW - (bx - left) - 24f;
            GUI.color = new Color(0f, 0f, 0f, 0.55f * alpha);
            GUI.DrawTexture(new Rect(bx, y + 2f, bw, 4f), tex);
            GUI.color = ink;
            GUI.DrawTexture(new Rect(bx, y + 2f, bw * pctRes, 4f), tex);
            GUI.Label(new Rect(bx + bw + 4f, y - 1f, 22f, RowH + 2f), NumText(value), BarStyle());
            y += RowH;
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

        private static GUIStyle NameStyle()
        {
            if (_name == null)
            {
                _name = new GUIStyle(GUI.skin.label);
                _name.fontSize = 12;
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
                _label.fontSize = 10;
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
                _row.fontSize = 9;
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
                _foot.fontSize = 10;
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
                _hpText.fontSize = 10;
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








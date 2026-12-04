using System;
using System.Reflection;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Item;
using Mm24f.Library;
using Mm24f.UI;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 常驻距离标签：开车/步行时，准星附近最近的那只敌人头顶挂一个距离数字。
    ///
    /// 为什么需要：游戏自己的距离只在 AimView 炮镜里显示（AimViewMarker），
    /// 而进入炮镜前要判断「该不该上前、还差多远」全靠猜；步行更是完全没有距离读数。
    ///
    /// 口径与炮镜一致：Utils.GetCharaToCharaDistance(玩家, 敌人)，即去掉双方半径的表面距离。
    /// 遮挡与原版 ActionMenuEnemy 一致：CharacterBrainBase.IsInsight() 射线判定。
    /// 定位只有一套：包围盒顶端的世界坐标投到屏幕，大小目标同一套算法，不按体型分叉。
    /// 只画一个数字，不画血条、不画卡片（那是 EnemyHpBar 的活），不碰任何战斗状态。
    /// 超出角度（默认 8°）或距离（默认 320）就不显示；炮镜打开时整体让位。
    /// 距离优先：信息卡见到距离已在画就自己往下让，这里不替卡片抬升。
    /// 热键 F3 的三档之一（不显示 / 仅距离 / 全部）。
    /// </summary>
    internal static class TargetDistanceTag
    {
        internal static bool Enabled = true;

        /// <summary>本帧是否真的画出了距离数字（信息卡据此给自己让位）。</summary>
        internal static bool Showing;
        /// <summary>距离数字所在矩形的下沿（屏幕 y，向下为正），信息卡避让用。</summary>
        internal static float Bottom;
        /// <summary>距离数字所在矩形的上沿，信息卡优先贴到它上方。</summary>
        internal static float Top;

        private static FieldInfo _fActiveWeapon;
        private static EnemyBrain _target;
        private static string _text;
        private static Color _ink = Color.white;

        private static GUIStyle _style;
        private static GUIStyle _shadow;
        private static bool _logged;

        /// <summary>数字底边与包围盒顶之间的固定屏幕间距；对所有目标一个值，不随体型变。</summary>
        private const float GapPx = 6f;

        internal static void Tick()
        {
            if (!Enabled || MxTuning.Get("TargetDistance", 1f) < 0.5f)
            {
                _target = null;
                return;
            }

            if (MxUiGate.Hidden)
            {
                _target = null;
                return;
            }

            Camera cam = Cam();
            if (cam == null)
            {
                _target = null;
                return;
            }
            // 炮镜一开就是它自己的地盘：原生给场上每只敌人都建了一个 marker 各画一个距离，
            // 我们这边整体让位，不做任何补充
            if (!AimView.IsOpenable)
            {
                _target = null;
                return;
            }

            Transform player = PlayerTransform();
            if (player == null)
            {
                _target = null;
                return;
            }

            // 半角；和 EnemyHpBarAimDeg 一致取 8°，总锥角 16°，不再覆盖近半屏
            float maxDeg = MxTuning.Get("TargetDistDeg", 8f);
            float maxDist = MxTuning.Get("TargetDistRange", 320f);
            float best = maxDeg;
            EnemyBrain found = null;
            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;

            float cosLimit = Mathf.Cos(best * Mathf.Deg2Rad);
            CharacterBrainBase observer = Singleton<GameManager>.Instance.GetPlayerBrain(nullable: true);
            EnemyBrain[] all = EnemyCache.All();
            for (int i = 0; i < all.Length; i++)
            {
                EnemyBrain b = all[i];
                if (b == null || !b.isActiveAndEnabled)
                {
                    continue;
                }
                EnemyEntity e = b.GetEntity();
                if (e == null || e.Hp <= 0 || e.MasterData == null || e.MasterData.NeverBattle)
                {
                    continue;
                }
                Vector3 p = b.transform.position;
                Vector3 flat = p - player.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > maxDist * maxDist)
                {
                    continue;
                }
                Vector3 delta = p - camPos;
                float d2 = delta.sqrMagnitude;
                if (d2 < 0.0001f)
                {
                    continue;
                }
                float cosA = Vector3.Dot(camFwd, delta) / Mathf.Sqrt(d2);
                if (cosA <= cosLimit)
                {
                    continue;
                }
                // 和原版 ActionMenuEnemy 一致：只有 IsInsight 通过的目标才挂距离
                if (observer != null && !observer.IsInsight(b.gameObject))
                {
                    continue;
                }
                cosLimit = cosA;
                found = b;
            }

            _target = found;
            if (found == null)
            {
                return;
            }
            float dist;
            try
            {
                dist = Utils.GetCharaToCharaDistance(player.gameObject, found.gameObject);
            }
            catch (Exception)
            {
                dist = Vector3.Distance(player.position, found.transform.position);
            }
            // 数字格式与原版 AimViewMarker 一致：F2，不做四舍五入到一位
            _text = dist.ToString("F2") + " m";
            _ink = InkFor(dist);
        }

        internal static void Draw()
        {
            Showing = false;
            if (_target == null || _text == null)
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

            Vector3 anchor = new Vector3(b.transform.position.x, TopY(b), b.transform.position.z);
            Vector3 sp = cam.WorldToScreenPoint(anchor);
            if (sp.z <= 0f || sp.x < -40f || sp.x > Screen.width + 40f || sp.y < -40f || sp.y > Screen.height + 40f)
            {
                return;
            }

            GUIStyle st = Style();
            float h = st.fontSize + 6f;
            float w = Mathf.Max(96f, st.fontSize * 5.6f);
            float y = Screen.height - sp.y - h - GapPx;
            Rect r = new Rect(sp.x - w * 0.5f, y, w, h);
            // 距离优先：卡片自己让位（优先贴到数字上方），这里不替卡片抬升
            Showing = true;
            Bottom = r.yMax;
            Top = r.y;
            // 比敌人信息卡更靠前：卡片 GUI.depth=1，这里取 0 以下，数字不再被卡片背板压住
            GUI.depth = -1;
            if (!_logged)
            {
                _logged = true;
                MxLog.I("常驻距离 首次绘制 " + _text + " 目标=" + e.MasterData.Name);
            }

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), _text, Shadow());
            GUI.color = _ink;
            GUI.Label(r, _text, st);
            GUI.color = old;
        }

        /// <summary>当前主炮的射程基准；与炮镜同一来源（AimView 上次选中的武器），没开过炮镜时不知道就回 -1。</summary>
        internal static float CurrentWeaponRange()
        {
            try
            {
                if (_fActiveWeapon == null)
                {
                    _fActiveWeapon = AccessTools.Field(typeof(AimView), "_activeWeapon");
                }
                ItemVehicleWeaponEntity w = _fActiveWeapon == null ? null : _fActiveWeapon.GetValue(null) as ItemVehicleWeaponEntity;
                if (w == null || w.MasterData == null)
                {
                    return -1f;
                }
                return w.MasterData.RangeDistance;
            }
            catch (Exception)
            {
                return -1f;
            }
        }

        /// <summary>射程已知时按炮镜口径染色（射程内白、超射程灰），不知道射程才退回近中远三档。</summary>
        private static Color InkFor(float d)
        {
            float range = CurrentWeaponRange();
            if (range > 0f)
            {
                return d <= range ? new Color(0.95f, 0.96f, 0.98f, 1f) : new Color(0.5f, 0.5f, 0.5f, 1f);
            }
            if (d < 11f)
            {
                return new Color(0.95f, 0.96f, 0.98f, 1f);
            }
            if (d < 51f)
            {
                return new Color(255f / 255f, 190f / 255f, 0f, 1f);
            }
            return new Color(0.72f, 0.73f, 0.78f, 1f);
        }

        private static Transform PlayerTransform()
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                if (gm != null)
                {
                    return gm.GetPlayerTransform();
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private static Camera Cam()
        {
            CamController cc = Singleton<CamController>.Instance;
            return cc != null ? cc.Camera : null;
        }

        /// <summary>模型包围盒顶端；大小目标同一套算法，取不到任何 Renderer 才退回根节点。</summary>
        private static float TopY(EnemyBrain b)
        {
            float top = float.MinValue;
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
            return top > float.MinValue ? top : b.transform.position.y;
        }

        private static Font UiFont()
        {
            try
            {
                return Font.CreateDynamicFontFromOSFont(
                    new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Meiryo", "Yu Gothic UI", "MS Gothic" }, 12);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static GUIStyle Style()
        {
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label);
                // 跟随分辨率：1080 高用 15，2K 屏自然放大，别缩成一个小点
                _style.fontSize = Mathf.Max(12, Mathf.RoundToInt(15f * Screen.height / 1080f));
                _style.alignment = TextAnchor.MiddleCenter;
                _style.padding = new RectOffset(0, 0, 0, 0);
                _style.normal.textColor = Color.white;
                _style.font = UiFont();
                _style.fontStyle = FontStyle.Bold;
            }
            return _style;
        }

        private static GUIStyle Shadow()
        {
            if (_shadow == null)
            {
                _shadow = new GUIStyle(Style());
                _shadow.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            }
            return _shadow;
        }

        internal static void Reset()
        {
            _target = null;
            _text = null;
            EnemyCache.Reset();
            _logged = false;
        }
    }
}

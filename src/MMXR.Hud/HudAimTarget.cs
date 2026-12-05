using System;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Library;
using Mm24f.UI;
using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 「准星锥内最正的这只敌人」的唯一选取处：血条/信息卡与头顶距离标签都读这里，不再各跑一遍循环。
    ///
    /// 统一口径：相机前向夹角（阈值取两边较大者）+ 玩家平面距离（同样取较大者）+ 原版 IsInsight 遮挡，
    /// 挑余弦最大的一只；<see cref="Dist"/>（表面距）也只在这里算一次。
    /// 「多少度 / 多少米才显示」仍由各自 tuning 决定——所以 200–320 m 之间依旧是只有数字、没有血条，
    /// 只是两边标的必然是同一只敌人，不会再出现各选各的。
    /// </summary>
    internal static class HudAimTarget
    {
        /// <summary>本帧选中的目标；无目标为 null。</summary>
        internal static EnemyBrain Brain { get; private set; }

        /// <summary>玩家到目标的表面距（<see cref="Utils.GetCharaToCharaDistance"/>），取不到为 -1。</summary>
        internal static float Dist { get; private set; }

        /// <summary>相机前向与目标方向的余弦，越大越正；无目标为 -1。</summary>
        internal static float Cos { get; private set; }

        internal static bool Available
        {
            get { return Brain != null && Dist >= 0f; }
        }

        // 标题画面/读盘阶段 GameManager 里没有领队，GetPlayerBrain(nullable: true) 照样抛；
        // 每帧抛会把日志刷爆，失败后按时间退避。
        private static float _brainRetryAt;
        private static float _brainCacheAt;
        private static CharacterBrainBase _brainCache;

        internal static void Tick()
        {
            Brain = null;
            Dist = -1f;
            Cos = -1f;

            if (MxUiGate.Hidden || MxUiGate.PhotoMode)
            {
                return;
            }
            Camera cam = Cam();
            if (cam == null)
            {
                return;
            }
            Transform player = PlayerTransform();
            if (player == null)
            {
                return;
            }

            // 一套口径：血条/信息卡与距离标签共用同一对阈值（AimTargetDeg / AimTargetRange，默认 8° / 320 m），
            // 出现与消失永远同步，不再有「有数字没卡片」的 200–320 m 夹层
            float maxDeg = MxTuning.Get("AimTargetDeg", 8f);
            float maxRange = MxTuning.Get("AimTargetRange", 320f);
            // 原版 IsInsight 的射线只对 BlindEnemySightLayerMask 里的层生效，蚂蚁钻地/贴地时经常判成不通视；
            // 默认仍然遵守，调成 0 可以只按锥角+距离选，用于排查与截图核对
            bool sightGate = MxTuning.Get("AimSightGate", 1f) >= 0.5f;
            float cosLimit = Mathf.Cos(maxDeg * Mathf.Deg2Rad);

            EnemyBrain found = null;
            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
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
                if (e == null || e.Hp <= 0 || e.MasterData == null || e.MasterData.NeverBattle)
                {
                    continue;
                }
                Vector3 p = b.transform.position;
                Vector3 flat = p - player.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > maxRange * maxRange)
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
                // 原版 ActionMenuEnemy 的口径：IsInsight 从自己相机到目标相机打一条射线判遮挡
                if (sightGate && observer != null && !observer.IsInsight(b.gameObject))
                {
                    continue;
                }
                cosLimit = cosA;
                found = b;
            }

            if (found == null)
            {
                if (_loggedBrain != null)
                {
                    _loggedBrain = null;
                    MxLog.D("瞄准目标 无");
                }
                return;
            }
            Brain = found;
            Cos = cosLimit;
            float d = -1f;
            try
            {
                d = Utils.GetCharaToCharaDistance(player.gameObject, found.gameObject);
            }
            catch (Exception)
            {
                d = -1f;
            }
            Dist = d;
            if (_loggedBrain != found)
            {
                _loggedBrain = found;
                string nm = found.GetEntity() == null ? found.name : found.GetEntity().MasterData.Name;
                MxLog.I("瞄准目标 " + nm + "，表面距 " + Mathf.RoundToInt(d) + " m，夹角 "
                    + Mathf.RoundToInt(Mathf.Acos(Mathf.Clamp(cosLimit, -1f, 1f)) * Mathf.Rad2Deg) + "°");
            }
        }

        private static EnemyBrain _loggedBrain;

        internal static Camera Cam()
        {
            CamController cc = Singleton<CamController>.Instance;
            return cc != null ? cc.Camera : null;
        }

        internal static Transform PlayerTransform()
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
            catch (Exception)
            {
                _brainCache = null;
                _brainRetryAt = Time.unscaledTime + 1f;
            }
            return _brainCache;
        }

        internal static void Reset()
        {
            Brain = null;
            Dist = -1f;
            Cos = -1f;
            _loggedBrain = null;
            _brainCache = null;
            _brainCacheAt = 0f;
            _brainRetryAt = 0f;
        }
    }
}

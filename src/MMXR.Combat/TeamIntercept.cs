using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Effect.Bullet;
using Mm24f.Item;
using Mm24f.Map;
using Mm24f.Master;
using UnityEngine;

namespace MMXR.Combat
{
    /// <summary>
    /// 迎击 SE 的机制改造（数据侧由 MasterOverrides 改表，这里只管机制）。
    ///
    /// 现状口径（1.21.74）：
    ///   1. 完全接管 `VehicleBattleBrain.OnFired` / `HumanBattleBrain.OnFired`，原版那条链路不再执行。
    ///      原因不是风格问题：原版 `VehicleBrain.InterceptCoroutine` → `EmitIntercepter` → `EmitBullet`
    ///      里 `BattleCalculator.Calculate(attacker, bulletRef.BattleBrain, ...)` 的 defender 恒为 null
    ///      （弹体 GameObject 上没有 BattleBrain），`DamageStatement` 构造第一行就 NullReference，
    ///      伤害语句一条都加不上，于是 `IsAllMiss()` 恒真，`FX_LaserBulletBehaviour.Growing` 走 miss
    ///      分支 `LostAndRelease()`，永远到不了 L86777 的 `Intercepted()`——有光束、弹照中。
    ///
    ///   2. 参与范围：受害车（若受害方是车）+ 队伍里所有有人开、没死、带迎击件的车，
    ///      并且要求「车与受害车的距离 ≤ 游戏自己的离队阈值」：
    ///      野外 `TOO_FAR_AWAY_FIELD_THRESHOLD`=250 m，迷宫 `TOO_FAR_AWAY_DUNGEON_THRESHOLD`=50 m。
    ///      这是引擎里 `ExitDeadState` / 跟随逻辑用来把掉队角色瞬移回玩家身边的同一组常量，
    ///      也就是场上真实存在的队友车与玩家车的最大间距。
    ///
    ///   3. 判定只看命中率，不看几何：每台车每一件 `RangeShapeType == INTERCEPT` 且
    ///      `IsShotPossible()` 的 SE 各自掷一次骰（`chance = ceil(Accuracy × 芯片倍率)`，
    ///      与原版 `VehicleBattleBrain.OnFired` 同式），各件互不影响、不打断，任一件中即算拦截成功。
    ///
    ///   4. 闸门统一按受害车算：`|弹 − 受害车| ≤ 0.6 × 触发时的初始距离`。这是唯一的时间概念，
    ///      不参与任何「能不能碰到」的计算。
    ///
    ///   5. 表现与判定分离：闸门时刻所有参与的件各出一根 beam（自建，指向敌弹），beam 纯粹是视觉；
    ///      真正销毁敌弹的是闸门后 `bullet.Intercepted()`，与哪一根 beam 无关。
    ///      非制导弹体（`Intercepted()` 是空实现）退化为直接销毁 GameObject。
    ///
    /// 大破（LARGE_BROKEN）按原版处理：IsShotPossible 为 false，不参与。
    /// 参数读 BepInEx\config\mmxr-intercept.json，改完存盘即生效（Debug 每秒重读，Release 只读一次）。
    /// </summary>
    internal static class TeamIntercept
    {
        // 调参项（mmxr-intercept.json）
        internal static float TeamGuard = 1f;    // 1 = 全队参与；0 = 只有受害车自己掷骰
        internal static float AllBeam = 1f;      // 1 = 每个参与件都出 beam；0 = 只有掷中的出
        internal static float HitDelay = 0.12f;  // 闸门到销毁敌弹之间的延迟（秒）

        private const float BeamSpeed = 200f;    // 与 FX_VW_MachineGun_Beam_Bullet_* 的 _velocity 一致
        private const float GateWait = 4f;       // 闸门最长等待，超时放弃
        private const float GateRatio = 0.6f;    // 原版闸门比例

        private static string _path;
#if DEBUG
        internal static float Probe = 0f;        // 1 = 打印迎击诊断（仅 Debug 版）
        private static DateTime _stamp = DateTime.MinValue;
        private static float _next;
#else
        private static bool _loaded;
#endif

        internal static void Tick()
        {
#if DEBUG
            if (Time.unscaledTime < _next)
            {
                return;
            }
            _next = Time.unscaledTime + 1f;
#else
            if (_loaded)
            {
                return;
            }
            _loaded = true;
#endif
            try
            {
                if (_path == null)
                {
                    _path = Path.Combine(Paths.ConfigPath, "mmxr-intercept.json");
                }
                if (!File.Exists(_path))
                {
#if DEBUG
                    File.WriteAllText(_path,
                        "{\n  \"TeamGuard\": 1,\n  \"AllBeam\": 1,\n  \"HitDelay\": 0.12,\n  \"Probe\": 0\n}\n");
#else
                    File.WriteAllText(_path,
                        "{\n  \"TeamGuard\": 1,\n  \"AllBeam\": 1,\n  \"HitDelay\": 0.12\n}\n");
#endif
#if DEBUG
                    _stamp = File.GetLastWriteTimeUtc(_path);
#endif
                    Core.Log.LogInfo("已生成迎击参数模板 " + _path);
                    return;
                }
#if DEBUG
                DateTime st = File.GetLastWriteTimeUtc(_path);
                if (st == _stamp)
                {
                    return;
                }
                _stamp = st;
#endif
                string text = File.ReadAllText(_path);
                TeamGuard = ReadFloat(text, "TeamGuard", TeamGuard);
                AllBeam = ReadFloat(text, "AllBeam", AllBeam);
                HitDelay = ReadFloat(text, "HitDelay", HitDelay);
#if DEBUG
                Probe = ReadFloat(text, "Probe", Probe);
#endif
                Core.Log.LogInfo("迎击参数已更新 TeamGuard=" + TeamGuard +
                                               " AllBeam=" + AllBeam +
                                               " HitDelay=" + HitDelay);
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击参数读取失败: " + e.Message);
            }
        }

        private static float ReadFloat(string text, string key, float fallback)
        {
            Match m = Regex.Match(text, "\"" + key + "\"\\s*:\\s*(-?[0-9.]+)");
            if (!m.Success)
            {
                return fallback;
            }
            float v;
            if (!float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
            {
                return fallback;
            }
            return v;
        }

        /// <summary>被瞄准的一方是不是玩家队伍：车辆看司机是否在队伍里，人类看 partyIndex。</summary>
        internal static bool IsPartyVehicle(VehicleEntity vehicle)
        {
            if (vehicle == null)
            {
                return false;
            }
            HumanEntity driver = vehicle.GetDriver();
            if (driver == null)
            {
                return false;
            }
            return IsPartyHuman(driver);
        }

        internal static bool IsPartyHuman(HumanEntity human)
        {
            if (human == null)
            {
                return false;
            }
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                return gm != null && gm.GetPartyIndex(human.EntityId) >= 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>队友车与受害车之间允许参与迎击的最大距离：游戏自己的离队阈值。</summary>
        private static float MaxRange()
        {
            try
            {
                bool dungeon = FieldController.IsDungeon();
                return dungeon
                    ? Const.Get("TOO_FAR_AWAY_DUNGEON_THRESHOLD")
                    : Const.Get("TOO_FAR_AWAY_FIELD_THRESHOLD");
            }
            catch (Exception)
            {
                return 250f;
            }
        }

        /// <summary>
        /// 我方被瞄准时的完整迎击流程：收集参与车 → 逐件掷骰 → 等闸门 → 出 beam → 销毁敌弹。
        /// victim 为被瞄准的车（步行队员被瞄准时是 null 或 HumanBattleBrain）。
        /// </summary>
        internal static void Handle(BattleBrainBase victim, FX_BulletBehaviourBase bullet, Vector3 victimPosition)
        {
            if (bullet == null || !bullet.Interceptable)
            {
                return;
            }
            List<VehicleBattleBrain> cars = Candidates(victim, victimPosition);
            if (cars.Count == 0)
            {
                return;
            }

            float d0 = (bullet.transform.position - victimPosition).magnitude;
            if (d0 < 1f)
            {
                d0 = 1f;
            }

            List<Shot> shots = new List<Shot>();
            bool anyHit = false;
            for (int i = 0; i < cars.Count; i++)
            {
                Roll(cars[i], shots, ref anyHit);
            }
            if (shots.Count == 0)
            {
                return;
            }
#if DEBUG
            if (Probe >= 0.5f)
            {
                Core.Log.LogInfo("迎击 目标=" + (victim != null ? victim.gameObject.name : "null") +
                                 " 车=" + cars.Count + " 光束=" + shots.Count +
                                 " 命中=" + anyHit + " 闸门=" + (d0 * GateRatio).ToString("F1"));
            }
#endif
            CoroutineHost.Instance.StartCoroutine(Gate(bullet, victimPosition, d0 * GateRatio, shots, anyHit));
        }

        /// <summary>参与车：受害车（若受害方是车）在前，其后是队伍里所有满足距离上限的车。</summary>
        private static List<VehicleBattleBrain> Candidates(BattleBrainBase victim, Vector3 victimPosition)
        {
            List<VehicleBattleBrain> list = new List<VehicleBattleBrain>();
            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return list;
            }
            float max = MaxRange();
            VehicleBattleBrain victimBrain = victim as VehicleBattleBrain;
            if (victimBrain != null && !victimBrain.IsDead)
            {
                list.Add(victimBrain);
            }
            if (TeamGuard < 0.5f)
            {
                return list;
            }
            try
            {
                foreach (HumanEntity member in gm.GetAllPartyMembers(includeDog: true))
                {
                    if (member == null || member.Hp <= 0)
                    {
                        continue;
                    }
                    VehicleEntity ve = member.GetVehicle();
                    if (ve == null || ve.GetDriver() == null)
                    {
                        continue;
                    }
                    VehicleBrain vb = gm.FindVehicleGameObject(ve);
                    if (vb == null)
                    {
                        continue;
                    }
                    VehicleBattleBrain brain = vb.GetComponent<VehicleBattleBrain>();
                    if (brain == null || brain.IsDead)
                    {
                        continue;
                    }
                    if (list.Contains(brain))
                    {
                        continue;
                    }
                    if ((brain.transform.position - victimPosition).magnitude > max)
                    {
                        continue;
                    }
                    list.Add(brain);
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("队伍车收集失败: " + e.Message);
            }
            return list;
        }

        /// <summary>
        /// 一台车逐件掷骰。与车、与其它件完全独立：一件中了不打断后面的件，一台车没中不影响别的车。
        /// 参与件全部登记成光束请求（AllBeam=1 时连没中的也出光束，纯表现）。
        /// </summary>
        private static void Roll(VehicleBattleBrain brain, List<Shot> shots, ref bool anyHit)
        {
            if (brain == null || brain.IsDead)
            {
                return;
            }
            VehicleEntity ve = brain.GetEntity();
            if (ve == null)
            {
                return;
            }
            List<ItemVehicleWeaponEntity> weapons;
            try
            {
                weapons = ve.GetAllWeapons(includeBroken: true);
            }
            catch (Exception)
            {
                return;
            }
            if (weapons == null)
            {
                return;
            }

            float chip = ChipOf(ve);
            if (chip <= 0f)
            {
                chip = 1f;
            }

            for (int i = 0; i < weapons.Count; i++)
            {
                ItemVehicleWeaponEntity w = weapons[i];
                if (w == null || w.MasterData == null)
                {
                    continue;
                }
                if (w.MasterData.RangeShapeType != RangeShapeType.INTERCEPT)
                {
                    continue;
                }
                // 全表 9 把 INTERCEPT 型武器都是 SE，BULLET 帧都是 FX_VW_MachineGun_Beam_Bullet_*，
                // 不需要再按特效做二次过滤。大破时 IsShotPossible 为 false，按原版不参与。
                if (!w.IsShotPossible())
                {
                    continue;
                }
                int chance = Mathf.CeilToInt((float)w.Accuracy * chip);
                bool hit = chance >= UnityEngine.Random.Range(0, 100);
                if (hit)
                {
                    anyHit = true;
                }
                if (AllBeam >= 0.5f || hit)
                {
                    Shot s = new Shot();
                    s.Brain = brain;
                    s.Weapon = w;
                    s.Hit = hit;
                    shots.Add(s);
                }
            }
        }

        /// <summary>闸门：敌弹到受害车的距离降到初始的 60%，到位后出光束、按掷骰结果销毁。</summary>
        private static IEnumerator Gate(FX_BulletBehaviourBase bullet, Vector3 victimPosition, float gate,
            List<Shot> shots, bool anyHit)
        {
            float waited = 0f;
            while (bullet != null && waited < GateWait)
            {
                if ((bullet.transform.position - victimPosition).magnitude <= gate)
                {
                    break;
                }
                waited += Time.deltaTime;
                yield return null;
            }
            if (bullet == null || waited >= GateWait)
            {
                yield break;
            }

            yield return Beams(shots, bullet);

            if (!anyHit)
            {
                yield break;
            }
            if (HitDelay > 0f)
            {
                yield return new WaitForSeconds(HitDelay);
            }
            if (bullet == null)
            {
                yield break;
            }
            Kill(bullet);
        }

        /// <summary>把参与的件全部变成光束。先统一加载特效，再同帧生成，避免一根根先后出现。</summary>
        private static IEnumerator Beams(List<Shot> shots, FX_BulletBehaviourBase bullet)
        {
            int n = shots.Count;
            string[] assets = new string[n];
            GameObject[] prefabs = new GameObject[n];
            for (int i = 0; i < n; i++)
            {
                Shot s = shots[i];
                if (s.Brain == null || s.Weapon == null || s.Weapon.MasterData == null)
                {
                    continue;
                }
                string fxId = s.Weapon.MasterData.AttackEffectId;
                string asset = BulletAsset(fxId);
                if (asset == null)
                {
                    continue;
                }
                assets[i] = asset;
                FxListenerBase listener = null;
                try
                {
                    listener = s.Brain.GetBrain().GetFxListener();
                }
                catch (Exception)
                {
                    listener = null;
                }
                if (listener != null)
                {
                    yield return TryLoad(listener, fxId);
                }
                try
                {
                    prefabs[i] = Singleton<EffectAssetManager>.Instance.GetPrefab(asset);
                }
                catch (Exception)
                {
                    prefabs[i] = null;
                }
            }

            for (int i = 0; i < n; i++)
            {
                if (prefabs[i] == null || shots[i].Brain == null)
                {
                    continue;
                }
                Spawn(prefabs[i], shots[i].Brain.transform.position, bullet, !shots[i].Hit);
            }
        }

        /// <summary>跑一遍原版的 LoadEffect，但把异常吞掉——加载失败只丢表现，不能中断迎击判定。</summary>
        private static IEnumerator TryLoad(FxListenerBase listener, string fxId)
        {
            IEnumerator it = null;
            try
            {
                it = listener.LoadEffect(fxId);
            }
            catch (Exception)
            {
                it = null;
            }
            if (it == null)
            {
                yield break;
            }
            while (true)
            {
                bool done = false;
                bool failed = false;
                object current = null;
                try
                {
                    done = !it.MoveNext();
                    current = it.Current;
                }
                catch (Exception)
                {
                    failed = true;
                }
                if (failed)
                {
                    yield break;
                }
                if (done)
                {
                    yield break;
                }
                yield return current;
            }
        }

        /// <summary>该武器的 BULLET 帧资源名。找不到返回 null（只影响表现，不影响判定）。</summary>
        private static string BulletAsset(string effectId)
        {
            if (string.IsNullOrEmpty(effectId))
            {
                return null;
            }
            try
            {
                MmBattleEffect.Param def = Singleton<MasterManager>.Instance.BattleEffects.Find(effectId);
                if (def == null)
                {
                    return null;
                }
                foreach (MmBattleEffect.EffectRecord record in def.EffectRecords)
                {
                    if (record.FrameType == MmBattleEffect.FrameType.BULLET)
                    {
                        return record.AssetName;
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        /// <summary>
        /// 生成一根纯表现光束：拿武器自己的激光预制体保外观，卸掉 FX 逻辑组件，
        /// 由 BeamDriver 自己控制长度与淡出。不 Initialize、不加伤害语句，绝不会二次触发 OnFired。
        /// </summary>
        private static void Spawn(GameObject prefab, Vector3 from, FX_BulletBehaviourBase bullet, bool pierce)
        {
            try
            {
                GameObject go = UnityEngine.Object.Instantiate(prefab);
                go.name = pierce ? "MMXR.InterceptBeam.Miss" : "MMXR.InterceptBeam.Hit";
                Vector3 origin = from + Vector3.up * 1.4f;
                go.transform.position = origin;
                FX_BulletBehaviourBase fx = go.GetComponent<FX_BulletBehaviourBase>();
                if (fx != null)
                {
                    fx.enabled = false;
                    UnityEngine.Object.Destroy(fx);
                }
                Vector3 aim = bullet != null
                    ? bullet.transform.position
                    : origin + go.transform.forward * 20f;
                Vector3 delta = aim - origin;
                float dist = delta.magnitude;
                Vector3 dir = dist > 0.01f ? delta / dist : go.transform.forward;

                BeamDriver driver = go.AddComponent<BeamDriver>();
                driver.From = origin;
                if (pierce)
                {
                    // 没掷中：不认目标，从车体直着打过去，穿过敌弹再多飞一段
                    driver.Aim = null;
                    driver.To = origin + dir * (dist + Mathf.Max(30f, dist * 0.8f));
                }
                else
                {
                    // 掷中：跟住敌弹，停在弹体上
                    driver.Aim = bullet != null ? bullet.transform : null;
                    driver.To = aim;
                }
                driver.Speed = BeamSpeed;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击光束生成失败: " + e.Message);
            }
        }

        /// <summary>真正销毁敌弹。制导类走原版 Intercepted（不结算伤害）；其余类型直接销毁。</summary>
        private static void Kill(FX_BulletBehaviourBase bullet)
        {
            try
            {
                bullet.Intercepted();
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击销毁失败: " + e.Message);
            }
            if (bullet != null && !(bullet is FX_GuidedBulletBehaviour))
            {
                try
                {
                    UnityEngine.Object.Destroy(bullet.gameObject);
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>车上迎击芯片的倍率合计（ProcessType.GEIGEKI 的 Params[0] 相加），没有芯片返回 0。</summary>
        private static float ChipOf(VehicleEntity ve)
        {
            float chip = 0f;
            try
            {
                foreach (ItemVehicleTraitChipEntity c in ve.GetAllTraitChip())
                {
                    if (c != null && c.MasterData != null && c.MasterData.ProcessType == ProcessType.GEIGEKI)
                    {
                        chip += c.MasterData.Params[0];
                    }
                }
            }
            catch (Exception)
            {
                return 0f;
            }
            return chip;
        }

        /// <summary>一次参与：哪台车、哪件武器、这一件的骰子有没有中。</summary>
        private sealed class Shot
        {
            internal VehicleBattleBrain Brain;
            internal ItemVehicleWeaponEntity Weapon;
            internal bool Hit;
        }
    }

    /// <summary>纯表现光束：掷中的停在敌弹上，没掷中的直着穿过去；都按 200 m/s 伸长，短暂停留后淡出。</summary>
    internal class BeamDriver : MonoBehaviour
    {
        internal Vector3 From;
        internal Vector3 To;
        internal Transform Aim;
        internal float Speed = 200f;

        private const float HoldTime = 0.08f;
        private const float FadeTime = 0.18f;

        private LineRenderer _line;
        private float _length;
        private bool _reached;
        private float _holdUntil;
        private float _fade;
        private float _width0;
        private float _width1;

        private void Start()
        {
            _line = GetComponent<LineRenderer>();
            if (_line == null)
            {
                _line = GetComponentInChildren<LineRenderer>();
            }
            if (_line == null)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }
            _width0 = _line.startWidth;
            _width1 = _line.endWidth;
            _line.enabled = true;
            _line.SetPosition(0, From);
            _line.SetPosition(1, From);
        }

        private void Update()
        {
            if (_line == null)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }
            Vector3 target = Aim != null ? Aim.position : To;
            To = target;
            Vector3 delta = target - From;
            float dist = delta.magnitude;
            if (dist < 0.01f)
            {
                return;
            }
            Vector3 dir = delta / dist;

            if (!_reached)
            {
                _length = Mathf.Min(_length + Speed * Time.deltaTime, dist);
                _line.SetPosition(0, From);
                _line.SetPosition(1, From + dir * _length);
                if (_length >= dist)
                {
                    _reached = true;
                    _holdUntil = Time.time + HoldTime;
                }
                return;
            }

            if (Time.time < _holdUntil)
            {
                return;
            }
            _fade += Time.deltaTime / FadeTime;
            float k = 1f - Mathf.Clamp01(_fade);
            _line.startWidth = _width0 * k;
            _line.endWidth = _width1 * k;
            if (_fade >= 1f)
            {
                UnityEngine.Object.Destroy(gameObject);
            }
        }
    }

    /// <summary>承载迎击协程的常驻宿主，不随场景切换销毁。</summary>
    internal class CoroutineHost : MonoBehaviour
    {
        private static CoroutineHost _instance;

        internal static CoroutineHost Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("MMXR.TeamIntercept");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _instance = go.AddComponent<CoroutineHost>();
                }
                return _instance;
            }
        }
    }

    [HarmonyPatch(typeof(VehicleBattleBrain), "OnFired")]
    internal static class PatchVehicleOnFired
    {
        private static bool Prefix(VehicleBattleBrain __instance, FX_BulletBehaviourBase bullet)
        {
            try
            {
                TeamIntercept.Tick();
                if (bullet == null || !bullet.Interceptable)
                {
                    return true;
                }
                if (__instance == null || __instance.IsDead)
                {
                    return true;
                }
                if (!TeamIntercept.IsPartyVehicle(__instance.GetEntity()))
                {
                    return true;
                }
                // 我方被瞄准：整条迎击链由我们接管。原版 EmitIntercepter 路径必抛、必漏，不能留在判定里。
                TeamIntercept.Handle(__instance, bullet, __instance.transform.position);
                return false;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击补丁异常: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(HumanBattleBrain), "OnFired")]
    internal static class PatchHumanOnFired
    {
        private static bool Prefix(HumanBattleBrain __instance, FX_BulletBehaviourBase bullet)
        {
            try
            {
                TeamIntercept.Tick();
                if (bullet == null || !bullet.Interceptable)
                {
                    return true;
                }
                if (__instance == null || !TeamIntercept.IsPartyHuman(__instance.GetEntity()))
                {
                    return true;
                }
                // 步行队员被瞄准：队伍车按同一套规则替他迎击；原版「愛国者」技能走的是同一条会漏的
                // EmitIntercepter 链路，这里一并接管。
                TeamIntercept.Handle(null, bullet, __instance.transform.position);
                return false;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("步战迎击补丁异常: " + e.Message);
                return true;
            }
        }
    }
}
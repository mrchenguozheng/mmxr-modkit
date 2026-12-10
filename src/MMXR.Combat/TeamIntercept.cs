using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Item;
using Mm24f.Master;
using Mm24f.Effect.Bullet;
using UnityEngine;

namespace MMXR.Combat
{
    /// <summary>
    /// 迎击 SE 的体验改造（数据侧由 MasterOverrides 改表，这里只管机制）：
    ///   1. 全队互保：原版只有「被瞄准的那台车」自己掷骰（VehicleBattleBrain.OnFired），
    ///      队友的车完全不管。这里接管命中判定，按「被瞄准的车 → 队伍其余战车（由近到远）」
    ///      的顺序逐台掷骰，谁先成功谁拦，同一发弹只拦一次。
    ///   2. 拦截成功在弹体位置弹一个 STATE 型伤害飘字「INTERCEPT」，玩家能立刻看见是谁拦的。
    ///   大破（LARGE_BROKEN）按原版处理：IsShotPossible 为 false，不能迎击。
    ///
    /// 步行队员被瞄准（HumanBattleBrain.OnFired）也走同一套，车不替他挡时保留原版「愛国者」技能判定。
    /// 参数热读 BepInEx\config\mmxr-intercept.json，改完存盘即生效，不用重编译、不重载。
    /// </summary>
    internal static class TeamIntercept
    {
        // 调参项（mmxr-intercept.json）
        internal static float TeamGuard = 1f;    // 1 = 队友车补位；0 = 只有被瞄准的车自己拦
        internal static float MaxHelpers = 2f;  // 最多几台队友车参与本次判定（不含自己）
        internal static float Popup = 1f;       // 1 = 拦截成功弹飘字
        internal static float MgGuard = 1f;     // 1 = 机枪也可迎击；0 = 只有 SE 能迎击
        internal static float MgFactor = 0.5f;  // 机枪迎击命中倍率；装迎击芯片后再乘芯片参数，上限 1
        internal static float MgWave = 4f;      // 同一发射者多少秒内的弹算同一波齐射，一波最多拦 1 发

        private static BattleBrainBase _mgWaveBrain;
        private static float _mgWaveAt;
        private static int _mgWaveHits;
#if DEBUG
        internal static float Probe = 0f;       // 1 = 打印迎击候选诊断（仅 Debug 版）
#endif

        private static string _path;
#if DEBUG
        private static DateTime _stamp = DateTime.MinValue;
        private static float _next;
#else
        private static bool _loaded;
#endif

        internal static void Tick()
        {
#if DEBUG
            // Debug：每秒最多查一次 mtime，文件改了就整份重读
            if (Time.unscaledTime < _next)
            {
                return;
            }
            _next = Time.unscaledTime + 1f;
#else
            // Release：只读一次，之后不再碰磁盘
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
                        "{\n  \"TeamGuard\": 1,\n  \"MaxHelpers\": 2,\n  \"Popup\": 1,\n  \"MgGuard\": 1,\n  \"MgFactor\": 0.5,\n  \"MgWave\": 4,\n  \"Probe\": 0\n}\n");
#else
                    // 发布版不生成诊断项，Probe 恒为 0
                    File.WriteAllText(_path,
                        "{\n  \"TeamGuard\": 1,\n  \"MaxHelpers\": 2,\n  \"Popup\": 1,\n  \"MgGuard\": 1,\n  \"MgFactor\": 0.5,\n  \"MgWave\": 4\n}\n");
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
                MaxHelpers = ReadFloat(text, "MaxHelpers", MaxHelpers);
                Popup = ReadFloat(text, "Popup", Popup);
                MgGuard = ReadFloat(text, "MgGuard", MgGuard);
                MgFactor = ReadFloat(text, "MgFactor", MgFactor);
                MgWave = ReadFloat(text, "MgWave", MgWave);
#if DEBUG
                Probe = ReadFloat(text, "Probe", Probe);
#endif
                Core.Log.LogInfo("迎击参数已更新 TeamGuard=" + TeamGuard +
                                               " MaxHelpers=" + MaxHelpers +
                                               " MgGuard=" + MgGuard + " MgFactor=" + MgFactor +
                                               " MgWave=" + MgWave);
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

        /// <summary>
        /// 接管一发可迎击子弹的判定。self 为被瞄准的车（步行队员被瞄准时传 null）。
        /// 返回值：true 表示真的拦下来了；false 表示全队都没拦下（或这一发早被别的通道认领）。
        /// </summary>
        internal static bool Handle(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet)
        {
            if (bullet == null || !bullet.Interceptable)
            {
                return false;
            }
            // 别的通道（原版/其它补丁）已经安排拦截过的弹不再重复掷骰
            if (bullet.GetComponent<InterceptClaimed>() != null)
            {
                return true;
            }

            NoteWave(bullet);

            List<VehicleBattleBrain> candidates = Candidates(selfBrain, bullet);
#if DEBUG
            if (Probe >= 0.5f)
            {
                Core.Log.LogInfo("迎击候选 目标=" + (selfBrain != null ? selfBrain.gameObject.name : "null") +
                                 " 候选=" + candidates.Count + " " + bullet.gameObject.name);
            }
#endif
            for (int i = 0; i < candidates.Count; i++)
            {
                VehicleBattleBrain brain = candidates[i];
                if (brain == null)
                {
                    continue;
                }
                if (TryOne(brain, bullet))
                {
                    return true;
                }
            }
            // SE 全部没拦下：留给机枪一次机会（每发弹只有这一次，成败都算用过）
            return TryMg(selfBrain, bullet);
        }

        /// <summary>
        /// 记录本波又到达一发弹；本波第一次到达时随机抽出「要判定的那一发」。
        /// 只有被抽中的序号会进机枪判定，效果等于一波随机抽一发投骰。
        /// </summary>
        private static void NoteWave(FX_BulletBehaviourBase bullet)
        {
            if (bullet.Owner == null)
            {
                return;
            }
            BattleBrainBase owner = bullet.Owner.BattleBrain;
            if (!(owner is EnemyBattleBrain))
            {
                return;
            }
            MgWaveState state = MgWaveState.Of(owner);
            if (state == null || state.Used)
            {
                return;
            }
            state.Seen++;
            if (state.Pick < 0)
            {
                int n = state.Count > 0 ? state.Count : 1;
                state.Pick = UnityEngine.Random.Range(0, n);
            }
        }

        /// <summary>候选车：自己被最先，然后队伍里其它有人开的车（按到弹体的距离）。</summary>
        private static List<VehicleBattleBrain> Candidates(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet)
        {
            List<VehicleBattleBrain> list = new List<VehicleBattleBrain>();
            if (selfBrain is VehicleBattleBrain)
            {
                VehicleBattleBrain self = (VehicleBattleBrain)selfBrain;
                if (!self.IsDead && self.GetEntity() != null)
                {
                    list.Add(self);
                }
            }
            // 大弾（原版可迎击的炮击）与小弾口径现在都按原版 Interceptable 判定，
            // 不再区分弹型，队友车一律可以补位。
            if (TeamGuard < 0.5f)
            {
                return list;
            }
            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return list;
            }
            int limit = Mathf.Max(0, Mathf.RoundToInt(MaxHelpers));
            if (limit <= 0)
            {
                return list;
            }

            List<VehicleBattleBrain> helpers = new List<VehicleBattleBrain>();
            List<Vector3> points = new List<Vector3>();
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
                    if (selfBrain != null && brain.gameObject == selfBrain.gameObject)
                    {
                        continue;
                    }
                    if (helpers.Contains(brain))
                    {
                        continue;
                    }
                    helpers.Add(brain);
                    points.Add(brain.transform.position);
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("队伍车收集失败: " + e.Message);
            }

            if (helpers.Count == 0)
            {
                return list;
            }
            Vector3 p = bullet != null ? bullet.transform.position : Vector3.zero;
            List<int> order = new List<int>();
            for (int i = 0; i < helpers.Count; i++)
            {
                int at = order.Count;
                float d = (points[i] - p).sqrMagnitude;
                for (int j = 0; j < order.Count; j++)
                {
                    if ((points[order[j]] - p).sqrMagnitude > d)
                    {
                        at = j;
                        break;
                    }
                }
                order.Insert(at, i);
            }
            for (int i = 0; i < order.Count && list.Count < limit + 1; i++)
            {
                list.Add(helpers[order[i]]);
            }
            return list;
        }

        /// <summary>一台车对同一发弹的所有迎击 SE 依次掷骰（和原版「逐件判定、成功即停」一致）。</summary>
        private static bool TryOne(VehicleBattleBrain brain, FX_BulletBehaviourBase bullet)
        {
            VehicleEntity ve = brain.GetEntity();
            if (ve == null)
            {
                return false;
            }
            List<ItemVehicleWeaponEntity> weapons;
            try
            {
                weapons = ve.GetAllWeapons(includeBroken: true);
            }
            catch (Exception)
            {
                return false;
            }
            if (weapons == null)
            {
                return false;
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
                // 大破（LARGE_BROKEN）时 IsShotPossible 为 false，按原版：不能迎击
                if (!w.IsShotPossible())
                {
                    continue;
                }

                int chance = Mathf.CeilToInt((float)w.Accuracy * chip);
                int roll = UnityEngine.Random.Range(0, 100);
                if (chance < roll)
                {
                    continue;
                }

                w.UseBullet();
                brain.GetBrain().Intercept(bullet, w);
                bullet.gameObject.AddComponent<InterceptClaimed>();
                Show(bullet.transform.position);
                return true;
            }
            return false;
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

        /// <summary>
        /// 机枪迎击通道：SE 全部没成功时给一次机会。
        /// 每发弹只投一次骰，成败都记在 MgTried 上，之后不会再试第二次。
        /// 命中 = 机枪命中 × MgFactor；装了迎击芯片再乘芯片倍率，但封顶到机枪原始命中。
        /// </summary>
        private static bool TryMg(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet)
        {
            if (MgGuard < 0.5f)
            {
                return false;
            }
            if (bullet.GetComponent<MgTried>() != null)
            {
                return false;
            }
            // 先记账再掷骰：这一发无论成败，机枪都没有第二次机会
            bullet.gameObject.AddComponent<MgTried>();

            // 波次判定：敌人招式走硬判据（每次 PrepareCalculate 递增序号），其余发射者用时间窗兜底
            BattleBrainBase owner = bullet.Owner != null ? bullet.Owner.BattleBrain : null;
            MgWaveState wave = null;
            if (owner is EnemyBattleBrain)
            {
                wave = MgWaveState.Of(owner);
                if (wave == null || wave.Used)
                {
                    return false;
                }
                // 本波只对被随机抽中的那一发掷骰，抽签在 NoteWave 里做
                if (wave.Seen - 1 != wave.Pick)
                {
                    return false;
                }
            }
            else if (owner != null)
            {
                float now = Time.unscaledTime;
                if (owner != _mgWaveBrain || now - _mgWaveAt >= MgWave)
                {
                    _mgWaveBrain = owner;
                    _mgWaveAt = now;
                    _mgWaveHits = 0;
                }
                if (_mgWaveHits >= 1)
                {
                    return false;
                }
            }

            VehicleBattleBrain brain;
            ItemVehicleWeaponEntity weapon;
            if (!PickMg(selfBrain, bullet, out brain, out weapon))
            {
                return false;
            }
            if (!weapon.IsShotPossible())
            {
                return false;
            }

            float chip = ChipOf(brain.GetEntity());
            float mult = MgFactor;
            if (chip > 0f)
            {
                mult *= chip;
            }
            if (mult > 1f)
            {
                mult = 1f;
            }
            int acc = weapon.Accuracy;
            int chance = Mathf.CeilToInt((float)acc * mult);
            if (chance > acc)
            {
                chance = acc;
            }
            int roll = UnityEngine.Random.Range(0, 100);
            if (chance < roll)
            {
                return false;
            }

            weapon.UseBullet();
            brain.GetBrain().Intercept(bullet, weapon);
            bullet.gameObject.AddComponent<InterceptClaimed>();
            if (wave != null)
            {
                wave.Used = true;
            }
            else if (owner != null)
            {
                _mgWaveHits++;
            }
            Show(bullet.transform.position);
            return true;
        }

        /// <summary>每发弹只挑一门机枪：被瞄准的车自己优先，其次队伍里距弹最近的。</summary>
        private static bool PickMg(BattleBrainBase selfBrain, FX_BulletBehaviourBase bullet,
            out VehicleBattleBrain brain, out ItemVehicleWeaponEntity weapon)
        {
            brain = null;
            weapon = null;
            List<VehicleBattleBrain> list = Candidates(selfBrain, bullet);
            for (int i = 0; i < list.Count; i++)
            {
                VehicleBattleBrain b = list[i];
                if (b == null || b.IsDead)
                {
                    continue;
                }
                VehicleEntity ve = b.GetEntity();
                if (ve == null)
                {
                    continue;
                }
                List<ItemVehicleWeaponEntity> ws;
                try
                {
                    ws = ve.GetAllWeapons(includeBroken: true);
                }
                catch (Exception)
                {
                    continue;
                }
                if (ws == null)
                {
                    continue;
                }
                for (int j = 0; j < ws.Count; j++)
                {
                    ItemVehicleWeaponEntity w = ws[j];
                    if (w == null || w.MasterData == null)
                    {
                        continue;
                    }
                    if (w.MasterData.Type != MmItemVehicleWeapon.VehicleWeaponType.MACHINE_GUN)
                    {
                        continue;
                    }
                    if (!w.IsShotPossible())
                    {
                        continue;
                    }
                    brain = b;
                    weapon = w;
                    return true;
                }
            }
            return false;
        }

        /// <summary>弹体位置弹一个 STATE 飘字，沿用原版伤害飘字预制体，不另造 UI。</summary>
        private static void Show(Vector3 position)
        {
            if (Popup < 0.5f)
            {
                return;
            }
            try
            {
                if (GameObject.Find("Canvas - ScreenOverlay/DamagePopupCanvas") == null)
                {
                    return;
                }
                DamagePopup.Create(DamagePopup.TextType.STATE, position + Vector3.up * 2f, "INTERCEPT",
                    new Color(0.62f, 0.95f, 1f), new Color(0.12f, 0.5f, 0.85f));
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("迎击飘字失败: " + e.Message);
            }
        }
    }

    /// <summary>标记「这发弹已经安排拦截」，避免同一发弹被多台车各拦一次。</summary>
    internal class InterceptClaimed : MonoBehaviour
    {
    }

    /// <summary>标记「这发弹的机枪迎击已经掷过骰」，成败都不再重试。</summary>
    internal class MgTried : MonoBehaviour
    {
    }

    /// <summary>
    /// 敌人一次招式的波次标识：EnemyBattleBrain.PrepareCalculate 每被调用一次就递增序号，
    /// 同一次招式发射的所有弹共享同一序号，机枪在这批弹里最多拦一发。
    /// </summary>
    internal class MgWaveState : MonoBehaviour
    {
        internal int Seq;
        internal bool Used;
        internal int Count;   // 本波预计弹数（敌人招式 aimCount）
        internal int Seen;    // 本波已到达的弹数
        internal int Pick;    // 抽中的序号，-1 表示还没抽

        internal static MgWaveState Of(BattleBrainBase brain)
        {
            if (brain == null)
            {
                return null;
            }
            MgWaveState state = brain.GetComponent<MgWaveState>();
            if (state == null)
            {
                state = brain.gameObject.AddComponent<MgWaveState>();
            }
            return state;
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
                // 我方被瞄准：全队互保判定，成败都在这里定，原版那套不再跑（避免同一发弹掷两次骰）
                TeamIntercept.Handle(__instance, bullet);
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
                if (TeamIntercept.Handle(null, bullet))
                {
                    // 车拦下了：这一发已处理，跳过原版「愛国者」技能判定
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("步战迎击补丁异常: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(EnemyBattleBrain), "PrepareCalculate", typeof(string))]
    internal static class PatchEnemyActWave
    {
        private static void Prefix(EnemyBattleBrain __instance, string actId)
        {
            try
            {
                MgWaveState state = MgWaveState.Of(__instance);
                if (state == null)
                {
                    return;
                }
                state.Seq++;
                state.Used = false;
                state.Seen = 0;
                state.Pick = -1;
                state.Count = 0;
                MmEnemyAct.Param act = Singleton<MasterManager>.Instance.EnemyActs.Find(actId);
                if (act != null)
                {
                    state.Count = act.AimCount;
                }
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("招式波次标记失败: " + e.Message);
            }
        }
    }
}

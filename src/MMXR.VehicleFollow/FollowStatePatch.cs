using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Character.Movement;
using Mm24f.Core;
using Mm24f.Map;
using Mm24f.Library;
using UnityEngine;
using UnityEngine.AI;

namespace MMXR.VehicleFollow
{
    [HarmonyPatch(typeof(VehicleAiInput), "UpdateFollowState")]
    internal static class PatchUpdateFollowState
    {
        private static readonly Dictionary<int, bool> _takeover = new Dictionary<int, bool>();
        private static readonly Dictionary<int, float> _lastLog = new Dictionary<int, float>();
        private static readonly HashSet<int> _drivenCars = new HashSet<int>();
        private static readonly Dictionary<int, Vector3> _groundN = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, float> _groundAt = new Dictionary<int, float>();
        // 警戒视距缩放已拆到 MMXR 警戒（AggroRange.cs / mmxr-aggro.json），跟随不再持有这些字段。

        internal static bool IsDriven(GameObject go)
        {
            return go != null && _drivenCars.Contains(go.GetInstanceID());
        }

        /// <summary>这辆车是不是玩家当前主控的那辆（含切换主控角色之后）。</summary>
        internal static bool IsPlayerVehicle(GameObject go)
        {
            if (go == null)
            {
                return false;
            }
            try
            {
                CharacterBrainBase player = Singleton<GameManager>.Instance.GetPlayerBrain(nullable: true);
                if (player == null)
                {
                    return false;
                }
                Transform pt = player.transform;
                Transform gt = go.transform;
                return pt == gt || gt.IsChildOf(pt) || pt.IsChildOf(gt);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static FieldInfo _fRigidbody;
        private static FieldInfo _fAgent;
        private static FieldInfo _fBrain;
        private static FieldInfo _fBodyCollider;
        private static FieldInfo _fBehavior;

        // === 跟随位置（v1.11.7：左后 / 右后两个侧后位，仍不用尾迹） ===

        /// <summary>侧后位在玩家身后多少米（按玩家车头方向量）。留出倒车空间。</summary>
        private static float SlotBack = 15f;

        /// <summary>侧后位相对玩家车头中线的横向偏移：左后 −6 m、右后 +6 m。</summary>
        private static float SlotSide = 13f;

        /// <summary>同一侧第 2、3 辆车再往后错多少米。</summary>
        private static float SlotGap = 18f;






        /// <summary>车头前探多远开始找绕行方向。</summary>
        private static float AvoidProbeDist = 9f;







        /// <summary>
        /// 贴坡时允许的最大倾角。超过这个角度就不贴，按平地算——钢铁基地门口那种
        /// 石壁/坡口棱线会让射线法线几乎水平，车被"贴"成几十度的斜车身。
        /// </summary>
        private static float MaxTiltDeg = 25f;

        /// <summary>地面法线 y 分量低于这个值就不当"地"用（约 56° 以上坡面）。</summary>
        private static float MinGroundNormalY = 0.55f;







        private static readonly Collider[] _hitBuf = new Collider[16];

        // === 快速试错工装 ===

        /// <summary>模型中心（碰撞体包围盒中心，只保留 XZ）：所有距离判定都以它为基准。</summary>
        private static readonly Dictionary<int, Collider> _colCache = new Dictionary<int, Collider>();
        private static readonly List<int> _colPrune = new List<int>();

        /// <summary>清掉已经销毁的碰撞体键：长期逛图时 AI 车反复生成，键会越积越多。</summary>
        private static void PruneColliders()
        {
            _colPrune.Clear();
            foreach (KeyValuePair<int, Collider> kv in _colCache)
            {
                if (kv.Value == null)
                {
                    _colPrune.Add(kv.Key);
                }
            }
            for (int i = 0; i < _colPrune.Count; i++)
            {
                _colCache.Remove(_colPrune[i]);
            }
            _colPrune.Clear();
        }

        internal static Vector3 CenterXZ(Transform t)
        {
            if (t == null)
            {
                return Vector3.zero;
            }
            int key = t.GetInstanceID();
            Collider c;
            if (!_colCache.TryGetValue(key, out c) || c == null)
            {
                c = t.GetComponent<Collider>();
                _colCache[key] = c;
                if (_colCache.Count > 256)
                {
                    PruneColliders();
                }
            }
            if (c != null)
            {
                Vector3 p = c.bounds.center;
                p.y = t.position.y;
                return p;
            }
            return t.position;
        }

        /// <summary>Ctrl+F11：立刻按读档摆位重摆一次，不用重进存档就能复现"刚接管"场景。</summary>
        private static float _logNowUntil;

        internal static void ForceLog()
        {
            _logNowUntil = Time.unscaledTime + 0.3f;
        }

        /// <summary>Ctrl+F12：把跟随状态写成 CSV，事后看曲线，不用盯着实时日志。只在开发构建（-Dev）里存在。</summary>
#if MMXR_TELEMETRY
        private static bool _telemetry;
        private static float _nextTelemetry;
        private static string _telemetryPath;
        private const long TelemetryMaxBytes = 32L * 1024 * 1024;
        private static long _telemetryBytes;

        internal static bool ToggleTelemetry()
        {
            _telemetry = !_telemetry;
            _nextTelemetry = 0f;
            _telemetryPath = null;
            _telemetryBytes = 0;
            return _telemetry;
        }
#endif

        /// <summary>参数从 BepInEx\config\mmxr-tuning.json 读入：只改数值、不重编译、不重载。
        /// 热读只在 Debug 构建里存在（每秒查 mtime）；Release 只读一次。</summary>
        private static string _tunePath;
#if DEBUG
        private static DateTime _tuneStamp = DateTime.MinValue;
        private static float _nextTune;
#else
        private static bool _tuneLoaded;
#endif
        private static Dictionary<string, FieldInfo> _tuneFields;

        internal static void TickTuning()
        {
#if DEBUG
            if (Time.unscaledTime < _nextTune)
            {
                return;
            }
            _nextTune = Time.unscaledTime + 1f;
#else
            // Release：只读一次，之后不再碰磁盘
            if (_tuneLoaded)
            {
                return;
            }
            _tuneLoaded = true;
#endif
            if (_tunePath == null)
            {
                _tunePath = Path.Combine(Paths.ConfigPath, "mmxr-tuning.json");
            }
            try
            {
                if (!File.Exists(_tunePath))
                {
                    WriteTuningTemplate();
#if DEBUG
                    _tuneStamp = File.GetLastWriteTimeUtc(_tunePath);
#else
                    // Release 下模板是刚写出来的，让共享读取器别再冻在「文件不存在」那一次的结果上
                    MMXR.Shared.MxTuning.Invalidate();
#endif
                    return;
                }
#if DEBUG
                DateTime st = File.GetLastWriteTimeUtc(_tunePath);
                if (st == _tuneStamp)
                {
                    return;
                }
                _tuneStamp = st;
#endif
                ApplyTuning(File.ReadAllText(_tunePath));
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("参数文件读取失败: " + e.Message);
            }
        }

        private static Dictionary<string, FieldInfo> TuneFields()
        {
            if (_tuneFields != null)
            {
                return _tuneFields;
            }
            _tuneFields = new Dictionary<string, FieldInfo>();
            foreach (FieldInfo fi in typeof(PatchUpdateFollowState).GetFields(
                         BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (fi.FieldType == typeof(float) && !fi.Name.StartsWith("_", StringComparison.Ordinal))
                {
                    _tuneFields[fi.Name] = fi;
                }
            }
            return _tuneFields;
        }

        private static void WriteTuningTemplate()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            Dictionary<string, FieldInfo> fields = TuneFields();
            List<string> names = new List<string>(fields.Keys);
            names.Sort(StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                float v = (float)fields[names[i]].GetValue(null);
                sb.Append("  \"").Append(names[i]).Append("\": ")
                  .Append(v.ToString("0.###", CultureInfo.InvariantCulture))
                  .AppendLine(i + 1 < names.Count ? "," : "");
            }
            sb.AppendLine("}");
            File.WriteAllText(_tunePath, sb.ToString());
            Core.Log.LogInfo("已生成参数模板 " + _tunePath + "（改完保存即生效，不用重编译）");
        }

        private static void ApplyTuning(string text)
        {
            Dictionary<string, FieldInfo> fields = TuneFields();
            int hit = 0;
            foreach (Match m in Regex.Matches(text, "\"([A-Za-z_][A-Za-z0-9_]*)\"\\s*:\\s*(-?[0-9.]+)"))
            {
                FieldInfo fi;
                if (!fields.TryGetValue(m.Groups[1].Value, out fi))
                {
                    continue;
                }
                float v;
                if (!float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                {
                    continue;
                }
                fi.SetValue(null, v);
                hit++;
            }
            Core.Log.LogInfo("参数已更新（" + hit + " 项）");
        }

#if MMXR_TELEMETRY
        internal static void TickTelemetry(float gap, int order, string id, Rigidbody rb, Transform t, float playerSpeed)
        {
            if (!_telemetry)
            {
                return;
            }
            if (Time.unscaledTime < _nextTelemetry)
            {
                return;
            }
            _nextTelemetry = Time.unscaledTime + 0.2f;
            if (_telemetryPath == null)
            {
                _telemetryPath = Path.Combine(Paths.ConfigPath, "mmxr-telemetry.csv");
                try
                {
                    string header = "t,id,order,gap,speed_rb,yaw,pitch,roll,playerSpeed\n";
                    File.WriteAllText(_telemetryPath, header);
                    _telemetryBytes = header.Length;
                }
                catch (Exception)
                {
                    // 写不了就算了，别影响跟随
                }
            }
            try
            {
                Vector3 v = rb != null ? rb.velocity : Vector3.zero;
                float sp = new Vector2(v.x, v.z).magnitude;
                Vector3 e = t.eulerAngles;
                string line = string.Format(CultureInfo.InvariantCulture,
                    "{0:F2},{1},{2},{3:F2},{4:F2},{5:F1},{6:F1},{7:F1},{8:F2}\n",
                    Time.unscaledTime, id, order, gap, sp, e.y, e.x, e.z, playerSpeed);
                // 硬上限：单文件 32 MB。到顶就写一行收尾并自己关掉，误触后一直开着也不会把盘写满。
                if (_telemetryBytes + line.Length > TelemetryMaxBytes)
                {
                    File.AppendAllText(_telemetryPath, "# 已到 32 MB 上限，遥测自动停止\n");
                    _telemetry = false;
                    _telemetryPath = null;
                    Core.Event("CSV 遥测 已到 32 MB 上限，自动停止");
                    return;
                }
                File.AppendAllText(_telemetryPath, line);
                _telemetryBytes += line.Length;
            }
            catch (Exception)
            {
                _telemetry = false;
            }
        }
#endif


        // LayerMask.GetMask 每次都拼字符串，缓存一次就够
        private static LayerMask _fieldMask = -1;
        internal static LayerMask FieldMask()
        {
            if (_fieldMask.value < 0)
            {
                _fieldMask = LayerMask.GetMask(Const.FIELD_COLLISION);
            }
            return _fieldMask;
        }

        // 每辆车的实际行驶速度（跟随驱动自己维护），用来做加减速限幅
        private static readonly Dictionary<int, float> _stuckSince = new Dictionary<int, float>();

        /// <summary>玩家停车后开始"就地熄火"计时的起点。</summary>

        /// <summary>
        /// 刚接管/刚摆位、玩家还没起步的车，标记成"原地等"。
        /// 读档时车被摆在玩家侧旁 9 m、车身和玩家同向，而编队槽位在身后 15 m，
        /// 一接管就追槽位会先朝前蹭一段再掉头，看起来就是"自动往前慢慢走"。
        /// </summary>

        /// <summary>就地熄火计时期间最近到过的距离，用来判断还在不在往里挤。</summary>

        /// <summary>就地熄火日志的节流：每辆车 5 s 最多一条，否则特别能刷屏。</summary>

        /// <summary>
        /// 本段跟随里离槽位最近过的距离。只有真的拉近了才算"有进展"，
        /// 用来把手在原地小幅摆动和真正的位移区分开。
        /// </summary>

        // 不忽略碰撞：和玩家车、和别的队友车都按物理实打实碰。
        // 不挤压靠的是单列排队的固定车距差（10 / 20 / 30 m），而不是关碰撞。

        // 编队序号：0 是离玩家最近的那辆，往后依次远一辆（10 / 20 / 30 m）
        private static readonly Dictionary<int, int> _orderOf = new Dictionary<int, int>();
        private static readonly Dictionary<int, float> _sizeOf = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _laneTouch = new Dictionary<int, float>();

        /// <summary>
        /// 按车身尺寸排编队序号：最小的一辆排最前（离玩家最近 10 m），
        /// 依次 20 / 30 m。尺寸取 BoxCollider 的本地最长边（与车头朝向无关）。
        /// </summary>
        private static void SlotOrderFor(int key, Collider body, out int order)
        {
            float size = 6f;
            if (body != null)
            {
                // 优先读 BoxCollider 的本地尺寸（与车头朝向无关），世界 AABB 会随车头转动漂移，
                // 导致两辆差 20 cm 的车被量成同尺寸、排序失去意义。
                BoxCollider box = body as BoxCollider;
                if (box != null)
                {
                    Vector3 s = box.size;
                    Vector3 sc = box.transform.lossyScale;
                    size = Mathf.Max(s.x * Mathf.Abs(sc.x), s.z * Mathf.Abs(sc.z));
                }
                else
                {
                    Vector3 b = body.bounds.size;
                    size = Mathf.Max(b.x, b.z);
                }
            }
            float now = Time.unscaledTime;
            _laneTouch[key] = now;

            // 尺寸只在这辆车第一次登记时量一次：世界 AABB 会随车头转动漂移，
            // 若每帧重测会反复触发重排、两辆车来回换位。
            if (!_sizeOf.ContainsKey(key))
            {
                _sizeOf[key] = size;
                RebalanceOrder(now);
            }

            order = _orderOf.TryGetValue(key, out int o) ? o : 0;
        }

        /// <summary>
        /// 按当前所有在编车辆重排编队序号。5 s 没被 SlotOrderFor 调到的车（换车、下车、
        /// 开回基地）从排序里剔掉，否则会白占一个位、把后面的车顶到更远处。
        /// </summary>
        private static void RebalanceOrder(float now)
        {
            List<int> dead = new List<int>();
            foreach (KeyValuePair<int, float> kv in _laneTouch)
            {
                if (now - kv.Value > 5f)
                {
                    dead.Add(kv.Key);
                }
            }
            for (int i = 0; i < dead.Count; i++)
            {
                _laneTouch.Remove(dead[i]);
                _sizeOf.Remove(dead[i]);
                _orderOf.Remove(dead[i]);
            }

            List<int> keys = new List<int>(_sizeOf.Keys);
            keys.Sort(delegate (int a, int b)
            {
                float d = _sizeOf[a] - _sizeOf[b];
                if (Mathf.Abs(d) > 0.01f)
                {
                    return d < 0f ? -1 : 1;
                }
                return a - b;
            });

            for (int i = 0; i < keys.Count; i++)
            {
                _orderOf[keys[i]] = i;
            }
        }

        private static void EnsureFields()
        {
            if (_fBrain != null)
            {
                return;
            }
            _fRigidbody = AccessTools.Field(typeof(VehicleAiInput), "_rigidbody");
            _fAgent = AccessTools.Field(typeof(VehicleAiInput), "_agent");
            _fBrain = AccessTools.Field(typeof(VehicleAiInput), "_brain");
            _fBodyCollider = AccessTools.Field(typeof(VehicleAiInput), "_bodyCollider");
            _fBehavior = AccessTools.Field(typeof(VehicleAiInput), "_behavior");
            if (_fRigidbody == null || _fAgent == null || _fBrain == null)
            {
                throw new InvalidOperationException("VehicleAiInput 私有字段定位失败");
            }
        }

        internal static void SetBehavior(VehicleBehavior vb, bool active)
        {
            if (vb != null && vb.enabled != active)
            {
                vb.enabled = active;
            }
        }

        // === 原版跟随模式（v1.11.50） ===
        // 借原版 VehicleAiInput.UpdateFollowState + GroundedMovement 的驾驶：路径交给 NavMeshAgent，
        // 朝向与坡度按原版那套（夹角降速、按地面法线倾斜），只把"追谁"从战斗目标换成玩家槽位。
        // 速度按中心距自己给（原版只在战斗里跑，_speed 是车本身的极速）。

        private static float NativeSpeedK = 1f;
        private static float NativeSpeedCap = 20f;
        private static float NativeStopDist = 4.5f;
        private static float NativeTurnDeg = 60f;
        /// <summary>
        /// 近距死区：与玩家车中心距在这个范围内直接熄火、不挪位。
        /// 一车位按战车全长的 7~10 m 折中取 14 m（约 1.5 个车位），想更远/更近只改 mmxr-tuning.json。
        /// </summary>
        private static float NearHoldDist = 14f;
        private static float NativeResumeDist = 8f;
        private static float LogInterval = 30f;
        private static float FollowBack = 16f;

        /// <summary>
        /// 步行时按 Interact 能上车的最远距离（米，玩家与车中心距）。
        /// 原版靠角色身上 ActionDetector 触发盒碰车的 ActionTarget，HIDING 时车贴人所以永远够得着；
        /// 车改成 FOLLOW 停在身后后，这里直接把 20 m 内最近的战车塞给检测器。
        /// </summary>
        private static float BoardingReach = 20f;

        internal static float BoardingReachMeters
        {
            get { return BoardingReach; }
        }

        /// <summary>
        /// 三档，实测口径见 CHANGELOG「静止贴坡姿态」：
        /// 0 = 双方都写：脚本 Slerp(10*dt) + 原版 Lerp(0.05) 每帧互拉（旧行为，横滚极差 2.09°）。
        /// 1 = 纯物理：Prefix 吞掉原版 UpdateFollowState，且脚本不写 rotation，姿态只由 WheelCollider 解。
        ///     实测**更差**：坡上静止俯仰极差 5.61°、偏航 30 s 自转 18.8°（重力分量无约束）。
        /// 2 = 单写入：保留原版体，只把脚本那句 Slerp 关掉，让原版 Lerp 0.05 独占姿态。
        ///     实测静止俯仰极差 0.01°、横滚 0.07°、偏航 0.24°，移动跟随一切正常。默认。
        /// </summary>
        internal static float PhysicsTakeover = 2f;

        private static readonly Dictionary<int, float> _nativeOrigSpeed = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _nativeYaw = new Dictionary<int, float>();
        private static readonly HashSet<int> _nativeHold = new HashSet<int>();
        private static readonly Dictionary<int, Transform> _carT = new Dictionary<int, Transform>();
        private static readonly Dictionary<int, Vector3> _natNow = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, Vector3> _natFwd = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, Vector3> _natPos = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, float> _lastAnomaly = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _natAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, string> _lastWhy = new Dictionary<int, string>();

        private static void RestoreNativeSpeed(VehicleAiInput inst, VehicleBrain brain)
        {
            int key = inst != null ? inst.GetInstanceID() : 0;
            float v;
            if (_nativeOrigSpeed.TryGetValue(key, out v) && brain != null && brain.Movement != null)
            {
                brain.Movement.Speed = v;
            }
            _nativeOrigSpeed.Remove(key);
            _nativeYaw.Remove(key);
            
            _nativeHold.Remove(key);
            _natPos.Remove(key);
            _lastAnomaly.Remove(key);
            _natAt.Remove(key);
            _lastWhy.Remove(key);
        }

        private static bool NativeFollowTick(VehicleAiInput inst, Transform t, Rigidbody rb,
            NavMeshAgent agent, VehicleBrain brain, VehicleBehavior behavior, int key)
        {
            if (rb == null || agent == null || brain == null)
            {
                return false;
            }

            GameManager gm = Singleton<GameManager>.Instance;
            CharacterBrainBase player = gm.GetPlayerBrain(nullable: true);
            if (player == null)
            {
                return false;
            }

            VehicleEntity ent = brain.GetEntity();
            if (ent == null)
            {
                return false;
            }

            // 每帧一进来就登记自己的中心：串联时后车读前车上一次写的值（差一帧无感），
            // 不放在函数末尾，避免中途 return 时位置表停在旧值上
            Vector3 selfCenter = CenterXZ(t);
            _natNow[key] = selfCenter;
            _carT[key] = t;

            Collider body = _fBodyCollider != null ? (Collider)_fBodyCollider.GetValue(inst) : null;
            int order;
            SlotOrderFor(key, body, out order);
            float back = FollowBack;
            Vector3 slot = Vector3.zero;

            int chainUse = -1;
            int chainPk = -1;
            // 正后串联：0 号贴玩家正后方（FollowBack），1 号贴 0 号正后方（同样 FollowBack），
            // 再往后同理。两段距离共用一个参数 FollowBack。
            {
                Vector3 basePos;
                Vector3 baseFwd;
                bool usePrev = false;
                int prevKey = -1;
                Vector3 prevPos = Vector3.zero;
                Vector3 prevFwd = Vector3.zero;
                if (order > 0)
                {
                    foreach (KeyValuePair<int, int> kv in _orderOf)
                    {
                        if (kv.Value == order - 1 && kv.Key != key)
                        {
                            prevKey = kv.Key;
                            break;
                        }
                    }
                    chainPk = prevKey;
                    Transform prevT;
                    if (prevKey != -1 && _carT.TryGetValue(prevKey, out prevT) && prevT != null)
                    {
                        prevPos = CenterXZ(prevT);
                    }
                    if (prevKey != -1 && _carT.ContainsKey(prevKey) && _carT[prevKey] != null)
                    {
                        Vector3 pf;
                        if (_natFwd.TryGetValue(prevKey, out pf))
                        {
                            prevFwd = pf;
                        }
                        else
                        {
                            prevFwd = player.transform.forward;
                        }
                        usePrev = true;
                    }
                }

                if (usePrev)
                {
                    chainUse = 1;

                    basePos = prevPos;
                    baseFwd = prevFwd;
                }
                else
                {
                    chainUse = 0;
                    basePos = CenterXZ(player.transform);
                    baseFwd = player.transform.forward;
                }
                baseFwd.y = 0f;
                if (baseFwd.sqrMagnitude < 1e-4f)
                {
                    baseFwd = Vector3.forward;
                }
                else
                {
                    baseFwd.Normalize();
                }

                bool found = false;
                // 正后方被压就往基准车方向一档档收（每次 3 m，最多到 4 m），
                // 别一步就退回老的侧后槽位——那会把后车甩到侧面去
                for (float b = FollowBack; b >= 4f; b -= 3f)
                {
                    Vector3 cand = basePos - baseFwd * b;
                    cand.y = t.position.y;
                    if (!Blocked(cand, body, baseFwd, FieldMask()))
                    {
                        slot = cand;
                        back = b;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    // 正后方 4~16 m 全被压：才退到侧后槽位。这一步含 1~3 次重叠检测，
                    // 所以不能像以前那样每帧先算一遍再被串联覆盖。
                    slot = SlotPoint(player, t, body, FieldMask(), order, out back);
                }
            }

            Vector3 cc = CenterXZ(t);
            float dt = Time.deltaTime;
            // gapSlot = 到槽位点（决定走不走），gapPlayer = 到玩家车中心（决定让不让）。
            // 两个距离分开命名：混用一个曾导致"离玩家还有 15 m 却按 4.5 m 熄火"的误判。
            float gapSlot = new Vector2(cc.x - slot.x, cc.z - slot.z).magnitude;
            Vector3 pc = CenterXZ(player.transform);
            float gapPlayer = new Vector2(cc.x - pc.x, cc.z - pc.z).magnitude;

            // 只跟随，不摆位：跑丢了也自己开回来，不瞬移。

            if (!agent.enabled)
            {
                return false;
            }
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.isStopped = false;
            if (!agent.isOnNavMesh)
            {
                if (!agent.Warp(t.position))
                {
                    return false;
                }
            }

            float now = Time.unscaledTime;
            float pSpeed = 0f;
            Rigidbody pBody = player.GetComponent<Rigidbody>();
            if (pBody != null)
            {
                Vector3 pv = pBody.velocity;
                pSpeed = new Vector2(pv.x, pv.z).magnitude;
            }

            // 到槽位熄火的迟滞：进 NativeStopDist 圈熄火，掉到 NativeResumeDist 外才再起步（防在槽位附近绕圈）。
            // 没有起步/停车延迟：玩家一动本车就动，玩家一停本车就跟到圈里停。
            bool hold = _nativeHold.Contains(key);
            if (!hold && gapSlot <= NativeStopDist)
            {
                hold = true;
                _nativeHold.Add(key);
            }
            else if (hold && gapSlot > NativeResumeDist)
            {
                hold = false;
                _nativeHold.Remove(key);
                _natPos.Remove(key);
                _natAt.Remove(key);
                _lastWhy.Remove(key);
                _lastAnomaly.Remove(key);
            }

            // 近距死区：与玩家车中心距在 NearHoldDist（默认 14 m ≈ 1.5 个车位）以内原地不动。
            bool nearHold = gapPlayer <= NearHoldDist;

            // 这一帧走不走，两个条件一次判完：压进槽位圈 / 离玩家车太近。
            float speed = hold || nearHold
                ? 0f
                : Mathf.Clamp((gapSlot - NativeStopDist) * NativeSpeedK, 0f, NativeSpeedCap);

            MovementBase mv = brain.Movement;
            if (mv == null)
            {
                return false;
            }
            if (!_nativeOrigSpeed.ContainsKey(key))
            {
                // 原版 _speed 是车的极速，退出跟随（进战斗）要还回去，否则战斗里一档都跑不动
                _nativeOrigSpeed[key] = mv.Speed;
            }

            Vector3 dir;
            if (speed <= 0.05f)
            {
                mv.StopMoving();
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                dir = Vector3.zero;
            }
            else
            {
                mv.MoveTo(slot);

                // 路径方向：取 agent.steeringTarget（原版 GroundedMovement.PositionMoveTo 用的就是它），
                // 不能用 agent.nextPosition 当方向——updatePosition 关掉后 agent 内部位置会滞后，
                // 差值会随时间越跑越歪，方向会来回翻。
                Vector3 v = agent.hasPath ? agent.steeringTarget - t.position : Vector3.zero;
                v.y = 0f;
                dir = v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.zero;
                if (dir == Vector3.zero)
                {
                    // 路径断了/被卡住（沙丘上 navmesh 常见）：退回直线朝槽位
                    Vector3 fall = slot - cc;
                    fall.y = 0f;
                    dir = fall.sqrMagnitude > 1e-4f ? fall.normalized : t.forward;
                }

                // 照原版的"按夹角降速"：方向越拧越慢，否则 20 m/s 配 60°/s 的转向，
                // 转弯半径接近 19 m，车会绕着玩家画圈，永远压不进槽位。
                Vector3 fwdFlat = t.forward;
                fwdFlat.y = 0f;
                float bend = fwdFlat.sqrMagnitude > 1e-4f
                    ? Vector3.Angle(fwdFlat, dir)
                    : 0f;
                float bendScale = Mathf.Clamp(1f - bend / 90f, 0.15f, 1f);
                speed *= bendScale;

                mv.Speed = speed;
                rb.velocity = new Vector3(dir.x * speed, rb.velocity.y, dir.z * speed);
            }

            // 朝向：按 NativeTurnDeg 限速转向路径方向
            float yaw = t.eulerAngles.y;
            float savedYaw;
            if (_nativeYaw.TryGetValue(key, out savedYaw))
            {
                yaw = savedYaw;
            }
            if (dir != Vector3.zero)
            {
                Quaternion from = Quaternion.Euler(0f, yaw, 0f);
                Quaternion to = Quaternion.LookRotation(dir, Vector3.up);
                yaw = Quaternion.RotateTowards(from, to, Mathf.Max(1f, NativeTurnDeg) * dt).eulerAngles.y;
            }
            _nativeYaw[key] = yaw;

            // 坡度：照原版 UpdateFollowState 的做法（法线→倾斜，超过 MaxTiltDeg 当平地）。
            // 法线 0.1 s 刷一次就够：贴坡姿态本身有 10f*dt 插值，逐帧重射是白烧物理查询。
            Vector3 normal;
            float gAt = 0f;
            bool gCached = _groundN.TryGetValue(key, out normal) && _groundAt.TryGetValue(key, out gAt);
            if (!gCached || Time.unscaledTime >= gAt)
            {
                normal = Vector3.up;
                if (Physics.Raycast(t.position + Vector3.up * 2f, Vector3.down, out RaycastHit gh, 8f, FieldMask()))
                {
                    Vector3 n = gh.normal;
                    if (Vector3.Angle(n, Vector3.up) <= MaxTiltDeg && n.y >= MinGroundNormalY)
                    {
                        normal = n;
                    }
                }
                _groundN[key] = normal;
                _groundAt[key] = Time.unscaledTime + 0.1f;
            }
            if (PhysicsTakeover < 0.5f)
            {
                Quaternion tilt = Quaternion.FromToRotation(Vector3.up, normal);
                t.rotation = Quaternion.Slerp(t.rotation, tilt * Quaternion.Euler(0f, yaw, 0f), Mathf.Clamp01(10f * dt));
            }
            // PhysicsTakeover=1：这里不写 t.rotation。姿态交给 WheelCollider，
            // 与玩家驾驶走同一条物理路径；写完再被原版 Lerp 覆盖正是车身往复的根源。

            // 诊断：默认 LogInterval 一条；只在倾角过大 / 卡住 / 贴到玩家车时额外打一条异常。
            float tiltDeg = Vector3.Angle(normal, Vector3.up);

            // 卡住：给着速度、4 s 内车身实际位移不足 0.5 m（按位移算，别用剩距，免得追车路上误报）
            Vector3 cpos = CenterXZ(t);
            Vector3 anchor;
            if (!_natPos.TryGetValue(key, out anchor) || (cpos - anchor).magnitude >= 0.5f)
            {
                _natPos[key] = cpos;
                _natAt[key] = now;
            }
            float stillSince;
            bool stuck = speed > 2f
                && now - (_natAt.TryGetValue(key, out stillSince) ? stillSince : now) > 4f;

            // 异常只在刚出现时报，且同一台车 20 s 内最多一条
            string why = tiltDeg >= 15f ? "倾角" : (stuck ? "卡住" : null);
            string lastWhy;
            bool isNew = why != null && why != (_lastWhy.TryGetValue(key, out lastWhy) ? lastWhy : null);
            float sinceAnomaly;
            bool anomalyQuiet = now - (_lastAnomaly.TryGetValue(key, out sinceAnomaly) ? sinceAnomaly : -999f) >= 20f;
            if (why != null)
            {
                _lastWhy[key] = why;
            }
            else
            {
                _lastWhy.Remove(key);
            }

            float lastLog;
            bool periodic = now - (_lastLog.TryGetValue(key, out lastLog) ? lastLog : -999f) >= LogInterval;
            bool manual = now < _logNowUntil;
            if (manual || periodic || (isNew && anomalyQuiet))
            {
                if (!manual)
                {
                    _lastAnomaly[key] = now;
                }
                _lastLog[key] = now;
                float sep = -1f;
                foreach (KeyValuePair<int, Vector3> kv in _natPos)
                {
                    if (kv.Key == key)
                    {
                        continue;
                    }
                    float d = new Vector2(kv.Value.x - cpos.x, kv.Value.z - cpos.z).magnitude;
                    if (sep < 0f || d < sep)
                    {
                        sep = d;
                    }
                }
                Core.Log.LogInfo(string.Format(
                    "NATIVE{10} {0} ord={8} gapSlot={1:F1} gap={2:F1} sep={11:F1} chain={12} spd={3:F1} dir=({4:F2},{5:F2}) yaw={6:F0} tilt={7:F0} pSpeed={9:F1} kin={13} v={14:F2} av={15:F2} dNP={16:F1} rot=({17:F2},{18:F2},{19:F2}) w=({20:F3},{21:F3},{22:F3})",
                    ent.EntityId, gapSlot, gapPlayer, speed, dir.x, dir.z, yaw, tiltDeg, order, pSpeed,
                    manual ? "!F9" : (why != null ? "!" + why : ""), sep, chainUse,
                    rb != null && rb.isKinematic,
                    rb != null ? new Vector2(rb.velocity.x, rb.velocity.z).magnitude : -1f,
                    agent != null ? new Vector2(agent.velocity.x, agent.velocity.z).magnitude : -1f,
                    agent != null ? new Vector2(agent.nextPosition.x - t.position.x, agent.nextPosition.z - t.position.z).magnitude : -1f,
                    t.eulerAngles.x, t.eulerAngles.y, t.eulerAngles.z,
                    rb != null ? rb.angularVelocity.x : 0f,
                    rb != null ? rb.angularVelocity.y : 0f,
                    rb != null ? rb.angularVelocity.z : 0f));
#if MMXR_TELEMETRY
            TickTelemetry(gapPlayer, order, ent.EntityId, rb, t, pSpeed);
#endif
            }

            _takeover[key] = true;
            // 登记为"本插件驱动的车"：PatchCapSpeed 据此对本车跳过自身极速上限。
            // 玩家切去开这辆车、进战斗、退出跟随都在 Prefix 里 Remove。
            _drivenCars.Add(inst.gameObject.GetInstanceID());
            SetBehavior(behavior, true);

            // 记录本车朝向，ChainMode=1 时给后一台车算"右后方"用
            Vector3 fkv = t.forward;
            fkv.y = 0f;
            _natFwd[key] = fkv.sqrMagnitude > 1e-4f ? fkv.normalized : Vector3.forward;
            _natNow[key] = CenterXZ(t);
            // PhysicsTakeover=1 时返回 false，把原版 UpdateFollowState 整个吞掉：
            //   _rigidbody.velocity = agent.nextPosition - transform.position  （伪物理位移当速度）
            //   transform.rotation = Quaternion.Lerp(..., 0.05f)                （第二个旋转写入器）
            // 这两句与我们的写入同帧互拉，是车身微摆的直接来源。
            // 0/1 保留原版体；2 = 只让原版那句 Lerp 写姿态，我们不写（单写入者对照）。
            return PhysicsTakeover < 0.5f || PhysicsTakeover > 1.5f;
        }

        private static bool Prefix(VehicleAiInput __instance)
        {
            int key = __instance.GetInstanceID();

            try
            {
                EnsureFields();

                Transform t = __instance.transform;
                Rigidbody rigidbody = (Rigidbody)_fRigidbody.GetValue(__instance);
                NavMeshAgent agent = (NavMeshAgent)_fAgent.GetValue(__instance);
                VehicleBrain brain = (VehicleBrain)_fBrain.GetValue(__instance);
                VehicleBehavior behavior = _fBehavior != null ? _fBehavior.GetValue(__instance) as VehicleBehavior : null;

                bool taken;
                bool wasTaken = _takeover.TryGetValue(key, out taken) && taken;

                // 玩家自己开的那辆永远不接管
                GameManager gameManager = Singleton<GameManager>.Instance;
                VehicleEntity selfVehicle = null;
                try
                {
                    HumanEntity leader = gameManager.GetLeaderHumanEntity(considerIronbase: true);
                    if (leader != null)
                    {
                        selfVehicle = leader.GetVehicle();
                    }
                }
                catch (Exception)
                {
                }
                VehicleEntity ownEntity = brain.GetEntity();
                bool isPlayerCar = selfVehicle != null && ownEntity != null && ownEntity.EntityId == selfVehicle.EntityId;

                if (isPlayerCar)
                {
                    if (wasTaken)
                    {
                        if (agent != null)
                        {
                            agent.updatePosition = false;
                            agent.updateRotation = false;
                            agent.isStopped = false;
                            if (agent.enabled && agent.isOnNavMesh)
                            {
                                agent.Warp(t.position);
                            }
                        }
                        if (rigidbody != null)
                        {
                            rigidbody.isKinematic = false;
                        }
                        SetBehavior(behavior, true);
                        RestoreNativeSpeed(__instance, brain);
                        _drivenCars.Remove(__instance.gameObject.GetInstanceID());
                        _takeover[key] = false;
                    }
                    return true;
                }

                if (BattleManager.IsInWar)
                {
                    // 交回原版：恢复原版驱动方式（脚本写 velocity，agent 不直接动 transform）
                    if (wasTaken)
                    {
                        if (agent != null)
                        {
                            agent.updatePosition = false;
                            agent.updateRotation = false;
                            agent.isStopped = false;
                            // 接管期间 transform 是直写的，agent 内部位置会滞后，必须同步回去，
                            // 否则原版战斗跟随会把车瞬移到旧位置或原地打转。
                            if (agent.enabled && agent.isOnNavMesh)
                            {
                                agent.Warp(t.position);
                            }
                        }
                        if (rigidbody != null)
                        {
                            rigidbody.isKinematic = false;
                        }
                        SetBehavior(behavior, true);
                        RestoreNativeSpeed(__instance, brain);
                        _drivenCars.Remove(__instance.gameObject.GetInstanceID());
                        _takeover[key] = false;
                    }
                    return true;
                }

                // 跟随只有 NativeFollowTick 一条实现。它拿不到玩家/实体/navmesh 时返回 false，
                // 这里把驾驶交回原版跟随（不再有第二套刚体驱动实现）。
                if (NativeFollowTick(__instance, t, rigidbody, agent, brain, behavior, key))
                {
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("UpdateFollowState 补丁异常: " + e.Message);
                return true;
            }
        }


        /// <summary>
        /// 取槽位：左后 / 右后两个侧后位，仍然不用尾迹。
        /// order 偶数走左后、奇数走右后，同一侧的第 2 辆再往后错 SlotGap。
        /// 高度直接抄自己脚下的高度（距离只算平面，纵向不参与判定）。
        /// </summary>
        private static Vector3 SlotPoint(CharacterBrainBase player, Transform self, Collider body, LayerMask mask, int order, out float back)
        {
            Vector3 pp = CenterXZ(player.transform);
            Vector3 fwd = player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f)
            {
                fwd = Vector3.forward;
            }
            else
            {
                fwd.Normalize();
            }
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            int pair = order / 2;                       // 同一侧的第几辆
            float side = (order % 2 == 0) ? -1f : 1f;   // 偶数左后、奇数右后
            back = SlotBack + pair * SlotGap;

            Vector3 mid = pp - fwd * back;
            Vector3 cand = mid + right * (side * SlotSide);
            cand.y = self.position.y;

            // 侧位压到岩石/建筑：先回中线，中线也压就把纵向距离往玩家方向收 3 m。
            // 三次都不行就照中线上那个点走，交给卡死检测与摆位兜底。
            if (Blocked(cand, body, fwd, mask))
            {
                Vector3 midPt = mid;
                midPt.y = self.position.y;
                cand = midPt;
                if (Blocked(cand, body, fwd, mask) && back > 6f)
                {
                    Vector3 closer = pp - fwd * (back - 3f);
                    closer.y = self.position.y;
                    if (!Blocked(closer, body, fwd, mask))
                    {
                        cand = closer;
                    }
                }
            }

            return cand;
        }

        /// <summary>候选点是否压到地形/建筑。盒子抬到地面之上，免得把脚下沙丘判成障碍。</summary>
        private static bool Blocked(Vector3 p, Collider body, Vector3 forward, LayerMask mask)
        {
            Vector3 size = body != null ? body.bounds.size : new Vector3(6f, 3f, 9f);
            Vector3 half = new Vector3(Mathf.Max(1.5f, size.x * 0.45f), 1.2f, Mathf.Max(2f, size.z * 0.45f));
            Vector3 center = p + Vector3.up * (half.y + 1.2f);
            Quaternion rot = Quaternion.LookRotation(forward, Vector3.up);
            return Physics.OverlapBoxNonAlloc(center, half, _hitBuf, rot, mask) > 0;
        }

        private static bool IsWall(Vector3 origin, Vector3 dir, LayerMask mask)
        {
            RaycastHit hit;
            if (!Physics.Raycast(origin, dir, out hit, AvoidProbeDist, mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
            return hit.normal.y < 0.72f;    // 约 44° 以上算墙；再陡的坡车爬不上去，硬冲就是卡住
        }

        /// <summary>
        /// 借用原版摆车逻辑 Utils.FindSafePositionForVehicle：地形射线 → NavMesh 采样 →
        /// BoxCast 贴地 → CheckBox 避让（FIELD/WALL/BULLET/Pc0~3/Characters）→ 路径长度校验。
        /// 尺寸口径与原版 ExitHidingState 一致：车体碰撞盒 + Const.VEHICLE_BODY_MARGIN。
        /// forwardDeg 是期望朝向，targetAngle 是搜索起始方位角（度），返回 false 表示附近放不下。
        /// </summary>
        internal static bool SeatByVanilla(Collider body, Vector3 center, float forwardDeg, float targetAngle,
            float radiusStart, float radiusStep, out Vector3 pos, out Quaternion rot)
        {
            pos = center;
            rot = Quaternion.identity;
            try
            {
                BoxCollider box = body as BoxCollider;
                Vector3 size = (box != null ? box.size : new Vector3(6.4f, 1f, 9.5f)) + Const.VEHICLE_BODY_MARGIN;
                return Utils.FindSafePositionForVehicle(out pos, out rot, size, center, forwardDeg, radiusStart, radiusStep, targetAngle);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>取某辆车自己的车身碰撞盒（VehicleAiInput._bodyCollider）。</summary>
        internal static Collider BodyOf(VehicleAiInput ai)
        {
            return _fBodyCollider != null && ai != null ? (Collider)_fBodyCollider.GetValue(ai) : null;
        }
    }
}

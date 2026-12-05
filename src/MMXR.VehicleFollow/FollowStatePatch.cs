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
        private static readonly Dictionary<int, float> _probeAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, Vector3> _probePos = new Dictionary<int, Vector3>();
        private static readonly HashSet<int> _stuck = new HashSet<int>();
        private static readonly Dictionary<int, int> _stuckCount = new Dictionary<int, int>();
        private static readonly HashSet<int> _needSpawn = new HashSet<int>();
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
        private static FieldInfo _fTrailType;
        private static FieldInfo _fMaxSteering;
        private static FieldInfo _fSteeringRate;

        // === 跟随位置（v1.11.7：左后 / 右后两个侧后位，仍不用尾迹） ===

        /// <summary>侧后位在玩家身后多少米（按玩家车头方向量）。留出倒车空间。</summary>
        private static float SlotBack = 15f;

        /// <summary>侧后位相对玩家车头中线的横向偏移：左后 −6 m、右后 +6 m。</summary>
        private static float SlotSide = 13f;

        /// <summary>同一侧第 2、3 辆车再往后错多少米。</summary>
        private static float SlotGap = 18f;

        /// <summary>离槽位超过这个距离才起步追，免得停在位上也来回蹭。</summary>
        private static float ChaseDist = 8f;

        /// <summary>到槽位的容错距离：进这个圈就算到位，可以熄火。</summary>
        private static float SettleDist = 4.5f;

        /// <summary>还差一截没到位时的最低趋近速度，防止玩家停车后车卡在 8 m 外不动。</summary>
        private static float CreepSpeed = 2.5f;

        /// <summary>起步/停车的驾驶员反应延迟，固定 1 s。</summary>
        private static float ReactDelay = 1f;

        /// <summary>
        /// 离玩家车身多近开始收油减半。取值要大于两车半长之和（约 7.7 m），
        /// 否则触发时车头已经插进玩家车里了。
        /// </summary>
        private static float NearPlayerDist = 10f;

        /// <summary>车头前探多远开始找绕行方向。</summary>
        private static float AvoidProbeDist = 9f;

        /// <summary>绕行偏置最长保持多久，避免在墙面前左右抖。</summary>
        private static float AvoidHold = 1.2f;

        /// <summary>绕行偏置按这个侧向"行程"折算保持时间（约 10 m 的偏移距离）。</summary>
        private static float AvoidHoldDist = 10f;

        /// <summary>玩家停车后，离槽位多近以内允许"就地熄火"（不再硬挤到点上）。</summary>
        private static float ParkRange = 12f;

        /// <summary>就地熄火前给多久去挤进圈；挤不动就停，别一直顶着坡磨。</summary>
        private static float ParkWait = 3f;

        /// <summary>脚本速度的加速限幅（m/s²）：别一帧从 0 跳到 30。</summary>
        private static float AccelRamp = 18f;

        /// <summary>脚本速度的减速限幅（m/s²）。</summary>
        private static float BrakeRamp = 6f;

        /// <summary>
        /// 贴坡时允许的最大倾角。超过这个角度就不贴，按平地算——钢铁基地门口那种
        /// 石壁/坡口棱线会让射线法线几乎水平，车被"贴"成几十度的斜车身。
        /// </summary>
        private static float MaxTiltDeg = 25f;

        /// <summary>地面法线 y 分量低于这个值就不当"地"用（约 56° 以上坡面）。</summary>
        private static float MinGroundNormalY = 0.55f;

        /// <summary>贴坡姿态收敛速度（1/s）。</summary>
        private static float TiltLerp = 6f;

        /// <summary>刚接管时摆到玩家侧旁，横向离玩家中心多远（并列，不是拖在后面）。</summary>
        private static float InitSide = 9f;

        /// <summary>刚接管时并列位略微靠后多少米，免得两车车头正对蹭上。</summary>
        private static float InitBack = 3f;

        /// <summary>两辆队友车的平面距离小于这个值就开始互相让位。</summary>
        private static float SepDist = 9f;

        /// <summary>让位时叠加的最大横向速度（m/s）。</summary>
        private static float SepSpeed = 2.5f;

        /// <summary>摆位点与另一辆队友车的最小间距，小于这个就沿横向外推。</summary>
        private static float SpawnGap = 12f;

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

        /// <summary>F9：立刻按读档摆位重摆一次，不用重进存档就能复现"刚接管"场景。</summary>
        private static float _logNowUntil;

        internal static void ForceLog()
        {
            _logNowUntil = Time.unscaledTime + 0.3f;
        }

        /// <summary>F10：把跟随状态写成 CSV，事后看曲线，不用盯着实时日志。只在开发构建（-Dev）里存在。</summary>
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

        /// <summary>参数从 BepInEx\config\mmxr-tuning.json 热读：只改数值、不重编译、不重载。</summary>
        private static string _tunePath;
        private static DateTime _tuneStamp = DateTime.MinValue;
        private static float _nextTune;
        private static Dictionary<string, FieldInfo> _tuneFields;

        internal static void TickTuning()
        {
            if (Time.unscaledTime < _nextTune)
            {
                return;
            }
            _nextTune = Time.unscaledTime + 1f;
            if (_tunePath == null)
            {
                _tunePath = Path.Combine(Paths.ConfigPath, "mmxr-tuning.json");
            }
            try
            {
                if (!File.Exists(_tunePath))
                {
                    WriteTuningTemplate();
                    _tuneStamp = File.GetLastWriteTimeUtc(_tunePath);
                    return;
                }
                DateTime st = File.GetLastWriteTimeUtc(_tunePath);
                if (st == _tuneStamp)
                {
                    return;
                }
                _tuneStamp = st;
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
        private static readonly Dictionary<int, float> _curSpeed = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _lastPlayerSpeed = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _reactAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _farSince = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _turnRadius = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _steerDeg = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _stuckSince = new Dictionary<int, float>();

        /// <summary>玩家停车后开始"就地熄火"计时的起点。</summary>
        private static readonly Dictionary<int, float> _parkSince = new Dictionary<int, float>();

        /// <summary>
        /// 刚接管/刚摆位、玩家还没起步的车，标记成"原地等"。
        /// 读档时车被摆在玩家侧旁 9 m、车身和玩家同向，而编队槽位在身后 15 m，
        /// 一接管就追槽位会先朝前蹭一段再掉头，看起来就是"自动往前慢慢走"。
        /// </summary>
        private static readonly HashSet<int> _holdStill = new HashSet<int>();

        /// <summary>就地熄火计时期间最近到过的距离，用来判断还在不在往里挤。</summary>
        private static readonly Dictionary<int, float> _parkBest = new Dictionary<int, float>();

        /// <summary>就地熄火日志的节流：每辆车 5 s 最多一条，否则特别能刷屏。</summary>
        private static readonly Dictionary<int, float> _parkLogAt = new Dictionary<int, float>();

        /// <summary>
        /// 本段跟随里离槽位最近过的距离。只有真的拉近了才算"有进展"，
        /// 用来把手在原地小幅摆动和真正的位移区分开。
        /// </summary>
        private static readonly Dictionary<int, float> _bestDist = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _avoidSide = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _orbitBest = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _orbitSince = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _orbitBreak = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _avoidUntil = new Dictionary<int, float>();
        private static readonly Dictionary<int, bool> _chasing = new Dictionary<int, bool>();
        private static readonly Dictionary<int, float> _turnPref = new Dictionary<int, float>();
        private static readonly Dictionary<int, Vector2> _dbgYaw = new Dictionary<int, Vector2>();
        private static Camera _cam;

        // 不忽略碰撞：和玩家车、和别的队友车都按物理实打实碰。
        // 不挤压靠的是单列排队的固定车距差（10 / 20 / 30 m），而不是关碰撞。
        private static readonly Dictionary<int, Collider> _bodies = new Dictionary<int, Collider>();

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
            _fTrailType = AccessTools.Field(typeof(VehicleBehavior), "m_trailType");
            _fMaxSteering = AccessTools.Field(typeof(VehicleBehavior), "m_NormalMaxSteering");
            _fSteeringRate = AccessTools.Field(typeof(VehicleBehavior), "m_SteeringReactionRate");
            if (_fRigidbody == null || _fAgent == null || _fBrain == null)
            {
                throw new InvalidOperationException("VehicleAiInput 私有字段定位失败");
            }
        }

        /// <summary>
        /// 蜘蛛脚（多足）底盘：VehicleBehavior.IsTakayku() 就是 m_trailType == Trail_C。
        /// 这类车可以原地转身，没有转弯半径。
        /// </summary>
        private static bool IsTakyaku(VehicleBehavior vb)
        {
            if (vb == null || _fTrailType == null)
            {
                return false;
            }
            object v = _fTrailType.GetValue(vb);
            return v != null && v.ToString() == "Trail_C";
        }

        /// <summary>
        /// 车与车、车与玩家车都不再忽略碰撞。这里只在接管/交还时更新登记表，
        /// 不做任何 IgnoreCollision。
        /// </summary>
        private static void RebuildIgnores()
        {
        }

        /// <summary>
        /// 这辆车是否落在玩家视野内（决定瞬移摆位的容忍距离）。
        /// </summary>
        private static bool CameraVisible(Transform t)
        {
            if (_cam == null)
            {
                _cam = Camera.main;
            }
            if (_cam == null)
            {
                return false;
            }
            Vector3 v = t.position - _cam.transform.position;
            if (v.sqrMagnitude > 8100f)
            {
                return false;   // 90 m 外不算可见
            }
            return Vector3.Dot(_cam.transform.forward, v.normalized) > 0.3f;
        }

        private static void Freeze(Rigidbody rb, Collider body)
        {
            // 不能转 kinematic：kinematic 时 CurrentSpeed 改取 _navMeshAgent.velocity，
            // 接管后那个值会飘到几百 km/h，履带和蜘蛛脚反而疯转。
            if (rb.isKinematic)
            {
                rb.isKinematic = false;
            }
            if (!rb.useGravity)
            {
                rb.useGravity = true;
            }
            // 只按住水平方向，竖直交给重力：跟玩家车一样靠物理贴地。
            // 不再手动 Sleep —— Sleep 会把重力一起冻住，车悬空时就永远浮着。
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
            if (rb.IsSleeping())
            {
                rb.WakeUp();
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

        private static float NativeFollow = 1f;
        private static float NativeSpeedK = 1f;
        private static float NativeSpeedCap = 20f;
        private static float NativeStopDist = 4.5f;
        private static float AllowRelocate = 0f;
        private static float NativeTurnDeg = 60f;
        private static float NativePlayerGuard = 8f;
        /// <summary>
        /// 近距死区：与玩家车中心距在这个范围内直接熄火、不挪位。
        /// 一车位按战车全长的 7~10 m 折中取 14 m（约 1.5 个车位），想更远/更近只改 mmxr-tuning.json。
        /// </summary>
        private static float NearHoldDist = 14f;
        private static float NativeResumeDist = 8f;
        private static float LogInterval = 30f;
        private static float NativeOrderLag = 1f;
        private static float LogOrderLag = 0f;
        private static float FollowBack = 16f;

        private static readonly Dictionary<int, float> _nativeOrigSpeed = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _nativeYaw = new Dictionary<int, float>();
        private static readonly HashSet<int> _nativeHold = new HashSet<int>();
        private static float _playerMoveAt = -999f;
        private static float _playerStopAt = -999f;
        private static bool _playerWasMoving;
        private static readonly Dictionary<int, Transform> _carT = new Dictionary<int, Transform>();
        private static readonly Dictionary<int, Vector3> _natNow = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, Vector3> _natFwd = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, bool> _natGo = new Dictionary<int, bool>();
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
            float back;
            Vector3 slot = SlotPoint(player, t, body, FieldMask(), order, out back);

            int chainUse = -1;
            int chainPk = -1;
            int chainNk = 0;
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

                chainNk = _natNow.Count;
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

                back = FollowBack;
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
                    back = FollowBack;
                }
            }

            Vector3 cc = CenterXZ(t);
            float dist = new Vector2(cc.x - slot.x, cc.z - slot.z).magnitude;
            float dt = Time.deltaTime;
            // 与玩家车中心的平距。近距死区和下面的「贴玩家」都用它，提前算好，
            // 免得速度已经算完了再回头改写。
            Vector3 pc = CenterXZ(player.transform);
            float pdist = new Vector2(cc.x - pc.x, cc.z - pc.z).magnitude;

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

            // 排队时序：记下玩家每次起步/停车的时刻，本车按 order 往后推 NativeOrderLag，
            // 免得整队同一帧起步、同一帧刹停
            float now = Time.unscaledTime;
            float pSpeed = 0f;
            Rigidbody pBody = player.GetComponent<Rigidbody>();
            if (pBody != null)
            {
                Vector3 pv = pBody.velocity;
                pSpeed = new Vector2(pv.x, pv.z).magnitude;
            }
            bool playerMoving = pSpeed > 1.5f;
            if (playerMoving && !_playerWasMoving)
            {
                _playerMoveAt = now;
            }
            else if (!playerMoving && _playerWasMoving)
            {
                _playerStopAt = now;
            }
            _playerWasMoving = playerMoving;

            float lag = NativeOrderLag * Mathf.Max(0, order);
            bool mayStart = now >= _playerMoveAt + lag;
            bool mayStop = now >= _playerStopAt + lag;

            // 速度：按中心距线性给；进 NativeStopDist 圈就熄火，掉到 NativeResumeDist 外才再起步（防在槽位附近绕圈）
            bool hold = _nativeHold.Contains(key);
            if (!hold && dist <= NativeStopDist && mayStop)
            {
                hold = true;
                _nativeHold.Add(key);
            }
            else if (hold && dist > NativeResumeDist)
            {
                hold = false;
                _nativeHold.Remove(key);
                _natPos.Remove(key);
                _natAt.Remove(key);
                _lastWhy.Remove(key);
                _lastAnomaly.Remove(key);
            }

            float speed = hold ? 0f : Mathf.Clamp((dist - NativeStopDist) * NativeSpeedK, 0f, NativeSpeedCap);
            if (LogOrderLag > 0f)
            {
                bool before;
                bool movingNow = speed > 0.05f;
                bool wasMoving = _natGo.TryGetValue(key, out before) && before;
                if (movingNow != wasMoving)
                {
                    _natGo[key] = movingNow;
                    Core.Log.LogInfo(string.Format(
                        "排队 {0} ord={1} {2}@ t={3:F2} pMove={4:F2} pStop={5:F2}",
                        ent.EntityId, order, movingNow ? "起步" : "停住", now, _playerMoveAt, _playerStopAt));
                }
            }
            if (speed > 0.05f && !mayStart)
            {
                speed = 0f;
            }

            // 近距死区：与玩家车中心距在 NearHoldDist（默认 14 m ≈ 1.5 个车位）以内就原地熄火。
            // 以前这里是「8 m 内往外挪」，玩家停着不动时队友车会一直在旁边蹭位置，
            // 看着就是"离得太近还乱动"。现在直接停：玩家一走开 pdist 变大，下一帧自动恢复跟随。
            bool nearHold = pdist <= NearHoldDist;
            if (nearHold)
            {
                speed = 0f;
            }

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

                // 贴玩家车太近：兜底往外挪。近距死区（NearHoldDist）已经在上面把速度清零，
                // 这里只在有人把 NearHoldDist 调到比 NativePlayerGuard 还小时才会生效。
                if (!nearHold && pdist < NativePlayerGuard)
                {
                    Vector3 away = cc - pc;
                    away.y = 0f;
                    away = away.sqrMagnitude > 1e-4f ? away.normalized : -dir;
                    float w = 1f - Mathf.Clamp01(pdist / Mathf.Max(1f, NativePlayerGuard));
                    dir = (dir * (1f - w) + away * w).normalized;
                    speed = Mathf.Min(speed, Mathf.Lerp(speed, 4f, w));
                }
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
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, normal);
            Quaternion target = tilt * Quaternion.Euler(0f, yaw, 0f);
            t.rotation = Quaternion.Slerp(t.rotation, target, Mathf.Clamp01(10f * dt));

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
            string why = tiltDeg >= 15f ? "倾角" : (stuck ? "卡住" : (pdist < NativePlayerGuard ? "贴玩家" : null));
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
                    "NATIVE{10} {0} ord={8} dist={1:F1} gap={2:F1} sep={11:F1} chain={12} spd={3:F1} dir=({4:F2},{5:F2}) yaw={6:F0} tilt={7:F0} pSpeed={9:F1}",
                    ent.EntityId, dist, pdist, speed, dir.x, dir.z, yaw, tiltDeg, order, pSpeed,
                    manual ? "!F9" : (why != null ? "!" + why : ""), sep, chainUse));
#if MMXR_TELEMETRY
            TickTelemetry(pdist, order, ent.EntityId, rb, t, pSpeed);
#endif
            }

            _takeover[key] = true;
            SetBehavior(behavior, true);

            // 记录本车朝向，ChainMode=1 时给后一台车算"右后方"用
            Vector3 fkv = t.forward;
            fkv.y = 0f;
            _natFwd[key] = fkv.sqrMagnitude > 1e-4f ? fkv.normalized : Vector3.forward;
            _natNow[key] = CenterXZ(t);
            return true;
        }

        private static void Thaw(Rigidbody rb)
        {
            if (rb.isKinematic)
            {
                rb.isKinematic = false;
            }
            if (rb.IsSleeping())
            {
                rb.WakeUp();
            }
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
                        _bodies.Remove(key);
                        _stuck.Remove(key);
                        _stuckCount.Remove(key);
                        _bestDist.Remove(key);
                        _needSpawn.Remove(key);
                        _probeAt.Remove(key);
                        _probePos.Remove(key);
                        RebuildIgnores();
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
                        _bodies.Remove(key);
                        _stuck.Remove(key);
                        _stuckCount.Remove(key);
                        _bestDist.Remove(key);
                        _needSpawn.Remove(key);
                        _probeAt.Remove(key);
                        _probePos.Remove(key);
                        RebuildIgnores();
                        _takeover[key] = false;
                    }
                    return true;
                }

                // === 原版跟随模式：把驾驶交回 GroundedMovement + NavMeshAgent，只把目标换成槽位 ===
                if (NativeFollow > 0.5f && NativeFollowTick(__instance, t, rigidbody, agent, brain, behavior, key))
                {
                    return false;
                }

                // 非战斗：由本补丁接管，用刚体速度驱动（保留物理，履带/脚动画才能跟着动）。
                if (!wasTaken)
                {
                    _takeover[key] = true;
                    _drivenCars.Add(__instance.gameObject.GetInstanceID());
                    Collider takeoverBody = _fBodyCollider != null ? (Collider)_fBodyCollider.GetValue(__instance) : null;
                    if (takeoverBody != null)
                    {
                        _bodies[key] = takeoverBody;
                    }
                    RebuildIgnores();
                    if (agent != null)
                    {
                        agent.updatePosition = false;
                        agent.updateRotation = false;
                        agent.isStopped = true;
                        agent.ResetPath();
                    }
                    if (rigidbody != null)
                    {
                        rigidbody.isKinematic = false;
                        // 接管后必须跟玩家车一样吃重力：原版是拿 NavMeshAgent 的贴地路径点
                        // 当速度，所以自身不开重力也不会浮；我们改成写 velocity，就得靠重力
                        // 把车压在地上，否则停车后会悬着。
                        rigidbody.useGravity = true;
                    }
                    Core.Event("接管驱动: " + (brain.GetEntity() != null ? brain.GetEntity().EntityId : "?"));
                    // 刚接管时车可能正压在玩家车身上（原版 HIDING 每帧把车贴到玩家），
                    // 碰撞这时是实打实的，不先摆开就会互推。
                    _needSpawn.Add(key);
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

                Collider body = _fBodyCollider != null ? (Collider)_fBodyCollider.GetValue(__instance) : null;

                // 编队序号：按车身尺寸排，最小的一辆走左后，第二辆右后，
                // 第三、四辆再各往后错 SlotGap。
                int order;
                SlotOrderFor(key, body, out order);
                float back;
                Vector3 point = SlotPoint(player, t, body, FieldMask(), order, out back);

                // 距离口径：只算 XZ 平面，纵向高低差不参与任何跟随判定。
                // 不能写成 Vector3.Distance —— 槽位点以后一旦带上真实高度，
                // 竖直分量就会混进来，坡顶/桥面会被误判成"到位"。
                Vector3 cc = CenterXZ(t);
                float dist = new Vector2(cc.x - point.x, cc.z - point.z).magnitude;
                float now = Time.unscaledTime;
                float dt = Time.deltaTime;
                LayerMask mask = FieldMask();

                // 进展判定：只有离槽位真的拉近 1 m 以上，才把卡住计数清零。
                // 原来在探测窗口里"挪了 0.36 m"就清零，车在原地小幅摆动也能过，
                // 结果卡住计数永远累不到 2，就出现读档后一辆车在原地一直尝试动的循环。
                float bestDist;
                if (!_bestDist.TryGetValue(key, out bestDist) || dist < bestDist - 1f)
                {
                    _bestDist[key] = dist;
                    _stuckCount[key] = 0;
                }


                float lastLog;
                if (now - (_lastLog.TryGetValue(key, out lastLog) ? lastLog : -999f) >= LogInterval || now < _logNowUntil)
                {
                    _lastLog[key] = now;
                    float pSpeed = 0f;
                    float pFwdDot = 0f;
                    Rigidbody pBody = player.GetComponent<Rigidbody>();
                    if (pBody != null)
                    {
                        Vector3 pv = pBody.velocity;
                        pv.y = 0f;
                        pSpeed = pv.magnitude;
                        if (pSpeed > 0.01f)
                        {
                            pFwdDot = Vector3.Dot(pv / pSpeed, player.transform.forward);
                        }
                    }
                    float curSpeed = 0f;
                    if (_fBehavior != null)
                    {
                        VehicleBehavior vb = _fBehavior.GetValue(__instance) as VehicleBehavior;
                        if (vb != null)
                        {
                            curSpeed = vb.CurrentSpeed;
                        }
                    }
                    Vector3 rbSpeedV = rigidbody != null ? rigidbody.velocity : Vector3.zero;
                    float rbSpeed = rbSpeedV.magnitude;
                    Vector3 pp = CenterXZ(player.transform);
                    Vector3 cpos = CenterXZ(t);
                    float gap = new Vector2(cpos.x - pp.x, cpos.z - pp.z).magnitude;
#if MMXR_TELEMETRY
                    TickTelemetry(gap, order, ent.EntityId, rigidbody, t, pSpeed);
#endif
                    object trail = behavior != null && _fTrailType != null ? _fTrailType.GetValue(behavior) : null;
                    Core.Log.LogInfo(string.Format(
                        "{0} ord={3} sz={15:F1} sTgt={4:F1} dist={1:F1} gap={2:F1} pPos={5} cPos={14} tyaw={12:F0} cyaw={13:F0} playerSpeed={6:F1} pFwd={11:F2} cur={7:F2} rb={8:F2} beh={9} kin={10} trail={16} turn={17:F1} steer={18:F1}",
                        ent.EntityId, dist, gap, order, back,
                        pp.ToString(), pSpeed, curSpeed, rbSpeed,
                        behavior != null && behavior.enabled, rigidbody != null && rigidbody.isKinematic,
                        pFwdDot, _dbgYaw.ContainsKey(key) ? _dbgYaw[key].x : -999f, _dbgYaw.ContainsKey(key) ? _dbgYaw[key].y : -999f,
                        cpos.ToString(),
                        _sizeOf.ContainsKey(key) ? _sizeOf[key] : 0f,
                        trail != null ? trail.ToString() : "?",
                        _turnRadius.ContainsKey(key) ? _turnRadius[key] : 0f,
                        _steerDeg.ContainsKey(key) ? _steerDeg[key] : 0f));

                    string stTag;
                    if (_stuck.Contains(key))
                    {
                        stTag = "卡住等待";
                    }
                    else if (curSpeed > 0.5f)
                    {
                        stTag = "行进";
                    }
                    else
                    {
                        stTag = "熄火";
                    }

                    MMXR.Shared.MxDiag.Set("pv/" + ent.EntityId, string.Format(
                        "车 {0} [{6}] ord={1} sz={2:F1} dist={3:F0} gap={4:F0} v={5:F1}",
                        ent.EntityId, order,
                        _sizeOf.ContainsKey(key) ? _sizeOf[key] : 0f,
                        dist, gap, curSpeed, stTag));
                }

                bool justTookOver = _needSpawn.Contains(key);
                if (justTookOver)
                {
                    _needSpawn.Remove(key);
                }

                int stuckCount = _stuckCount.ContainsKey(key) ? _stuckCount[key] : 0;
                bool wantRelocate = justTookOver && dist > 3f;
                // 摆位是最后手段，只给两种情况用：彻底跑丢（很远）或者反复磨了很久。
                // 十几米的近处摆位最扎眼——车刚开了一轮就"啪"地跳走，所以近处必须真的
                // 磨到 stuckCount 6 次才允许。
                if (stuckCount >= 2 && dist > 24f)
                {
                    wantRelocate = true;
                }
                if (stuckCount >= 6 && dist > SettleDist)
                {
                    wantRelocate = true;
                }

                // 掉队多远才允许“刷”到编队点：只有彻底跑丢（150 m 外持续 8 s / 看不见时 120 m）
                // 才刷回来。几十米之内都让它自己开回来，别动不动就瞬移。
                if (!wantRelocate && !justTookOver)
                {
                    float limit = CameraVisible(t) ? 150f : 120f;
                    if (dist > limit)
                    {
                        float farSince;
                        if (!_farSince.TryGetValue(key, out farSince))
                        {
                            _farSince[key] = now;
                            farSince = now;
                        }
                        if (now - farSince > 8f)
                        {
                            wantRelocate = true;
                        }
                    }
                    else
                    {
                        _farSince.Remove(key);
                    }
                }

                if (wantRelocate && AllowRelocate > 0.5f)
                {
                    // 刚接管时车大概率还压在玩家车上（原版 HIDING 一直贴着玩家），
                    // 碰撞不再忽略，先摆到编队点再驱动；
                    // 掉队太远或连续两次给了速度都推不动（被沙丘/岩壁卡住）也一样摆过去，
                    // 不能让它原地空转履带。
                    Core.Event(string.Format(
                        "摆位 {0} dist={1:F1} justTookOver={2} stuck={3}",
                        ent.EntityId, dist, justTookOver, stuckCount));

                    Vector3 pp0 = CenterXZ(player.transform);
                    Vector3 pfwd = player.transform.forward;
                    pfwd.y = 0f;
                    pfwd = pfwd.sqrMagnitude > 1e-4f ? pfwd.normalized : Vector3.forward;
                    Vector3 pright = Vector3.Cross(Vector3.up, pfwd);
                    float pside = (order % 2 == 0) ? -1f : 1f;

                    Vector3 spawnBase = point;
                    if (justTookOver && stuckCount < 2)
                    {
                        // 第一次接管：摆在玩家侧旁跟主角并列，别一上来就拖在 15 m 后面。
                        // 同一侧的第 2 辆才按 SlotGap 往后错。
                        spawnBase = pp0
                            - pfwd * (InitBack + (order / 2) * SlotGap)
                            + pright * (pside * InitSide);
                    }

                    // 摆位点被地形挡住时的退让顺序：先在本侧往后错，再往中间收，
                    // 最后才镜像到另一侧。镜像放最后是因为对侧通常已经站着另一辆队友
                    // （ord 奇偶一侧一辆），直接把被挡的车翻过去，两辆就挤在同一边 ——
                    // 读档后"两个队友都在主角左边"就是这么来的。
                    // 判定用放宽的盒子：初摆只需要大致能放得下，坡度/碎石不该算墙。
                    if (BlockedLoose(spawnBase, body, pfwd, mask))
                    {
                        Vector3 back1 = spawnBase - pfwd * 8f;
                        back1.y = spawnBase.y;
                        Vector3 back2 = spawnBase - pfwd * 14f - pright * (pside * 4f);
                        back2.y = spawnBase.y;
                        Vector3 midPt = pp0 - pfwd * (InitBack + 8f);
                        midPt.y = spawnBase.y;

                        if (!BlockedLoose(back1, body, pfwd, mask))
                        {
                            spawnBase = back1;
                        }
                        else if (!BlockedLoose(back2, body, pfwd, mask))
                        {
                            spawnBase = back2;
                        }
                        else if (!BlockedLoose(midPt, body, pfwd, mask))
                        {
                            spawnBase = midPt;
                        }
                        else
                        {
                            // 本侧实在放不下，才考虑对侧；对侧已有队友离得太近就不换。
                            Vector3 rel = spawnBase - pp0;
                            rel.y = 0f;
                            Vector3 mirror = spawnBase - 2f * Vector3.Project(rel, pright);
                            mirror.y = spawnBase.y;
                            bool occupied = false;
                            foreach (KeyValuePair<int, Collider> kv in _bodies)
                            {
                                if (kv.Key == key || kv.Value == null)
                                {
                                    continue;
                                }
                                Vector3 od = mirror - CenterXZ(kv.Value.transform);
                                od.y = 0f;
                                if (od.magnitude < SpawnGap + 2f)
                                {
                                    occupied = true;
                                    break;
                                }
                            }
                            if (!occupied && !BlockedLoose(mirror, body, pfwd, mask))
                            {
                                spawnBase = mirror;
                            }
                            else
                            {
                                spawnBase = back1;
                            }
                        }
                    }

                    // 摆位点若被另一辆队友车占着（两辆同时接管，或者卡住后摆到同一处），
                    // 沿横向推开，否则摆下去第一帧就开始互顶。
                    for (int iter = 0; iter < 3; iter++)
                    {
                        Vector3 push = Vector3.zero;
                        foreach (KeyValuePair<int, Collider> kv in _bodies)
                        {
                            if (kv.Key == key || kv.Value == null)
                            {
                                continue;
                            }
                            Transform ot = kv.Value.transform;
                            if (ot == null)
                            {
                                continue;
                            }
                            Vector3 d = spawnBase - CenterXZ(ot);
                            d.y = 0f;
                            float dl = d.magnitude;
                            if (dl < SpawnGap)
                            {
                                Vector3 outward = dl > 0.05f ? d / dl : pright * pside;
                                push += outward * (SpawnGap - dl);
                            }
                        }
                        if (push.sqrMagnitude < 0.01f)
                        {
                            break;
                        }
                        spawnBase += push;
                    }

                    Vector3 spawn = NavMesh.SamplePosition(spawnBase, out NavMeshHit hit0, 20f, NavMesh.AllAreas) ? hit0.position : spawnBase;
                    if (rigidbody != null)
                    {
                        rigidbody.velocity = Vector3.zero;
                        rigidbody.angularVelocity = Vector3.zero;
                    }
                    // 摆位时车头朝玩家车头方向，也就是槽位那一段的行进方向。
                    Vector3 pf = pfwd;
                    float spawnYaw = pf.sqrMagnitude > 1e-4f
                        ? Mathf.Atan2(pf.x, pf.z) * Mathf.Rad2Deg
                        : t.rotation.eulerAngles.y;

                    // 借用原版摆车：Utils.FindSafePositionForVehicle 会做地形射线、NavMesh 采样、
                    // BoxCast 贴地、CheckBox 避让（含 Characters/Pc0~Pc3）和路径长度校验，
                    // 找到合法车位就用它，找不到才退回上面这套自算点。
                    Vector3 vanillaPos;
                    Quaternion vanillaRot;
                    Vector3 slotDir = point - pp0;
                    slotDir.y = 0f;
                    float playerYaw = pfwd.sqrMagnitude > 1e-4f ? Mathf.Atan2(pfwd.x, pfwd.z) * Mathf.Rad2Deg : 0f;
                    float targetAngle = slotDir.sqrMagnitude > 1e-4f ? Mathf.Atan2(slotDir.x, slotDir.z) * Mathf.Rad2Deg : playerYaw;
                    bool vanilla = SeatByVanilla(body, pp0, playerYaw, targetAngle, 12f, 4f, out vanillaPos, out vanillaRot);
                    if (vanilla)
                    {
                        spawn = vanillaPos;
                        spawnYaw = vanillaRot.eulerAngles.y;
                        if (rigidbody != null)
                        {
                            rigidbody.velocity = Vector3.zero;
                            rigidbody.angularVelocity = Vector3.zero;
                        }
                    }

                    brain.Movement.ResetTransform(spawn, Quaternion.Euler(0f, spawnYaw, 0f));
                    if (LogOrderLag > 0.5f)
                    {
                        Core.Event("摆位来源 " + ent.EntityId + " = " + (vanilla ? "原版函数" : "自算点"));
                    }
                    _stuck.Remove(key);
                    _stuckCount[key] = 0;
                    _bestDist[key] = dist;
                    _probeAt.Remove(key);
                    _probePos.Remove(key);
                    _farSince.Remove(key);
                    _avoidSide.Remove(key);
                    _avoidUntil.Remove(key);
                    _orbitBest.Remove(key);
                    _orbitSince.Remove(key);
                    _orbitBreak.Remove(key);
                    _curSpeed[key] = 0f;
                    // 摆到玩家侧旁之后先站住，等玩家给油再跟；否则车会立刻朝身后
                    // 15 m 的槽位爬过去（看上去就是读档后自己往前慢慢走）。
                    if (justTookOver)
                    {
                        _holdStill.Add(key);
                    }
                    else
                    {
                        _holdStill.Remove(key);
                    }
                    return false;
                }

                Vector3 toTarget = point - CenterXZ(t);
                toTarget.y = 0f;
                float flatDist = toTarget.magnitude;

                // 连续跟随：速度 = 玩家水平速度 + 到编队点的距离修正。
                // 稳态时 flatDist 会收敛到 2 m 附近，车与玩家同速，履带一直有转速；
                // 玩家停住时 playerSpeed=0，速度自然归零，不会零点几米每秒地蹭。
                float playerSpeed = 0f;
                Rigidbody playerBody = player.GetComponent<Rigidbody>();
                if (playerBody != null)
                {
                    Vector3 pv = playerBody.velocity;
                    pv.y = 0f;
                    playerSpeed = pv.magnitude;
                }

                if (rigidbody == null)
                {
                    return false;
                }

                // 环绕检测：目标就在附近、车却一直以一个半径绕着它转，进不了 3 m 圈。
                // 判据是"6 s 内离槽位的最近距离一次都没缩小 1 m 以上"，只在
                // [SettleDist, 10 m] 这段里查 —— 出了这段要么还远（正常追赶）、
                // 要么已经进圈，稳态跟车（2~3 m 上下浮动）不会被误判。
                // 命中就强推平一段直行（见下方 newYaw 处），把环绕半径撑开。
                if (flatDist > 10f || flatDist <= SettleDist)
                {
                    _orbitBest.Remove(key);
                    _orbitSince.Remove(key);
                }
                else
                {
                    float orbitBest;
                    if (!_orbitBest.TryGetValue(key, out orbitBest) || flatDist <= orbitBest - 1f)
                    {
                        _orbitBest[key] = flatDist;
                        _orbitSince[key] = now;
                    }
                    else if (now - (_orbitSince.ContainsKey(key) ? _orbitSince[key] : now) > 6f)
                    {
                        _orbitBest[key] = flatDist;
                        _orbitSince[key] = now;
                        float ov;
                        _curSpeed.TryGetValue(key, out ov);
                        if (ov > 0.5f)
                        {
                            _orbitBreak[key] = now + 1.2f;
                            Core.Event(string.Format(
                                "绕圈打断 {0} dist={1:F1}", ent.EntityId, flatDist));
                        }
                    }
                }

                // 玩家停住、车也进圈了 → 熄火。
                bool idle = playerSpeed < 0.5f && flatDist < SettleDist;

                if (idle)
                {
                    _parkSince.Remove(key);
                    _parkBest.Remove(key);
                }
                else if (playerSpeed < 0.5f && flatDist < ParkRange)
                {
                    // 玩家已经停车、车也离得不远，但就是进不了圈：给它 3 s 往里挤，
                    // 挤不动就在当前位置熄火。一直挂着蠕行速度顶着坡磨，看起来就是
                    // "停车停不下来"，还会被坡度托成浮空。
                    float parkSince;
                    if (!_parkSince.TryGetValue(key, out parkSince))
                    {
                        _parkSince[key] = now;
                        _parkBest[key] = dist;
                    }
                    else if (dist < _parkBest[key] - 1f)
                    {
                        _parkBest[key] = dist;
                        _parkSince[key] = now;
                    }
                    else if (now - parkSince > ParkWait)
                    {
                        idle = true;
                        float logged;
                        if (!_parkLogAt.TryGetValue(key, out logged) || now - logged > LogInterval)
                        {
                            _parkLogAt[key] = now;
                            Core.Event(string.Format(
                                "就地熄火 {0} dist={1:F1}", ent.EntityId, dist));
                        }
                    }
                }
                else
                {
                    _parkSince.Remove(key);
                    _parkBest.Remove(key);
                }

                if (idle)
                {
                    // 停车用速度衰减收，不用急刹：一帧把 30 m/s 抹成 0 会让刚体
                    // 带着残余惯性打滚，底盘朝天。10 m/s² 收停，竖直分量照旧交给重力。
                    if (rigidbody != null)
                    {
                        Vector3 v = rigidbody.velocity;
                        Vector3 flatV = new Vector3(v.x, 0f, v.z);
                        Vector3 next = Vector3.MoveTowards(flatV, Vector3.zero, 10f * dt);
                        rigidbody.velocity = new Vector3(next.x, v.y, next.z);
                        rigidbody.angularVelocity = Vector3.zero;
                        _curSpeed[key] = next.magnitude;
                    }
                    else
                    {
                        _curSpeed[key] = 0f;
                    }
                    SetBehavior(behavior, false);
                    _chasing[key] = false;
                    // 车头保持停稳那一刻的朝向，不再跟着玩家扭头。
                    _orbitBest.Remove(key);
                    _orbitSince.Remove(key);
                    _orbitBreak.Remove(key);
                    return false;
                }

                // 玩家停车但车还没进圈：不设超时、不放弃，一直往槽位挪。
                // 以前这里给 60 s 窗口，超时就熄火并把状态锁成"放弃找位"，
                // 只要玩家不再移动，那辆车就永久停住 —— 看着就是"一会儿就不跟了"。
                // 现在改成一直尝试：顶上地形/别的车时由卡死检测接手
                // （熄火等待 → 重挑绕行边 → 连续两次直接摆位）。

                // 目标就是尾迹上的槽位点本身。尾迹点始终在玩家走过的地面上，
                // 位置连续、不会像旧的极坐标选位那样左右换边，所以不再需要
                // "远处直奔玩家、近处切回编队点" 这种切换逻辑。
                Vector3 aimDelta = point - CenterXZ(t);
                aimDelta.y = 0f;
                Vector3 dir = aimDelta.sqrMagnitude > 0.01f ? aimDelta.normalized : t.forward;

                // 离玩家车身太近时加一个向外的斥力。侧后位正常情况下不会经过玩家车身，
                // 这里只是安全网：万一被挤到玩家边上，别继续往里挤。
                Vector3 fromPlayer = CenterXZ(t) - CenterXZ(player.transform);
                fromPlayer.y = 0f;
                float gapNow = fromPlayer.magnitude;
                if (gapNow > 0.01f && gapNow < NearPlayerDist)
                {
                    Vector3 push = fromPlayer / gapNow * ((NearPlayerDist - gapNow) / NearPlayerDist * 2.2f);
                    dir = (dir + push).normalized;
                }

                // 前探绕行：正前方 9 m 里有陡壁就往空的一侧偏，别直接怼上去熄火。
                // 只把法线接近水平的命中算墙——沙丘那种缓坡放行，否则车在起伏地形上
                // 会一路歪着走、还绕着根本不存在的障碍打转。宽车会额外打两条边线射线。
                int wallSide;
                if (ProbeWall(t.position, dir, body, mask, out wallSide))
                {
                    _avoidSide[key] = wallSide;
                    // 偏置保持时间随速度缩放：固定 1.2 s 在 20 m/s 时等于横偏 24 m，
                    // 补出半个车道又拐回来。按"保持约 10 m 的偏移距离"折算。
                    float holdSpeed;
                    _curSpeed.TryGetValue(key, out holdSpeed);
                    _avoidUntil[key] = now + Mathf.Clamp(AvoidHoldDist / Mathf.Max(holdSpeed, 5f), 0.4f, AvoidHold);
                }

                float avoidSide, avoidUntil;
                bool avoiding = _avoidSide.TryGetValue(key, out avoidSide)
                    && _avoidUntil.TryGetValue(key, out avoidUntil)
                    && now < avoidUntil;
                if (avoiding)
                {
                    dir = (dir + Vector3.Cross(Vector3.up, dir) * (avoidSide > 0f ? 0.9f : -0.9f)).normalized;
                }
                else
                {
                    _avoidSide.Remove(key);
                    _avoidUntil.Remove(key);
                }

                // 队友车自带的 m_Topspeed 不影响跟随：CapSpeed 对跟随车已经放行
                // （PatchCapSpeed），速度由我们按 30/34 直接写。不要去改这个字段，
                // 它是原版其他逻辑（比如倒车速度、HUD 数值）还在读的数据。

                // 速度 = 玩家当前速度 + 到槽位的收敛项。落后就快，超前就收。
                // 脚本驱动下速度就是我们写的值（CapSpeed 已对跟随车放行），
                // 所以上限沿用原来的 30/34，不再按 topspeed 折算。
                // 跟随的根就三件事：目标点、速度差、转向限速。这里只保留最基础的形态：
                // 落后就比玩家快一点追，追上就同速，上限压到 20 m/s（冲坡起跳基本来自
                // 20 以上撞坡顶）。不再追求"精确进圈"，那套收敛项放到后面。
                float lag = flatDist - 3f;
                float extra = Mathf.Clamp(lag * 1.0f, -8f, 6f);
                float speedCap = flatDist > 60f ? 24f : 20f;
                float wantSpeed = Mathf.Clamp(playerSpeed + extra, 0f, speedCap);
                if (gapNow < NearPlayerDist)
                {
                    // 近身时收油，别一头撞进玩家车里。阈值取 10 m 而不是 6 m：
                    // 两车半长之和约 7.7 m，6 m 时车头已经插进去了。
                    wantSpeed *= 0.5f;
                }

                // 炮管穿模不管：用户明确接受视觉穿模，只保留上面 10 m 内的弱斥力，
                // 真正的物理防撞交给刚体碰撞和遥控那边的避让。

                // 车头没对准目标还全速冲，必然绕大弧从目标旁边擦过去、再扭头追，
                // 越追越偏。真车拐弯也是先收油：偏差越大收得越狠，但不收到 0
                // （停住就转不动了，车要靠前进才能转弯）。
                float aimYawNow = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                float aimDeltaNow = Mathf.Abs(Mathf.DeltaAngle(t.rotation.eulerAngles.y, aimYawNow));
                if (aimDeltaNow > 40f)
                {
                    float capYaw = Mathf.Lerp(16f, 8f, Mathf.Clamp01((aimDeltaNow - 40f) / 110f));
                    wantSpeed = Mathf.Min(wantSpeed, capYaw);
                }

                // 进到 22 m 以内就按剩余车位距离收油，最终和玩家同速。
                // 但玩家停着时 playerSpeed = 0，这段会算出 0：车停在 8 m 外就彻底
                // 走不动了，只能干等。所以离槽位还差一截时保一个最低蠕行速度。
                if (flatDist < 22f)
                {
                    float capNear = playerSpeed + Mathf.Max(0f, flatDist - 8f) * 0.9f;
                    if (flatDist > SettleDist)
                    {
                        capNear = Mathf.Max(capNear, CreepSpeed);
                    }
                    wantSpeed = Mathf.Min(wantSpeed, capNear);
                }

                // 远距离直奔玩家的收油项整段删掉了：槽位是尾迹上的固定弧长点，
                // 不存在"先追人再切队位"的模式切换，收油只靠上面的 flatDist 收敛项。

                // 离槽位超过 ChaseDist 才起步。停在位上的车（flatDist < 容错圈）
                // 不会因为玩家的小幅挪动反复启停。
                bool chasing;
                if (!_chasing.TryGetValue(key, out chasing))
                {
                    chasing = false;
                    _chasing[key] = false;
                }
                // 玩家停车时也照样自动起步：只要离槽位超过 ChaseDist 就一直追，
                // 不再有"放弃找位"的锁死状态。
                if (!chasing && flatDist > ChaseDist)
                {
                    chasing = true;
                    _chasing[key] = true;
                    _reactAt[key] = now + ReactDelay;
                }
                if (!chasing)
                {
                    _curSpeed[key] = 0f;
                    if (rigidbody != null)
                    {
                        Vector3 v = rigidbody.velocity;
                        rigidbody.velocity = new Vector3(0f, v.y, 0f);
                        rigidbody.angularVelocity = Vector3.zero;
                    }
                    else
                    {
                        Freeze(rigidbody, body);
                    }
                    SetBehavior(behavior, false);
                    return false;
                }

                // 刚摆到位的车：玩家没动就原地站住，别自己往槽位爬。
                // 玩家一给油（>1.5 m/s）解除，按正常起步延迟跟上去。
                if (_holdStill.Contains(key))
                {
                    if (playerSpeed < 1.5f)
                    {
                        if (rigidbody != null)
                        {
                            Vector3 v = rigidbody.velocity;
                            Vector3 flatV = new Vector3(v.x, 0f, v.z);
                            Vector3 next = Vector3.MoveTowards(flatV, Vector3.zero, 10f * dt);
                            rigidbody.velocity = new Vector3(next.x, v.y, next.z);
                            rigidbody.angularVelocity = Vector3.zero;
                        }
                        _curSpeed[key] = 0f;
                        SetBehavior(behavior, false);
                        return false;
                    }
                    _holdStill.Remove(key);
                    _reactAt[key] = now + ReactDelay;
                }

                // 驾驶员反应延迟只用在"起步"：玩家一给油，队友先愣 1 s 再跟。
                // 停车不设延迟 —— 玩家一停，车就该立刻收油靠位，别再多拖一秒。
                float lastP;
                _lastPlayerSpeed.TryGetValue(key, out lastP);
                if (lastP < 1f && playerSpeed > 3f)
                {
                    _reactAt[key] = now + ReactDelay;
                }
                _lastPlayerSpeed[key] = playerSpeed;

                float curSpeedState;
                _curSpeed.TryGetValue(key, out curSpeedState);
                float reactAt;
                // 延迟只在 25 m 内有效：玩家跑远了就别愣着，否则 4 s 延迟会被甩出 70 m 再被瞬移。
                if (_reactAt.TryGetValue(key, out reactAt) && now < reactAt && flatDist < 25f)
                {
                    // 反应期：不踩油门，按惯性快速收油（14 m/s²，约 1.5 s 从 20 m/s 收到 0）
                    wantSpeed = Mathf.MoveTowards(curSpeedState, 0f, 14f * dt);
                }
                else
                {
                    // 加减速限幅：默认 18 / 6 m/s²，别一帧从 0 跳到 30
                    float accel = wantSpeed > curSpeedState ? AccelRamp : BrakeRamp;
                    wantSpeed = Mathf.MoveTowards(curSpeedState, wantSpeed, accel * dt);
                }
                float speed = wantSpeed;
                _curSpeed[key] = speed;

                // 卡死检测：给了速度却推不动，就是顶到地形或别的车了。
                // 不挂倒挡——车不进不退，原地熄火等这一轮过去：前探绕行会重新挑边，
                // 连续两次卡住（stuckCount >= 2）就直接摆到编队点，不再顶着墙干耗。
                if (_stuck.Contains(key))
                {
                    // 卡住也别急停：同样用 10 m/s² 收，速度抹太快会带着惯性翻过去。
                    if (rigidbody != null)
                    {
                        Vector3 v = rigidbody.velocity;
                        Vector3 flatV = new Vector3(v.x, 0f, v.z);
                        Vector3 next = Vector3.MoveTowards(flatV, Vector3.zero, 10f * dt);
                        rigidbody.velocity = new Vector3(next.x, v.y, next.z);
                        rigidbody.angularVelocity = Vector3.zero;
                    }
                    else
                    {
                        Freeze(rigidbody, body);
                    }
                    SetBehavior(behavior, false);
                    _curSpeed[key] = 0f;
                    float stuckSince;
                    if (!_stuckSince.TryGetValue(key, out stuckSince))
                    {
                        _stuckSince[key] = now;
                        Core.Event(string.Format("卡住熄火 {0} gap={1:F1}", ent.EntityId, gapNow));
                    }
                    else if (now - stuckSince > 1.2f)
                    {
                        _stuck.Remove(key);
                        _stuckSince.Remove(key);
                        // 这里不清 stuckCount：连续两次卡住要能累到 2，
                        // 才能触发"直接摆到编队点"，不再原地空耗。
                        _probeAt.Remove(key);
                        // 反过来强制换一个绕行方向：不清掉旧边的话，重试会沿同一条死
                        // 角度再顶一次，白等一轮。
                        _avoidSide[key] = (_avoidSide.ContainsKey(key) && _avoidSide[key] > 0f) ? -1f : 1f;
                        _avoidUntil[key] = now + AvoidHold;
                        Core.Event(string.Format("卡住超时 {0}，本轮放弃重挑边", ent.EntityId));
                    }
                    return false;
                }
                _stuckSince.Remove(key);

                Thaw(rigidbody);
                SetBehavior(behavior, true);

                float probeAt;
                if (!_probeAt.TryGetValue(key, out probeAt))
                {
                    _probeAt[key] = Time.unscaledTime;
                    _probePos[key] = t.position;
                }
                else if (Time.unscaledTime - probeAt > 1.5f)
                {
                    Vector3 probePos = _probePos[key];
                    _probeAt[key] = Time.unscaledTime;
                    _probePos[key] = t.position;
                    // 1.5 s 内挪动不到 0.36 m（有效速度 < 0.24 m/s）且实际速度也几乎为零，
                    // 才算卡住。只看位移不够：基地门口那种长坡上指令 5.6 m/s 实际只有
                    // 2.5 m/s，中间偶尔磨过一帧停下也会被判卡，然后一路滚成摆位。
                    Vector3 d3 = t.position - probePos;
                    float rbSpeed = rigidbody != null ? rigidbody.velocity.magnitude : 0f;
                    if (new Vector2(d3.x, d3.z).sqrMagnitude < 0.1296f && speed > 1.5f && rbSpeed < 1.2f)
                    {
                        _stuck.Add(key);
                        _stuckCount[key] = (_stuckCount.ContainsKey(key) ? _stuckCount[key] : 0) + 1;
                    }
                    // 没判卡住也不清零：原地小幅摆动不算进展，进度只由上面的
                    // _bestDist（离槽位真的拉近 1 m）来认。
                }

                // 写刚体速度而不是 transform：车辆行为逻辑（VehicleBehavior.CurrentSpeed）
                // 读的是 rigidbody.velocity，履带滚动和蜘蛛脚 walk/idle 都靠它判断，
                // 位置直接改的话车会"滑行"、轮子脚全都不动。
                bool takyaku = IsTakyaku(behavior);
                if (takyaku)
                {
                    _turnRadius[key] = -1f;     // 蜘蛛脚原地转向，没有转弯半径
                }

                // 这是一辆车，不是悬浮物：位置永远沿车头（或车尾）方向走，
                // 车头只能以这辆车的转弯半径对应的角速度转。绝不横移。
                float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                float curYaw = t.rotation.eulerAngles.y;
                float deltaYaw = Mathf.DeltaAngle(curYaw, targetYaw);
                _dbgYaw[key] = new Vector2(targetYaw, curYaw);

                // 目标在正反方向（180°）时 DeltaAngle 每帧在 ±180 之间跳，符号一抖
                // 车头就往两边互相抵消、永远掉不过头，只能直线全速跑飞。
                // 所以掉头要记住一开始往哪边打舵，转过来之前不改主意。
                if (Mathf.Abs(deltaYaw) > 150f)
                {
                    float pick;
                    if (!_turnPref.TryGetValue(key, out pick))
                    {
                        pick = deltaYaw >= 0f ? 1f : -1f;
                        _turnPref[key] = pick;
                    }
                    deltaYaw = pick * Mathf.Abs(deltaYaw);
                }
                else
                {
                    _turnPref.Remove(key);
                }

                float newYaw;
                bool reverseMove = false;

                if (takyaku)
                {
                    // 蜘蛛脚（多足）没有转弯半径：停着或慢走时可以原地把车头拧过来；
                    // 跑起来以后转向速率随速度下降，不然高速还在原地打转，看着像陀螺。
                    float spinRate = 540f;
                    if (speed > 6f)
                    {
                        spinRate = Mathf.Lerp(540f, 150f, Mathf.Clamp01((speed - 6f) / 12f));
                    }
                    newYaw = Mathf.MoveTowardsAngle(curYaw, targetYaw, spinRate * dt);
                }
                else
                {
                    // 转弯半径按这辆车自己的参数算：VehicleBehavior 里每辆车都配了
                    // m_NormalMaxSteering（最大转向角，弧度）与 m_SteeringReactionRate（响应速率）。
                    // 基准车（28.6°）取 14 m，转向角越大半径越小，于是车头角速度 = 速度 / 半径。
                    float maxSteer = 0.5f;
                    float steerRate = 1f;
                    if (behavior != null)
                    {
                        if (_fMaxSteering != null)
                        {
                            maxSteer = (float)_fMaxSteering.GetValue(behavior);
                        }
                        if (_fSteeringRate != null)
                        {
                            steerRate = (float)_fSteeringRate.GetValue(behavior);
                        }
                    }
                    maxSteer = Mathf.Clamp(maxSteer, 0.15f, 1.2f);

                    // 基准常数 14 是按 7.4 m 车长的车定的。更长的车（rommelghost 8.66，
                    // ochibichan 9.18）沿用同一条基准会把半径算小，转起来像被甩着走，
                    // 所以按实际车长线性放大，最多到 1.35 倍。
                    float bodyLen = 7.4f;
                    BoxCollider box = body as BoxCollider;
                    if (box != null)
                    {
                        bodyLen = box.size.z * Mathf.Abs(box.transform.lossyScale.z);
                    }
                    else if (body != null)
                    {
                        bodyLen = body.bounds.size.z;
                    }
                    float lenFactor = Mathf.Clamp(bodyLen / 7.4f, 1f, 1.35f);
                    float turnRadius = Mathf.Clamp(14f * lenFactor * Mathf.Tan(0.5f) / Mathf.Tan(maxSteer), 10f, 40f);
                    _turnRadius[key] = turnRadius;
                    _steerDeg[key] = maxSteer * Mathf.Rad2Deg;

                    // 弯道限速：向心加速度 v²/R 超过车辆能扛的量，看上去就是被甩着拐。
                    // 急弯先收油，之后按 v/R 拧车头，走出来的才是半径 R 的弧。
                    if (Mathf.Abs(deltaYaw) > 40f)
                    {
                        float cornerV = Mathf.Max(Mathf.Sqrt(5f * turnRadius), 5f);
                        if (speed > cornerV)
                        {
                            speed = cornerV;
                            _curSpeed[key] = speed;
                        }
                    }

                    // 车头角速度严格按 v/R——转弯半径就是由这里定的。
                    // 原来那个 35°/s 的硬下限会反过来把半径压小：v = 3 m/s 配 35°/s
                    // 等于 5 m 半径，低速时车看着像在原地拧头，这就是"转弯半径不对"的来源。
                    float turnV = Mathf.Max(speed, 2f);
                    float maxYawRate = turnV / Mathf.Max(1f, turnRadius) * Mathf.Rad2Deg * Mathf.Clamp(steerRate, 0.6f, 2f);
                    maxYawRate = Mathf.Clamp(maxYawRate, 6f, 150f);

                    // 几乎停住又要大角度：履带车低速本来就能原地拧头，给个下限，
                    // 免得 v≈0 时 ω≈0，车头永远转不过来，只能直线跑到天边。
                    if (speed < 3f && Mathf.Abs(deltaYaw) > 60f)
                    {
                        maxYawRate = Mathf.Max(maxYawRate, 70f);
                    }

                    // 目标落在转弯半径里头（flatDist < 2R）：按 r = v/ω 走出来的弧
                    // 半径比到目标的距离还大，车就绕着目标点画圈，永远收不进 3 m 圈。
                    // 这时把角速度抬到切向半径 ≈ flatDist/2，车才是往里螺旋而不是环绕。
                    if (Mathf.Abs(deltaYaw) > 20f && speed > 0.3f && flatDist < turnRadius * 2.2f)
                    {
                        float needRate = speed / Mathf.Max(0.6f, flatDist * 0.5f) * Mathf.Rad2Deg;
                        maxYawRate = Mathf.Max(maxYawRate, Mathf.Min(needRate, 120f));
                    }

                    // 倒车：目标基本在车尾方向且不远（三点掉头的后半段）。
                    // 车头朝目标的反方向转、速度朝车尾，倒车转速减半、速度上限 8 m/s。
                    reverseMove = Mathf.Abs(deltaYaw) > 110f && flatDist < 15f && flatDist > 1.5f;
                    if (reverseMove)
                    {
                        float revYaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
                        float dRev = Mathf.DeltaAngle(curYaw, revYaw);
                        float revRate = Mathf.Max(30f, maxYawRate * 0.5f);
                        newYaw = curYaw + Mathf.Clamp(dRev, -revRate * dt, revRate * dt);
                        speed = Mathf.Min(speed, 8f);
                    }
                    else
                    {
                        // 车头角速度不再为"大角度"单独抬到 110°/s：那等于绕过 v/R，
                        // v = 10 m/s 配 110°/s 就是 5.2 m 半径，比这辆车的最小半径还小一半，
                        // 宽车会侧滑打转。真要 180° 掉头由上面的 reverseMove 处理。
                        newYaw = curYaw + Mathf.Clamp(deltaYaw, -maxYawRate * dt, maxYawRate * dt);
                    }
                }

                // 环绕兜底：检测到一直在绕圈时，先保持当前车头直行 1.2 s，
                // 把环绕半径撑开再重新对准。倒车掉头时不打断。
                float orbitUntil;
                if (!reverseMove && _orbitBreak.TryGetValue(key, out orbitUntil) && now < orbitUntil)
                {
                    newYaw = curYaw;
                    speed = Mathf.Max(speed, 4f);
                }
                else
                {
                    _orbitBreak.Remove(key);
                }

                // 期望车头（诊断用；实际转向交给轮子，不再硬设 rotation）
                _dbgYaw[key] = new Vector2(newYaw, curYaw);

                // 到位容错：容错圈内算跟上了，只维持玩家速度，不再做点位修正，
                // 否则车会在点位上来回摆头、反复找角度。
                if (flatDist < SettleDist && !reverseMove)
                {
                    float arriveSpeed = playerSpeed + Mathf.Clamp((flatDist - 1.5f) * 1.2f, -3f, 3f);
                    speed = Mathf.Min(speed, Mathf.Max(0f, arriveSpeed));
                }

                // ===== 驱动层：脚本直接写平面速度（v1.11.41 之后的方案）=====
                // VehicleBehavior.Move 那条路实机跑不通：它每帧 CapSpeed 按 m_Topspeed 压速度，
                // 而且 steering 的归一化方式和轮子扭矩差不是一回事，车又慢又不转。
                // 这里改回"车头指向 + 沿车头速度"：位置由我们定，竖直方向（重力、落地、
                // 跳起）完全交给刚体，所以既不会浮空也能被物理碰撞挡住。
                Vector3 moveDir = Quaternion.Euler(0f, newYaw, 0f) * Vector3.forward;
                if (reverseMove)
                {
                    moveDir = -moveDir;     // 倒车：速度朝车尾，车头方向不变
                }

                // 前方 6 m 地面突然抬高（陡坡/台阶/岩石）就先收油：满速撞上去会被
                // 坡顶抛起来再落下来，就是"冲锋跳"的来源。
                RaycastHit aheadHit;
                Vector3 aheadOrigin = t.position + moveDir * 6f + Vector3.up * 2.5f;
                if (Physics.Raycast(aheadOrigin, Vector3.down, out aheadHit, 9f, mask))
                {
                    if (aheadHit.point.y - t.position.y > 1.2f)
                    {
                        speed = Mathf.Min(speed, 10f);
                    }
                }
                _curSpeed[key] = speed;

                // 队友车之间的斥力：位置是我们每帧直接写的，物理碰撞拦不住，
                // 两辆贴上去就会互相插进对方车身里、看着像挤压。贴太近时各自
                // 往旁边让一点，让推挤发生在到达碰撞之前。
                Vector3 sep = Vector3.zero;
                foreach (KeyValuePair<int, Collider> kv in _bodies)
                {
                    if (kv.Key == key || kv.Value == null)
                    {
                        continue;
                    }
                    Transform ot = kv.Value.transform;
                    if (ot == null)
                    {
                        continue;
                    }
                    Vector3 d3 = CenterXZ(t) - CenterXZ(ot);
                    d3.y = 0f;
                    float d3l = d3.magnitude;
                    if (d3l < SepDist)
                    {
                        Vector3 outward = d3l > 0.05f ? d3 / d3l : Vector3.Cross(Vector3.up, moveDir);
                        sep += outward * ((SepDist - d3l) / SepDist);
                    }
                }
                if (sep.sqrMagnitude > 0.01f)
                {
                    sep = Vector3.ClampMagnitude(sep, 1f) * SepSpeed;
                }

                if (rigidbody != null)
                {
                    Vector3 vNow = rigidbody.velocity;
                    // 被坡顶/别的车弹起来时（竖直速度为正）不再给推力：满速冲坡会
                    // 越弹越高，看着像"冲锋跳起来"。等落回地面再恢复推速。
                    float pushSpeed = vNow.y > 1.5f ? Mathf.Min(speed, 4f) : speed;
                    rigidbody.velocity = new Vector3(
                        moveDir.x * pushSpeed + sep.x,
                        vNow.y,
                        moveDir.z * pushSpeed + sep.z);
                }
                _curSpeed[key] = speed;

                bool hasGround = Physics.Raycast(t.position + Vector3.up * 3f, Vector3.down, out RaycastHit groundHit, 8f, mask);

                // 贴坡：只认法线够"平"的命中。钢铁基地门口是石壁夹着坡道，射线打到
                // 岩石侧壁时法线 y 会到 0.2 以下，照抄进 up 会把车贴成侧翻姿态（读档
                // 出现在门口时那个斜着的队友就是这个）；法线合格也再夹一层倾角上限。
                Vector3 upTarget = Vector3.up;
                if (hasGround && groundHit.normal.y >= MinGroundNormalY)
                {
                    upTarget = groundHit.normal;
                    if (Vector3.Angle(Vector3.up, upTarget) > MaxTiltDeg)
                    {
                        Vector3 axis = Vector3.Cross(Vector3.up, upTarget);
                        if (axis.sqrMagnitude < 1e-6f)
                        {
                            axis = Vector3.forward;
                        }
                        upTarget = Quaternion.AngleAxis(MaxTiltDeg, axis.normalized) * Vector3.up;
                    }
                }

                // 朝向与贴坡分开：LookRotation 的 forward 是压平后的车头，yaw 精确等于
                // newYaw；上方向用平滑后的 up。倾斜角大时欧拉分解会互耦，重组回去会把
                // 车身拧歪（读档时那辆斜 60° 的车就是这么来的）。
                Vector3 upNow = t.rotation * Vector3.up;
                Vector3 upSmooth = Vector3.Slerp(upNow, upTarget, Mathf.Clamp01(TiltLerp * dt));
                Vector3 fwdFlat = Quaternion.Euler(0f, newYaw, 0f) * Vector3.forward;
                t.rotation = Quaternion.LookRotation(fwdFlat, upSmooth);

                // 车身姿态完全由这里按地面法线摆，刚体自己再攒角动量就会跟姿态打架：
                // 停车瞬间惯性还在，车会前滚翻、底盘朝天；被撞后也会翻。每帧清角速度，
                // 翻滚/俯仰只由姿态插值决定，不会再自己翻过去。
                if (rigidbody != null)
                {
                    rigidbody.angularVelocity = Vector3.zero;
                }

                return false;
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

        /// <summary>
        /// 初摆用的放宽版占位判定：盒子缩到 0.55 倍、抬得更高。
        /// 摆位只需要"大概放得下"，陡壁才该算挡；按跟随时的严格盒子判定，
        /// 门口坡道和碎石会把侧位判成墙，把车翻到对侧去。
        /// </summary>
        private static bool BlockedLoose(Vector3 p, Collider body, Vector3 forward, LayerMask mask)
        {
            Vector3 size = body != null ? body.bounds.size : new Vector3(6f, 3f, 9f);
            Vector3 half = new Vector3(
                Mathf.Max(1.2f, size.x * 0.28f),
                Mathf.Max(0.6f, size.y * 0.3f),
                Mathf.Max(1.8f, size.z * 0.30f));
            Vector3 center = p + Vector3.up * (1.6f + half.y);
            Quaternion rot = Quaternion.LookRotation(forward, Vector3.up);
            return Physics.OverlapBoxNonAlloc(center, half, _hitBuf, rot, mask) > 0;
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

        /// <summary>
        /// 车头前探 9 m：正前方有陡壁时给出绕行方向（+1 = 往右、−1 = 往左），
        /// 两侧都空就按固定一侧偏，两侧都堵就不绕，交给卡死检测与摆位兜底。
        /// 单条中线射线只覆盖车心，4~6 m 宽的车擦着岩石过时不会报警，所以左右各
        /// 加一条边线射线（起点偏 ±(车宽/2 − 0.6)）。
        /// 只把法线接近水平的命中算墙——沙丘的缓坡法线朝上，放行，
        /// 否则车会在起伏地形上一路歪着走。
        /// </summary>
        private static bool ProbeWall(Vector3 pos, Vector3 dir, Collider body, LayerMask mask, out int side)
        {
            side = 0;
            Vector3 d0 = new Vector3(dir.x, 0f, dir.z);
            if (d0.sqrMagnitude < 1e-4f)
            {
                return false;
            }
            d0.Normalize();
            Vector3 origin = pos + Vector3.up * 1.6f;

            // 半个车宽（留 0.6 m 余量，免得把紧贴车身的墙全算成正面阻挡）
            float halfW = 0.8f;
            BoxCollider box = body as BoxCollider;
            if (box != null)
            {
                halfW = Mathf.Max(0.8f, box.size.x * Mathf.Abs(box.transform.lossyScale.x) * 0.5f - 0.6f);
            }
            else if (body != null)
            {
                halfW = Mathf.Max(0.8f, Mathf.Min(body.bounds.extents.x, body.bounds.extents.z) - 0.6f);
            }
            Vector3 right = Vector3.Cross(Vector3.up, d0);

            bool centerWall = IsWall(origin, d0, mask);
            bool edgeWall = IsWall(origin - right * halfW, d0, mask)
                || IsWall(origin + right * halfW, d0, mask);
            if (!centerWall && !edgeWall)
            {
                return false;
            }

            Vector3 dl = Quaternion.Euler(0f, -30f, 0f) * d0;
            Vector3 dr = Quaternion.Euler(0f, 30f, 0f) * d0;
            bool leftWall = IsWall(origin, dl, mask);
            bool rightWall = IsWall(origin, dr, mask);
            if (leftWall && !rightWall)
            {
                side = 1;
                return true;
            }
            if (rightWall && !leftWall)
            {
                side = -1;
                return true;
            }
            if (!leftWall && !rightWall)
            {
                side = 1;
                return true;
            }
            return false;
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

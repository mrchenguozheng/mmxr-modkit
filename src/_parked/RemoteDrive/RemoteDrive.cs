using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Mm24f.Character;
using Mm24f.Core;
using UnityEngine;
using UnityEngine.AI;

namespace MMXR.PartyVehicle
{
    /// <summary>
    /// 外部控制接口：本机 TCP，行分隔的 JSON（宽松解析，只认键值，不依赖 JSON 库）。
    ///
    /// 为什么做这个：队友车的驾驶逻辑全在插件里，想换更好的"司机"（外部寻路、
    /// 训练好的模型、甚至手动摇杆）就只能改 DLL 重编。开一个端口以后，外部程序
    /// 可以逐条下发油门/方向或目标点，插件只负责把指令翻译成刚体速度。
    ///
    /// 端口 47777，只听 127.0.0.1。请求一行、响应一行，连上就能连续发。
    /// 协议见 docs\remote-drive.md。
    /// </summary>
    internal static class RemoteDrive
    {
        public const int DefaultPort = 47777;

        /// <summary>模式：1 = 手动油门方向，2 = 去某个点（带 NavMesh 拐点），0 = 交还插件自己的跟随。</summary>
        internal sealed class Command
        {
            public int Mode;
            public float Throttle;
            public float Steer;
            public float Until;         // 手动的到期时间
            public float ReleaseUntil;  // 收油刹车的兜底期限
            public Vector3 Target;
            public float Speed = 12f;
            public bool Phys = true;    // manual 默认走轮子（VehicleBehavior.Move），和玩家同一条输入链
            public bool Blocked;        // 已经因为避让玩家而刹住，带滞回防止来回蹭
            public float HoldUntil;     // 避让锁定期：这段时间内整帧跳过指令，死踩刹车
            public float LastDist = 999f;  // 上一帧到玩家的距离（避让时顺手记，goto 用来限速）
            public float LastFloor;     // 上一帧算出的最小间距
            public string Id;           // 车 ID，避让时要查这辆车的实测全长
        }

        private sealed class Pending
        {
            public string Kind;
            public string Car = "all";
            public float Throttle;
            public float Steer;
            public float Ms = 500f;
            public float X;
            public float Z;
            public float Speed = 12f;
            public float Phys = 1f;
        }

        private static readonly Dictionary<string, Command> _cars = new Dictionary<string, Command>();
        private static readonly HashSet<string> _known = new HashSet<string>();
        private static readonly Dictionary<string, Transform> _transforms = new Dictionary<string, Transform>();
        private static readonly Dictionary<string, float> _sizes = new Dictionary<string, float>();

        /// <summary>避让用的最小间距：两车半长之和 + 1.5 m 缓冲。
        /// 炮管穿模已被接受，间距只兜车壳。</summary>
        private static float GapFloor(string id, Transform t)
        {
            float len = 7f;
            if (id != null && _sizes.TryGetValue(id, out len))
            {
            }
            else
            {
                Collider col = t != null ? t.GetComponent<Collider>() : null;
                if (col != null)
                {
                    Vector3 s = col.bounds.size;
                    len = Mathf.Max(s.x, s.z);
                }
            }
            // 只留缓冲：炮管穿模已被接受，间距只需保证车壳不会互相砸进去。
            // 两车半长之和（巴士 7.05 m）+ 1.5 m 缓冲。
            return 0.5f * (len + 6.5f) + 1.5f;
        }

        /// <summary>玩家车（或人的）transform，每帧由跟随钩子更新，遥控避让要用。</summary>
        internal static Transform PlayerTransform;
        private static float _lastAvoidLog;

        /// <summary>前方是不是被玩家挡住。判据只看"朝玩家方向的接近速度"，不看车头：
        /// 边转向边前进时车头会背对玩家，之前就靠这个缝钻到 6 m 把车壳压在一起。
        /// 距离进到下限（两车半长 + 1.5 m）以内一律算挡，除非已经在往外走；
        /// 更远处按 50 m/s² 刹不住的余量算（closing²/100 &gt; 剩余距离）。</summary>
        private static bool PlayerInWay(string id, Transform t, Vector3 flatV, out float dist, out float head, out float closing)
        {
            dist = 999f;
            head = 0f;
            closing = 0f;
            if (PlayerTransform == null || t == null)
            {
                return false;
            }
            Vector3 d = PlayerTransform.position - t.position;
            d.y = 0f;
            dist = d.magnitude;
            if (dist < 0.01f)
            {
                return false;
            }
            Vector3 dir = d / dist;
            float floor = GapFloor(id, t);
            head = Vector3.Dot(t.forward, dir);
            // 朝向玩家的速度分量，正数=在靠近（1.11.37 这里取反了，导致靠近时算成远离、一路不刹）
            closing = Vector3.Dot(flatV, dir);
            if (dist > floor + 24f)
            {
                return false;
            }
            if (dist < floor)
            {
                // 已经贴到下限以内：只有明确往外走才放行，否则站住
                return closing > -0.5f;
            }
            // m_BrakeTorque 很猛但坡上会打折，按 40 m/s² 估：sd = v²/80
            float sd = closing * closing / 80f;
            return closing > 1f && sd > dist - floor - 0.5f;
        }

        /// <summary>遥控避让：把油门换成刹车，返回 true 表示这帧别执行原指令。
        /// 遥控车之前没有任何避让，18 m/s 能直接把玩家车顶走。</summary>
        private static bool AvoidPlayer(Command c, Transform t, Rigidbody rb, VehicleBehavior behavior)
        {
            Vector3 flatV = rb.velocity;
            flatV.y = 0f;
            float speed = flatV.magnitude;
            float dist;
            float head;
            float closing;
            bool blocked = PlayerInWay(c.Id, t, flatV, out dist, out head, out closing);
            float floor = GapFloor(c.Id, t);
            c.LastDist = dist;
            c.LastFloor = floor;
            if (dist < 26f && Time.unscaledTime - _lastAvoidLog > 0.5f)
            {
                _lastAvoidLog = Time.unscaledTime;
                PartyVehiclePlugin.Event("[PV] 避让观察 dist=" + dist.ToString("0.00") + " floor=" +
                                         floor.ToString("0.00") + " v=" + speed.ToString("0.0") +
                                         " closing=" + closing.ToString("0.0") + " blocked=" + blocked);
            }
            // 滞回只在"还在往前走"时生效：刹住→重新踩油→再刹住 会来回蹭。
            // 已经停稳（speed≤1）就不留滞回，否则停在离玩家 ~9 m 处会被永久锁死。
            if (!blocked && c.Blocked && speed > 1f && dist < floor + 2f && closing > 0.5f)
            {
                blocked = true;
            }
            if (dist > floor + 4f || closing < -0.5f)
            {
                c.Blocked = false;
            }
            if (!blocked)
            {
                return false;
            }
            c.Blocked = true;
            // 倒车是远离玩家的，放行；否则贴住之后只能等 stop 交还，外部没法自己解套。
            if (c.Mode == 1 && c.Throttle < -0.05f && behavior != null)
            {
                c.HoldUntil = 0f;
                PatchUpdateFollowState.SetBehavior(behavior, true);
                behavior.Move(c.Steer, c.Throttle, false);
                return true;
            }
            // 避让锁定期：0.6 s 内由 Drive 顶部统一死踩刹车，避免"刹一帧→指令写速度→再刹"的抖动，
            // 抖动期间每帧仍会被物理推力推动 1~2 m。
            c.HoldUntil = Time.unscaledTime + 0.6f;
            if (behavior != null)
            {
                // 轮子扭矩是锁存的：不发指令就保留上次的推力，所以每帧都要发一次刹车
                PatchUpdateFollowState.SetBehavior(behavior, true);
                behavior.Move(0f, 0f, false);
            }
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
            if (Time.unscaledTime - _lastAvoidLog > 0.5f)
            {
                _lastAvoidLog = Time.unscaledTime;
                PartyVehiclePlugin.Event("[PV] 遥控避让 玩家 dist=" + dist.ToString("0.0") + " 指令=" + c.Mode);
            }
            return true;
        }

        private static readonly ConcurrentQueue<Pending> _pending = new ConcurrentQueue<Pending>();
        private static TcpListener _listener;
        private static Thread _thread;
        private static volatile bool _running;
        private static int _port = DefaultPort;

        // 感知快照：主线程 50 ms 生成一次一整行 JSON，外部随时拉。
        private static volatile string _snapshot = "";
        private static float _nextSense;
        private static EnemyAiController[] _enemies;
        private static float _nextEnemyScan;

        internal static bool Listening { get { return _running; } }
        internal static int Port { get { return _port; } }

        /// <summary>跟随钩子里每帧登记一次，指令里写 "all" 时按这份名单展开。</summary>
        internal static void Note(string carId)
        {
            if (carId != null && carId.Length > 0)
            {
                _known.Add(carId);
            }
        }

        /// <summary>登记车的同时带上 transform，感知快照要用它取位置。</summary>
        internal static void Note(string carId, Transform t)
        {
            Note(carId);
            if (carId != null && carId.Length > 0 && t != null)
            {
                _transforms[carId] = t;
            }
        }

        internal static void NoteSize(string carId, float sz)
        {
            if (carId != null && carId.Length > 0 && sz > 1f)
            {
                _sizes[carId] = sz;
            }
        }

        internal static Command Get(string carId)
        {
            Command c;
            if (!_cars.TryGetValue(carId, out c))
            {
                return null;
            }
            if (c.Mode == 1 && Time.unscaledTime > c.Until)
            {
                // 手动指令过期就当作停车，免得外部程序一断线车永远踩着油门跑。
                Release(carId);
                return Get(carId);
            }
            if (c.Mode == 3 && Time.unscaledTime > c.ReleaseUntil)
            {
                _cars.Remove(carId);
                return null;
            }
            if (c.Mode == 4)
            {
                _cars.Remove(carId);
                return null;
            }
            return c;
        }

        /// <summary>收油。走轮子的车不能直接删指令——Move 设的轮子扭矩会一直留在
        /// WheelCollider 上，删掉之后车会自己越跑越快。所以要留一条 Mode=3 的
        /// 记录，接着几帧持续踩刹车把车停住，停稳了才放手。</summary>
        internal static void Release(string carId)
        {
            Command old;
            if (!_cars.TryGetValue(carId, out old))
            {
                return;
            }
            if (old.Mode == 1 && old.Phys)
            {
                old.Mode = 3;
                old.ReleaseUntil = Time.unscaledTime + 8f;
                return;
            }
            _cars.Remove(carId);
        }

        internal static int Count
        {
            get { return _cars.Count; }
        }

        internal static void Start(int port)
        {
            if (_running)
            {
                return;
            }
            _port = port;
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, port);
                _listener.Start();
            }
            catch (Exception e)
            {
                PartyVehiclePlugin.Log.LogWarning("[PV] 遥控端口 " + port + " 打不开: " + e.Message);
                _listener = null;
                return;
            }
            _running = true;
            _thread = new Thread(Loop);
            _thread.IsBackground = true;
            _thread.Name = "pv-remote-drive";
            _thread.Start();
            PartyVehiclePlugin.Event("[PV] 遥控接口已监听 127.0.0.1:" + port + "（docs\\remote-drive.md）");
        }

        internal static void Stop()
        {
            _running = false;
            try
            {
                if (_listener != null)
                {
                    _listener.Stop();
                }
            }
            catch (Exception)
            {
            }
            _listener = null;
            _cars.Clear();
        }

        // ---------- 网络线程：只解析，不碰 Unity 对象 ----------

        private static void Loop()
        {
            while (_running)
            {
                TcpClient client = null;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (Exception)
                {
                    if (!_running)
                    {
                        return;
                    }
                    continue;
                }

                try
                {
                    client.NoDelay = true;
                    using (NetworkStream ns = client.GetStream())
                    using (StreamReader reader = new StreamReader(ns, Encoding.UTF8))
                    using (StreamWriter writer = new StreamWriter(ns, new UTF8Encoding(false)))
                    {
                        writer.NewLine = "\n";
                        string line;
                        while (_running && (line = reader.ReadLine()) != null)
                        {
                            string reply = HandleLine(line);
                            writer.Write(reply);
                            writer.Write('\n');
                            writer.Flush();
                        }
                    }
                }
                catch (Exception e)
                {
                    PartyVehiclePlugin.Log.LogWarning("[PV] 遥控连接断开: " + e.Message);
                }
                finally
                {
                    try
                    {
                        client.Close();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private static string HandleLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return "{\"ok\":false,\"err\":\"empty\"}";
            }
            string kind = Str(line, "cmd");
            if (kind == null)
            {
                return "{\"ok\":false,\"err\":\"no cmd\"}";
            }
            if (kind == "status")
            {
                return "{\"ok\":true,\"cars\":" + _cars.Count + ",\"port\":" + _port + "}";
            }
            if (kind == "ping")
            {
                return "{\"ok\":true,\"pong\":1}";
            }
            if (kind == "sense")
            {
                // 快照由主线程刷新，这里只读引用（字符串赋值是原子的），滞后 < 50 ms。
                string snap = _snapshot;
                return string.IsNullOrEmpty(snap)
                    ? "{\"ok\":false,\"err\":\"warming\"}"
                    : snap;
            }

            Pending p = new Pending();
            p.Kind = kind;
            string car = Str(line, "car");
            if (!string.IsNullOrEmpty(car))
            {
                p.Car = car;
            }
            p.Throttle = Num(line, "throttle", 0f);
            p.Steer = Num(line, "steer", 0f);
            p.Ms = Num(line, "ms", 500f);
            p.X = Num(line, "x", 0f);
            p.Z = Num(line, "z", 0f);
            p.Speed = Num(line, "speed", 12f);
            p.Phys = Num(line, "phys", 1f);
            _pending.Enqueue(p);
            return "{\"ok\":true,\"queued\":\"" + kind + "\"}";
        }

        /// <summary>取 "key":"value" 或 "key":value 里的字符串值。</summary>
        private static string Str(string line, string key)
        {
            int at = line.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (at < 0)
            {
                return null;
            }
            int colon = line.IndexOf(':', at);
            if (colon < 0)
            {
                return null;
            }
            int i = colon + 1;
            while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
            {
                i++;
            }
            if (i < line.Length && line[i] == '"')
            {
                int end = line.IndexOf('"', i + 1);
                return end > i ? line.Substring(i + 1, end - i - 1) : null;
            }
            int start = i;
            while (i < line.Length && line[i] != ',' && line[i] != '}' && line[i] != ' ')
            {
                i++;
            }
            return line.Substring(start, i - start);
        }

        /// <summary>取数字值。允许 x 写成字符串（"all" 之类解析不到时给默认）。</summary>
        private static float Num(string line, string key, float fallback)
        {
            string s = Str(line, key);
            if (string.IsNullOrEmpty(s))
            {
                return fallback;
            }
            float v;
            return float.TryParse(s, out v) ? v : fallback;
        }

        // ---------- 主线程：消费指令 ----------

        internal static void Tick()
        {
            Pending p;
            while (_pending.TryDequeue(out p))
            {
                Apply(p);
            }

            // 感知快照：50 ms 一次，够外部按 10 Hz 拉取；不做每帧拼字符串。
            if (_running && Time.unscaledTime >= _nextSense)
            {
                _nextSense = Time.unscaledTime + 0.05f;
                try
                {
                    _snapshot = BuildSnapshot();
                }
                catch (Exception e)
                {
                    _snapshot = "{\"ok\":false,\"err\":\"sense:" + e.Message.Replace("\"", "'") + "\"}";
                }
            }
        }

        private static void Apply(Pending p)
        {
            List<string> targets = new List<string>();
            if (p.Car == "all" || p.Car == "*")
            {
                foreach (string id in _known)
                {
                    targets.Add(id);
                }
            }
            else
            {
                targets.Add(p.Car);
            }

            foreach (string id in targets)
            {
                if (p.Kind == "follow" || p.Kind == "stop")
                {
                    Release(id);
                    continue;
                }
                if (p.Kind == "manual")
                {
                    Command c = new Command();
                    c.Mode = 1;
                    c.Id = id;
                    c.Throttle = Mathf.Clamp(p.Throttle, -1f, 1f);
                    c.Steer = Mathf.Clamp(p.Steer, -1f, 1f);
                    c.Until = Time.unscaledTime + Mathf.Clamp(p.Ms, 100f, 10000f) / 1000f;
                    c.Phys = p.Phys >= 0.5f;
                    _cars[id] = c;
                    continue;
                }
                if (p.Kind == "goto")
                {
                    Command c = new Command();
                    c.Mode = 2;
                    c.Id = id;
                    c.Target = new Vector3(p.X, 0f, p.Z);
                    c.Speed = Mathf.Clamp(p.Speed, 2f, 30f);
                    _cars[id] = c;
                    continue;
                }
            }

            if (targets.Count > 0 && (p.Kind == "manual" || p.Kind == "goto" || p.Kind == "follow" || p.Kind == "stop"))
            {
                PartyVehiclePlugin.Event("[PV] 遥控 " + p.Kind + " → " + targets.Count + " 辆");
            }
        }

        // ---------- 感知快照 ----------
        // 外部司机要知道"我在哪、别人在哪、前面有什么"，所以一帧一次的整份快照：
        // 玩家、队友车、附近敌人、脚下地形（高度/法线/坡度/前方高差）、
        // 五个方向的障碍距离、NavMesh 前几个拐点。

        private static string N(float v)
        {
            return v.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string N2(float v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static void AppendPos(StringBuilder sb, Vector3 p)
        {
            sb.Append("\"x\":").Append(N(p.x))
              .Append(",\"y\":").Append(N(p.y))
              .Append(",\"z\":").Append(N(p.z));
        }

        private static string BuildSnapshot()
        {
            StringBuilder sb = new StringBuilder(1200);
            sb.Append("{\"ok\":true");

            CharacterBrainBase player = Singleton<GameManager>.Instance.GetPlayerBrain(nullable: true);
            Transform focus = null;
            if (player != null)
            {
                focus = player.transform;
                Rigidbody prb = player.GetComponent<Rigidbody>();
                float pv = prb != null ? new Vector2(prb.velocity.x, prb.velocity.z).magnitude : 0f;
                sb.Append(",\"player\":{");
                AppendPos(sb, focus.position);
                sb.Append(",\"yaw\":").Append(N(focus.rotation.eulerAngles.y))
                  .Append(",\"speed\":").Append(N(pv))
                  .Append(",\"inBattle\":").Append(Mm24f.Battle.BattleManager.IsInWar ? "true" : "false")
                  .Append('}');
            }
            else
            {
                sb.Append(",\"player\":null");
            }

            // 队友车
            sb.Append(",\"cars\":[");
            bool firstCar = true;
            foreach (KeyValuePair<string, Transform> kv in _transforms)
            {
                Transform t = kv.Value;
                if (t == null || t == focus)
                {
                    continue;
                }
                Rigidbody rb = t.GetComponent<Rigidbody>();
                float v = rb != null ? new Vector2(rb.velocity.x, rb.velocity.z).magnitude : 0f;
                if (!firstCar)
                {
                    sb.Append(',');
                }
                firstCar = false;
                if (focus == null)
                {
                    focus = t;
                }
                sb.Append("{\"id\":\"").Append(kv.Key).Append("\",");
                AppendPos(sb, t.position);
                sb.Append(",\"yaw\":").Append(N(t.rotation.eulerAngles.y))
                  .Append(",\"speed\":").Append(N(v))
                  .Append(",\"pitch\":").Append(N(Mathf.Asin(Mathf.Clamp(-t.forward.y, -1f, 1f)) * Mathf.Rad2Deg))
                  .Append(",\"roll\":").Append(N(Mathf.Asin(Mathf.Clamp(t.right.y, -1f, 1f)) * Mathf.Rad2Deg));
                // 每辆车自己的地形读数：顶层 terrain 是围着玩家车的，车开远了就没用了
                LayerMask cmask = PatchUpdateFollowState.FieldMask();
                RaycastHit cgh;
                float cgy = t.position.y;
                float csl = 0f;
                float cri = 0f;
                if (Physics.Raycast(t.position + Vector3.up * 3f, Vector3.down, out cgh, 12f, cmask))
                {
                    cgy = cgh.point.y;
                    csl = Vector3.Angle(Vector3.up, cgh.normal);
                }
                Vector3 cf = t.forward;
                cf.y = 0f;
                cf = cf.sqrMagnitude > 1e-4f ? cf.normalized : Vector3.forward;
                RaycastHit cah;
                if (Physics.Raycast(t.position + cf * 6f + Vector3.up * 3f, Vector3.down, out cah, 12f, cmask))
                {
                    cri = cah.point.y - cgy;
                }
                sb.Append(",\"groundY\":").Append(N(cgy))
                  .Append(",\"slope\":").Append(N(csl))
                  .Append(",\"aheadRise\":").Append(N(cri))
                  .Append(",\"remote\":").Append(_cars.ContainsKey(kv.Key) ? "true" : "false")
                  .Append('}');
            }
            sb.Append(']');

            // 敌人：0.5 s 扫一次全场，取最近的 8 个
            if (Time.unscaledTime >= _nextEnemyScan)
            {
                _nextEnemyScan = Time.unscaledTime + 0.5f;
                _enemies = UnityEngine.Object.FindObjectsOfType<EnemyAiController>();
            }
            sb.Append(",\"enemies\":[");
            if (_enemies != null && focus != null)
            {
                int written = 0;
                Vector3 fp = focus.position;
                for (int i = 0; i < _enemies.Length && written < 8; i++)
                {
                    EnemyAiController e = _enemies[i];
                    if (e == null || !e.gameObject.activeInHierarchy)
                    {
                        continue;
                    }
                    Vector3 ep = e.transform.position;
                    float d = new Vector2(ep.x - fp.x, ep.z - fp.z).magnitude;
                    if (d > 120f)
                    {
                        continue;
                    }
                    if (written > 0)
                    {
                        sb.Append(',');
                    }
                    written++;
                    sb.Append('{');
                    AppendPos(sb, ep);
                    sb.Append(",\"dist\":").Append(N(d)).Append('}');
                }
            }
            sb.Append(']');

            // 地形与障碍：以 focus（玩家车优先，没有就用第一辆队友车）为探测点
            sb.Append(",\"terrain\":{");
            if (focus != null)
            {
                LayerMask mask = PatchUpdateFollowState.FieldMask();
                RaycastHit gh;
                bool hasGround = Physics.Raycast(focus.position + Vector3.up * 3f, Vector3.down, out gh, 12f, mask);
                Vector3 fwd = focus.forward;
                fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;

                float groundY = hasGround ? gh.point.y : focus.position.y;
                float slope = hasGround ? Vector3.Angle(Vector3.up, gh.normal) : 0f;
                RaycastHit ahead;
                float rise = 0f;
                if (Physics.Raycast(focus.position + fwd * 6f + Vector3.up * 3f, Vector3.down, out ahead, 12f, mask))
                {
                    rise = ahead.point.y - groundY;
                }
                sb.Append("\"groundY\":").Append(N(groundY))
                  .Append(",\"slope\":").Append(N(slope))
                  .Append(",\"aheadRise\":").Append(N(rise));

                // 五个方向：正前、前左 35°、前右 35°、左、右，球扫 12 m
                sb.Append(",\"clearance\":{");
                string[] names = { "front", "frontLeft", "frontRight", "left", "right" };
                float[] angles = { 0f, -35f, 35f, -90f, 90f };
                for (int i = 0; i < names.Length; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, focus.rotation.eulerAngles.y + angles[i], 0f) * Vector3.forward;
                    RaycastHit oh;
                    float dist = Physics.SphereCast(focus.position + Vector3.up * 1.6f, 1f, dir, out oh, 12f, mask)
                        ? oh.distance
                        : 12f;
                    if (i > 0)
                    {
                        sb.Append(',');
                    }
                    sb.Append('"').Append(names[i]).Append("\":").Append(N(dist));
                }
                sb.Append('}');

                // NavMesh 拐点（给外部算路径用）
                sb.Append(",\"path\":[");
                NavMeshAgent agent = focus.GetComponent<NavMeshAgent>();
                if (agent != null && agent.path != null && agent.path.corners != null)
                {
                    Vector3[] corners = agent.path.corners;
                    int lim = Mathf.Min(corners.Length, 6);
                    for (int i = 0; i < lim; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(',');
                        }
                        sb.Append('[').Append(N(corners[i].x)).Append(',').Append(N(corners[i].z)).Append(']');
                    }
                }
                sb.Append(']');
            }
            sb.Append('}');

            // 牌面：遥控了几辆
            sb.Append(",\"remote\":").Append(_cars.Count).Append('}');
            return sb.ToString();
        }


        /// <summary>返回 true 表示这帧已经被遥控接管，调用方直接 return false。</summary>
        internal static bool Drive(Command c, Transform t, Rigidbody rb, VehicleBehavior behavior,
            LayerMask mask, float dt)
        {
            if (rb == null)
            {
                return false;
            }

            // 遥控驾驶没有编队逻辑兜底，玩家车就在前方时必须自己刹住，
            // 否则 18 m/s 顶上去会把玩家车整辆推走。
            if (c.Mode <= 2 && c.HoldUntil > Time.unscaledTime &&
                !(c.Mode == 1 && c.Throttle < -0.05f))
            {
                // 避让锁定期内整帧不动：不执行指令，只踩刹车
                if (behavior != null)
                {
                    PatchUpdateFollowState.SetBehavior(behavior, true);
                    behavior.Move(0f, 0f, false);
                }
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                rb.angularVelocity = Vector3.zero;
                return true;
            }
            if (c.Mode <= 2 && AvoidPlayer(c, t, rb, behavior))
            {
                return true;
            }

            // 手动遥控默认走轮子：VehicleBehavior.Move(steer, accel) 就是玩家车
            // 每帧收到的同一条指令，加速、刹车、打滑、转向半径都来自扭矩和摩擦，
            // 手感才像"开"而不是"平移"。phys:0 可以退回直接写速度（秒响应）。
            if (c.Mode == 1 && c.Phys && behavior != null)
            {
                PatchUpdateFollowState.SetBehavior(behavior, true);
                if (rb.IsSleeping())
                {
                    rb.WakeUp();
                }
                behavior.Move(c.Steer, c.Throttle, false);
                return true;
            }

            // 收油阶段：轮子扭矩是"锁存"的，必须继续每帧发指令才能刹住。
            // 高于 2 m/s 给反向油门（走 m_BrakeTorque 那条分支），低速改成 accel=0
            // （accel==0 本身就是刹车分支），避免负扭矩变成倒车。
            if (c.Mode == 3 && behavior != null)
            {
                Vector3 vFlat = rb.velocity;
                vFlat.y = 0f;
                float sp = vFlat.magnitude;
                PatchUpdateFollowState.SetBehavior(behavior, true);
                behavior.Move(0f, sp > 2f ? -0.85f : 0f, false);
                if (sp < 0.5f)
                {
                    behavior.Move(0f, 0f, false);
                    c.Mode = 4;
                }
                return true;
            }

            float yaw = t.rotation.eulerAngles.y;
            float speed = 0f;

            if (c.Mode == 1)
            {
                // 手动：方向 ±90°/s，油门 ±25 m/s。负油门就是倒车。
                yaw += c.Steer * 90f * dt;
                speed = c.Throttle * 25f;
            }
            else
            {
                // 去目标点：先问 NavMeshAgent 要下一个拐点，再按拐点拧车头。
                // 直接朝终点开会在建筑/岩壁前顶死，拐点才是"会开车"的部分。
                Vector3 aim = c.Target;
                NavMeshAgent agent = t.GetComponent<NavMeshAgent>();
                if (agent != null)
                {
                    agent.SetDestination(c.Target);
                    Vector3[] corners = agent.path != null ? agent.path.corners : null;
                    if (corners != null && corners.Length > 1)
                    {
                        aim = corners[1];
                    }
                }

                Vector3 d = aim - t.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > 0.5f)
                {
                    float wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    float delta = Mathf.DeltaAngle(yaw, wantYaw);
                    yaw += Mathf.Clamp(delta, -90f * dt, 90f * dt);
                }

                // 快到终点就收油，慢慢靠上去；车头没对准时也收油。
                speed = Mathf.Min(c.Speed, dist * 1.5f);
                float remain = Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg));
                if (remain > 45f)
                {
                    speed = Mathf.Min(speed, 8f);
                }
                if (dist < 2f)
                {
                    speed = 0f;
                }

                // 贴近玩家时限速：避让锁定期一过，goto 会立刻按 15 m/s 写速度，
                // 一帧就前进 0.2 m，看起来像"一下一下往里蹭"。靠近就只允许慢慢挪。
                if (c.LastDist < c.LastFloor + 2f)
                {
                    speed = 0f;
                }
                else if (c.LastDist < c.LastFloor + 6f)
                {
                    speed = Mathf.Min(speed, 4f);
                }
            }

            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float push = Mathf.Abs(speed);
            Vector3 dir = speed >= 0f ? fwd : -fwd;
            Vector3 v = rb.velocity;
            rb.velocity = new Vector3(dir.x * push, v.y, dir.z * push);
            rb.angularVelocity = Vector3.zero;

            // 贴地：和跟随逻辑同一套（只认够平的法线，倾角再夹一层）
            Vector3 up = Vector3.up;
            RaycastHit hit;
            if (Physics.Raycast(t.position + Vector3.up * 3f, Vector3.down, out hit, 8f, mask)
                && hit.normal.y >= 0.6f
                && Vector3.Angle(Vector3.up, hit.normal) <= 30f)
            {
                up = hit.normal;
            }
            t.rotation = Quaternion.LookRotation(fwd, up);
            return true;
        }
    }
}

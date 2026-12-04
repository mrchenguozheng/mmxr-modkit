using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Map;
using Mm24f.UI;
using MMXR.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MMXR.PhotoMode
{
    /// <summary>
    /// 拍照模式：独立插件，不改战斗逻辑，不碰存档。
    ///
    /// MVP：
    ///   - F7 进入/退出，F12 保存原生分辨率 PNG
    ///   - 进入时接管 CamController 主相机、暂停 SystemTime、隐藏游戏 Canvas
    ///   - 轨道机位：移动鼠标旋转（光标已锁），滚轮缩放，围绕当前跟随角色的 __CAMERA
    ///   - 退出时按进入前的快照反向恢复相机、CinemachineBrain、FreeCamera、时间、UI、光标
    ///
    /// 输入说明：
    ///   F7/F12 是插件自己的界面键，不读游戏动作；轨道鼠标用 Input.GetAxisRaw("Mouse X/Y")，
    ///   不是 Vehicle/Character 的游戏动作。游戏动作本身仍按工程规则走 Rewired。
    /// </summary>
    [BepInPlugin(MxId.PhotoMode, "MMXR 拍照模式", "1.20.86")]
    public class PhotoModePlugin : BaseUnityPlugin
    {
        private const string ToggleId = "photomode.toggle";
        private const string ShotId = "photomode.shot";
        private const string TimeBackId = "photomode.timeback";
        private const string TimeFwdId = "photomode.timefwd";
        private const string CameraLocator = "__CAMERA";

        private KeyCode _toggleKey = KeyCode.F5;
        private KeyCode _shotKey = KeyCode.F6;
        private KeyCode _timeBackKey = KeyCode.LeftBracket;
        private KeyCode _timeFwdKey = KeyCode.RightBracket;

        /// <summary>补光的粒度：一天 8 档，0/3/6/9/12/15/18/21 点，最后一档也还在当天。</summary>
        private const int TimeSlotHours = 3;
        private const int TimeSlotsPerDay = 24 / TimeSlotHours;

        private CamController _cc;
        private Camera _cam;
        private Transform _following;
        private Transform _pivot;
        private Vector3 _pivotPos;
        private float _pivotLift;
        private float _yaw;
        private float _pitch;
        private float _radius;
        private float _radiusInit;
        private float _fov;
        private Vector3 _orbitOffset;
        private bool _selfHidden;
        private readonly List<Renderer> _selfRenderers = new List<Renderer>();
        private readonly List<Light> _selfLights = new List<Light>();

        private bool _active;
        private bool _paused;
        private bool _locked;
        private bool _gameLocked;
        private bool _uiHidden;
        private bool _perspectiveHidden;
        private bool _shotRunning;
        private string _notice;
        private float _noticeUntil;
        /// <summary>鼠标自由视角的启用时刻，之前 0.2 s 丢弃锁定瞬间的假位移。</summary>
        private float _lookArm;

        private Vector3 _oldCameraPos;
        private Quaternion _oldCameraRot;
        private float _oldNearClip;
        private float _oldFov;
        private RenderTexture _oldTargetTexture;

        private CursorLockMode _oldCursorLock;
        private bool _oldCursorVisible;

        private readonly List<BehaviourState> _brains = new List<BehaviourState>();
        private readonly List<FreeCameraState> _freeCameras = new List<FreeCameraState>();
        private readonly List<CanvasState> _canvases = new List<CanvasState>();
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        private Font _font;
        private Texture2D _bg;
        private GUIStyle _box;
        private GUIStyle _title;
        private GUIStyle _line;
        private GUIStyle _quit;
        private string _lastShot;

        /// <summary>提示面板统一字号：标题和正文同一档，靠粗体区分标题。</summary>
        private const int UiFont = 18;

        /// <summary>左下角提示面板的高度，随「已保存」那一行有无变化，别的界面据此避让。</summary>
        private float PanelHeight()
        {
            float lineH = Mathf.Round(UiFont * 1.45f);
            int bodyLines = string.IsNullOrEmpty(_lastShot) ? 7 : 8;
            return 10f + lineH + 8f + bodyLines * (lineH + 6f) + 10f;
        }

        private Harmony _harmony;
        private bool _inputFreezeReady;

        private void Awake()
        {
            // 键位存进本插件自己的 BepInEx\config：改了 cfg 就是改了键
            MxHotkey.UseConfig("MMXR 拍照模式", Config);
            MxDeps.RequireShared("MMXR 拍照模式", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.PhotoMode, "MMXR 拍照模式", Info.Metadata.Version.ToString(),
                "暂停并接管主相机，轨道机位、隐藏 UI、输出 PNG");

            // 战斗里 legacy Input 的读取点（逃跑、自动攻击、菜单光标、瞄准开火）不看玩家控制锁，
            // 只能按读取者打补丁；这里只装闸门，不装补丁时不进入拍照模式也不会受影响。
            _harmony = new Harmony(MxId.PhotoMode);
            _inputFreezeReady = PhotoInputFreeze.Install(_harmony);

            // 这里只做登记与 F1 一览显示。运行时不走 MxHotkey.Pressed：拍照模式必须能在 F1 收起时直接开。
            _toggleKey = MxHotkey.Register("MMXR 拍照模式", ToggleId, "拍照模式", KeyCode.F5, false,
                "F5 进入/退出；移动鼠标旋转，滚轮缩放", 20);
            _shotKey = MxHotkey.Register("MMXR 拍照模式", ShotId, "拍照", KeyCode.F6, false,
                "F6 保存原生分辨率 PNG 到 BepInEx\\photos", 20);
            // 介入层：本插件自己读 Input，本来就不受面板开关约束；标上 Always 只为让面板把它算作常驻键
            MxHotkey.SetAlways(ToggleId, true);
            MxHotkey.SetAlways(ShotId, true);
            MxHotkey.SetState(ToggleId, false);

            // 时间两键同样自己读 Input（见 Update），登记只为 F1 一览里能查到当前绑的是什么
            _timeBackKey = MxHotkey.Register("MMXR 拍照模式", TimeBackId, "时间后退", KeyCode.LeftBracket, false,
                "[ 拍照时把时间往回拨 3 小时，不跨天", 20);
            _timeFwdKey = MxHotkey.Register("MMXR 拍照模式", TimeFwdId, "时间前进", KeyCode.RightBracket, false,
                "] 拍照时把时间往前拨 3 小时，不跨天", 20);
            MxHotkey.SetAlways(TimeBackId, true);
            MxHotkey.SetAlways(TimeFwdId, true);

            Logger.LogInfo("拍照模式已加载：F7 进入/退出，F12 拍照"
                + (_inputFreezeReady ? "（输入闸门已就绪）" : "（输入闸门未安装）"));
        }

        private void Update()
        {
            if (Input.GetKeyDown(_toggleKey))
            {
                Toggle();
            }

            // 时间控制是改游戏时钟本身，天色得跟着走：没有 DayNightController 的图（Z01 就没有）
            // 原版根本不随时刻变，这里按 DayNightController 同一套公式自己摆一次光。
            // 拍照内外都跑，退出拍照后时刻和画面才不会脱节。
            SyncSceneLighting();

            if (!_active)
            {
                return;
            }

            if (Input.GetKeyDown(_shotKey))
            {
                RequestShot();
            }

            if (Input.GetKeyDown(_timeBackKey))
            {
                ShiftTime(-1);
            }

            if (Input.GetKeyDown(_timeFwdKey))
            {
                ShiftTime(1);
            }

            if (_cam == null)
            {
                Exit();
                return;
            }

            // 游戏暂停后仍可能有逻辑改光标；拍照期间强制锁住，避免右键拖动时鼠标跑出窗口
            Cursor.visible = false;
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }

            OrbitUpdate();
        }

        private void OnGUI()
        {
            if (_shotRunning)
            {
                return;
            }

            if (!_active)
            {
                DrawNotice();
                return;
            }

            Matrix4x4 saved = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.identity;
                GUI.depth = -1000;
                EnsureGui();

                // 整块按字号算高度和行距：字号统一 18，行高留到 1.45 倍，行与行之间再隔 6px，
                // 这样 18 号字不会挤到上一行的下缘，框高也跟着行数走，不再写死 192。
                float fs = _line.fontSize;
                float lineH = Mathf.Round(fs * 1.45f);
                float step = lineH + 6f;
                bool hasShot = !string.IsNullOrEmpty(_lastShot);
                int bodyLines = hasShot ? 8 : 7;
                const float padX = 14f;
                const float padY = 10f;
                float boxW = 520f;
                float boxH = padY + lineH + 8f + bodyLines * step + padY;
                Rect rect = new Rect(16f, Screen.height - boxH - 16f, boxW, boxH);
                GUI.Box(rect, GUIContent.none, _box);

                float y = rect.y + padY;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH), "MMXR 拍照模式", _title);
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    MxHotkey.Describe(ToggleId) + " 退出拍照模式", _quit);
                y += lineH + 8f;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    "移动鼠标旋转   ·   滚轮缩放   ·   Q/E 焦段", _line);
                y += step;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    "WASD 平移   ·   Space/Ctrl 升降   ·   Shift 加速 ×8", _line);
                y += step;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    "R 复位机位   ·   H 隐藏自身", _line);
                y += step;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    "时间 " + ClockText() + "   ·   [ / ] 前后拨 3 小时（不跨天）", _line);
                y += step;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    MxHotkey.Describe(ShotId) + " 拍照   ·   存原生分辨率 PNG", _line);
                y += step;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    "半径 " + _radius.ToString("0.0") + " m   ·   焦段 " + _fov.ToString("0") + "°"
                    + (_orbitOffset.sqrMagnitude > 0.01f ? "   ·   已离开目标" : ""), _line);
                y += step;
                Vector3 camPos = _cam != null ? _cam.transform.position : Vector3.zero;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                    "高度 " + camPos.y.ToString("0.0") + " m   ·   位置 "
                    + camPos.x.ToString("0.0") + ", " + camPos.z.ToString("0.0"), _line);
                if (hasShot)
                {
                    y += step;
                    GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH),
                        "已保存：" + Path.GetFileName(_lastShot), _line);
                }
                DrawNotice();
            }
            finally
            {
                GUI.matrix = saved;
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_active)
                {
                    Exit();
                }
            }
            catch (Exception)
            {
            }

            PhotoInputFreeze.SetActive(false);

            try
            {
                if (_harmony != null)
                {
                    _harmony.UnpatchSelf();
                    _harmony = null;
                }
            }
            catch (Exception)
            {
            }

            if (_bg != null)
            {
                UnityEngine.Object.Destroy(_bg);
                _bg = null;
            }
            if (_font != null)
            {
                UnityEngine.Object.Destroy(_font);
                _font = null;
            }
        }

        private void Toggle()
        {
            if (_active)
            {
                Exit();
            }
            else
            {
                string reason;
                if (!CanEnter(out reason))
                {
                    MxLog.W("拍照模式：拒绝进入 —— " + reason);
                    ShowNotice(reason);
                    return;
                }

                Enter();
            }
        }

        /// <summary>
        /// 照游戏自己那套单点门控（MenuController.Update：(!IsUserControlLocked || IsOpened) && !ActionMenu.IsOpened）：
        /// 别的菜单开着、玩家控制被锁时不进拍照模式，比先进去再硬隐藏 UI 干净。
        /// </summary>
        private bool CanEnter(out string reason)
        {
            reason = null;

            try
            {
                ActionMenu actionMenu = Singleton<ActionMenu>.Instance;
                if (actionMenu != null && actionMenu.IsOpened)
                {
                    reason = "游戏指令菜单开着，先选一个指令关掉";
                    return false;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                MenuController menuController = Singleton<MenuController>.Instance;
                if (menuController != null && menuController.IsOpened)
                {
                    reason = "系统菜单开着，先关掉";
                    return false;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                GameManager gameManager = Singleton<GameManager>.Instance;
                if (gameManager != null && gameManager.IsUserControlLocked)
                {
                    reason = "玩家控制被锁（对话/演出中），此时拍照会拍进过场状态";
                    return false;
                }
            }
            catch (Exception)
            {
            }

            return true;
        }

        private void ShowNotice(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + 2.5f;
        }

        /// <summary>把游戏时钟按 3 小时档往前往后拨，始终留在当天（SurvivedDay 不变）。</summary>
        private void ShiftTime(int dir)
        {
            var gm = Singleton<GameManager>.Instance;
            if (gm == null || gm.saveData == null)
            {
                ShowNotice("改不了时间：GameManager 不在（还在标题页？）");
                return;
            }

            double fullDay = gm.SecondsInFullDay;
            if (fullDay <= 1.0)
            {
                ShowNotice("改不了时间：一天时长异常 " + fullDay.ToString("0"));
                return;
            }

            double hourSec = fullDay / 24.0;
            double slotSec = hourSec * TimeSlotHours;

            // 玩家看到的钟点是 GameManager.CurrentTime（含 OFFSET_DATETIME），
            // 而能写的是 SaveData._currentTime（不含偏移、SurvivedDay 按它的日界算）。
            // 所以档位用 CurrentTime 定，改动用差值换算回 _currentTime。
            double curClock = gm.CurrentTime % fullDay;
            if (curClock < 0.0)
            {
                curClock += fullDay;
            }
            double baseTod = gm.saveData._currentTime % fullDay;
            if (baseTod < 0.0)
            {
                baseTod += fullDay;
            }
            double dayStart = gm.saveData._currentTime - baseTod;

            double slotF = curClock / slotSec;
            // 严格走上一档/下一档：刚好处在档点上也要真的动一格，不是原地吸附
            int next = dir > 0
                ? (int)Math.Floor(slotF + 0.0001) + 1
                : (int)Math.Ceiling(slotF - 0.0001) - 1;
            if (next > TimeSlotsPerDay - 1)
            {
                ShowNotice("时间已到当天最后一档 " + (TimeSlotsPerDay - 1) * TimeSlotHours + ":00");
                return;
            }
            if (next < 0)
            {
                ShowNotice("时间已到当天第一档 00:00");
                return;
            }

            // 只挪当天余数，日序号（SurvivedDay）原样保留 → 不会跨天
            double newBaseTod = baseTod + (next * slotSec - curClock);
            if (newBaseTod < 0.0)
            {
                newBaseTod += fullDay;
            }
            if (newBaseTod >= fullDay)
            {
                newBaseTod -= fullDay;
            }
            gm.saveData._currentTime = dayStart + newBaseTod;

            ShowNotice("时间 " + ClockText() + "   ·   第 " + (next * TimeSlotHours).ToString("00") + " 点档");
        }

        private static float _lastLightSync;
        private static float _lastLightLog;
        private static readonly Dictionary<int, float> _sunBase = new Dictionary<int, float>();

        /// <summary>
        /// 让场景光照跟上游戏时钟。有 DayNightController 的图原版自己每帧在摆，别插手；
        /// 没有的图（Z01）原版常年不动，这里照 DayNightController 那套公式补一遍：
        /// 太阳欧拉 = 时刻×360-90，强度按 0.23 / 0.25 / 0.73 / 0.75 四个拐点收放。
        /// 天空盒的 m_time 直接写成本地时刻，让 SkyBox.Update 里的 compose_sky 立刻重算。
        /// </summary>
        private static void SyncSceneLighting()
        {
            if (Time.unscaledTime - _lastLightSync < 0.25f)
            {
                return;
            }
            _lastLightSync = Time.unscaledTime;

            var gm = Singleton<GameManager>.Instance;
            if (gm == null || gm.saveData == null)
            {
                return;
            }
            // 接管光照会改原版观感（Z01 本来是固定白天），想保持原样把这个调成 0
            if (MxTuning.Get("PhotoTimeRelight", 1f) < 0.5f)
            {
                return;
            }
            // 标题画面的布光是美术定的，别拿游戏时钟去摆它
            if (SceneManager.GetActiveScene().name == "Title")
            {
                return;
            }

            float fullDay = gm.SecondsInFullDay;
            if (fullDay <= 1f)
            {
                return;
            }

            double tod = gm.CurrentTime % fullDay;
            if (tod < 0.0)
            {
                tod += fullDay;
            }
            float hours = (float)(tod / fullDay * 24.0);
            float t = hours / 24f;

            try
            {
                int litCount = 0;
                int skyCount = 0;
                if (UnityEngine.Object.FindObjectsOfType<DayNightController>().Length == 0)
                {
                    foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
                    {
                        if (l.type != LightType.Directional)
                        {
                            continue;
                        }
                        int key = l.GetInstanceID();
                        if (!_sunBase.ContainsKey(key))
                        {
                            _sunBase[key] = l.intensity;
                        }
                        float k = 1f;
                        if (t <= 0.23f || t >= 0.75f)
                        {
                            k = 0f;
                        }
                        else if (t <= 0.25f)
                        {
                            k = Mathf.Clamp01((t - 0.23f) * 50f);
                        }
                        else if (t >= 0.73f)
                        {
                            k = Mathf.Clamp01(1f - (t - 0.73f) * 50f);
                        }
                        l.transform.localRotation = Quaternion.Euler(t * 360f - 90f, 170f, 0f);
                        l.intensity = _sunBase[key] * k;
                        litCount++;
                    }
                }

                foreach (var sb in UnityEngine.Object.FindObjectsOfType<SkyBox>())
                {
                    var ty = sb.GetType();
                    var ft = ty.GetField("m_time",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (ft != null)
                    {
                        ft.SetValue(sb, hours);
                    }
                    var fs = ty.GetField("m_time_speed",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (fs != null && (float)fs.GetValue(sb) != 0f)
                    {
                        // 别让它自己漂：漂了就会跟时钟错开
                        fs.SetValue(sb, 0f);
                    }
                    skyCount++;
                }

                if (Time.unscaledTime - _lastLightLog > 30f)
                {
                    _lastLightLog = Time.unscaledTime;
                    MxLog.D("光照同步 t=" + t.ToString("0.000") + " 太阳=" + litCount
                        + " 天空=" + skyCount + " 时刻=" + hours.ToString("0.00"));
                }
            }
            catch (Exception ex)
            {
                MxLog.W("拍照模式 光照同步失败：" + ex.GetType().Name + ": " + ex.Message);
            }
        }

        /// <summary>当前时刻 HH:MM，取 _currentTime 的当天余数，跟档位同一基准。</summary>
        private static string ClockText()
        {
            var gm = Singleton<GameManager>.Instance;
            if (gm == null || gm.saveData == null)
            {
                return "--:--";
            }

            double fullDay = gm.SecondsInFullDay;
            if (fullDay <= 1.0)
            {
                return "--:--";
            }

            double tod = gm.CurrentTime % fullDay;
            if (tod < 0.0)
            {
                tod += fullDay;
            }
            double hourSec = fullDay / 24.0;
            int hh = (int)Math.Floor(tod / hourSec);
            int mm = (int)Math.Floor((tod - hh * hourSec) / (hourSec / 60.0));
            if (hh > 23) { hh = 23; }
            if (mm > 59) { mm = 59; }
            return hh.ToString("00") + ":" + mm.ToString("00");
        }

        private void DrawNotice()
        {
            if (string.IsNullOrEmpty(_notice) || Time.unscaledTime > _noticeUntil)
            {
                return;
            }

            Matrix4x4 saved = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.identity;
                GUI.depth = -1000;
                EnsureGui();
                Rect rect = new Rect(16f, _active ? Screen.height - PanelHeight() - 64f : Screen.height - 62f, 520f, 40f);
                GUI.Box(rect, GUIContent.none, _box);
                GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f),
                    "拍照模式：" + _notice, _line);
            }
            finally
            {
                GUI.matrix = saved;
            }
        }

        /// <summary>TimeKeeper._pauseCount，借游戏 CallerFilePath 那套思路把来源和计数一起记进日志。</summary>
        private static int PauseCount()
        {
            return PrivateInt(TimeManager.SystemTime, "_pauseCount");
        }

        private static string ControlLockCounts()
        {
            int cam = -1;
            int game = -1;
            try
            {
                CamController cc = CamController.Instance;
                if (cc != null)
                {
                    cam = PrivateInt(cc, "_lockUserControl");
                }
            }
            catch (Exception)
            {
            }
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                if (gm != null)
                {
                    game = PrivateInt(gm, "_lockUserControl");
                }
            }
            catch (Exception)
            {
            }
            return "相机 " + cam + " / 全局 " + game;
        }

        private static int PrivateInt(object target, string field)
        {
            if (target == null)
            {
                return -1;
            }
            try
            {
                FieldInfo fi = target.GetType().GetField(field,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (fi == null)
                {
                    return -1;
                }
                object value = fi.GetValue(target);
                return value == null ? -1 : Convert.ToInt32(value);
            }
            catch (Exception)
            {
                return -1;
            }
        }

        /// <summary>
        /// 正常情况下直接拿 CamController.Following。某些剧情/载具状态下这个字段是空的，
        /// 但主相机仍由 Cinemachine 的 VirtualCamera 跟随目标驱动；这时从 ActiveVirtualCamera.Follow 取轴心。
        /// </summary>
        private static Transform ResolveFollowing(CamController cc)
        {
            if (cc.Following != null)
            {
                return cc.Following;
            }
            Camera cam = cc.Camera;
            if (cam == null)
            {
                return null;
            }
            MonoBehaviour[] components = cam.GetComponents<MonoBehaviour>();
            for (int i = 0; i < components.Length; i++)
            {
                MonoBehaviour mb = components[i];
                if (mb == null || mb.GetType().Name != "CinemachineBrain")
                {
                    continue;
                }
                try
                {
                    System.Reflection.PropertyInfo activeProp = mb.GetType().GetProperty(
                        "ActiveVirtualCamera",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                    object active = activeProp == null ? null : activeProp.GetValue(mb);
                    if (active == null)
                    {
                        continue;
                    }
                    System.Reflection.PropertyInfo followProp = active.GetType().GetProperty(
                        "Follow",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                    Transform follow = followProp == null ? null : followProp.GetValue(active) as Transform;
                    if (follow != null)
                    {
                        return follow;
                    }
                }
                catch
                {
                    // Cinemachine 版本差异时退回原来的空目标提示，不影响主流程
                }
            }
            return null;
        }

        private void Enter()
        {
            if (_active)
            {
                return;
            }

            CamController cc = CamController.Instance;
            if (cc == null || cc.Camera == null)
            {
                MxLog.W("拍照模式：找不到 CamController 或主相机（先进入游戏）");
                return;
            }

            Transform following = ResolveFollowing(cc);
            if (following == null)
            {
                MxLog.W("拍照模式：当前没有跟随目标（先控制角色或战车，再按拍照键）");
                return;
            }

            try
            {
                cc.RequestExclusive();
            }
            catch (Exception ex)
            {
                MxLog.W("拍照模式：主相机已被其它逻辑独占，进入失败：" + ex.Message);
                return;
            }

            _cc = cc;
            _cam = cc.Camera;
            _following = following;
            _active = true;
            _paused = false;
            _locked = false;
            _uiHidden = false;
            _perspectiveHidden = false;
            _brains.Clear();
            _freeCameras.Clear();
            _canvases.Clear();
            _lastShot = null;

            try
            {
                _oldCameraPos = _cam.transform.position;
                _oldCameraRot = _cam.transform.rotation;
                _oldNearClip = _cam.nearClipPlane;
                _oldFov = _cam.fieldOfView;
                _oldTargetTexture = _cam.targetTexture;

                _pivot = LocatorFinder.Find(_following.gameObject, CameraLocator);
                if (_pivot == null)
                {
                    _pivot = _following;
                    _pivotLift = 1.1f;
                }
                else
                {
                    _pivotLift = 0f;
                }
                _pivotPos = _pivot.position + Vector3.up * _pivotLift;
                InitOrbit();
                _radiusInit = _radius;
                _fov = _oldFov;
                _orbitOffset = Vector3.zero;
                _selfHidden = false;
                _selfRenderers.Clear();
                _selfLights.Clear();

                HideUi();

                // 关掉 CinemachineBrain：否则它仍会按 VirtualCamera 覆盖手动 transform
                MonoBehaviour[] components = _cam.GetComponents<MonoBehaviour>();
                for (int i = 0; i < components.Length; i++)
                {
                    MonoBehaviour mb = components[i];
                    if (mb == null || mb.GetType().Name != "CinemachineBrain")
                    {
                        continue;
                    }
                    Behaviour b = mb as Behaviour;
                    if (b == null)
                    {
                        continue;
                    }
                    _brains.Add(new BehaviourState { Component = b, Enabled = b.enabled });
                    b.enabled = false;
                }

                // 只关 CinemachineBrain 不够：当前 VirtualCamera 上的 FreeCamera.Update 仍会写主相机
                FreeCamera[] freeCameras = UnityEngine.Object.FindObjectsOfType<FreeCamera>();
                for (int i = 0; i < freeCameras.Length; i++)
                {
                    FreeCamera fc = freeCameras[i];
                    if (fc == null || !fc.enabled)
                    {
                        continue;
                    }
                    _freeCameras.Add(new FreeCameraState { Component = fc, Enabled = true });
                    fc.enabled = false;
                }

                _cc.LockPlayerControl();
                _locked = true;

                // CamController 的锁只影响读 CamController 的代码；GameManager 的锁才是 IsUserControlLocked，
                // 角色/载具输入、键位提示、逃跑 HUD 都看它。两个都锁上，覆盖才全。
                GameManager gameManager = Singleton<GameManager>.Instance;
                if (gameManager != null)
                {
                    gameManager.LockPlayerControl();
                    _gameLocked = true;
                }

                // 先关闸门再暂停：避免同一帧里游戏侧把这一下的按键读走
                PhotoInputFreeze.SetActive(true);

                TimeManager.SystemTime.Pause("PhotoMode.Enter");
                _paused = true;

                _oldCursorLock = Cursor.lockState;
                _oldCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                // 锁定瞬间会产生一次假位移，前 0.2 s 不转，免得一进就歪
                _lookArm = Time.unscaledTime + 0.2f;

                _cam.nearClipPlane = 0.03f;
                PlaceCamera();

                MxHotkey.SetState(ToggleId, true);
                MxHotkey.SuppressPanel("photomode", true);
                MxHotkey.FreezeKeys(true);
                // 拍照画面要干净：常驻距离这类只读标签自己按这个标志收手
                MxUiGate.PhotoMode = true;
                MxLog.I("拍照模式 进入：目标=" + _following.name + "，相机=" + _cam.name
                    + "，Canvas=" + _canvases.Count + "，FreeCamera=" + _freeCameras.Count
                    + "，CinemachineBrain=" + _brains.Count
                    + "，暂停计数=" + PauseCount() + "，控制锁=" + ControlLockCounts());
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式 进入失败：" + ex.GetType().Name + ": " + ex.Message);
                Exit();
            }
        }

        private void Exit()
        {
            if (!_active)
            {
                return;
            }

            _active = false;

            // 第一时间开闸门：恢复过程是同一帧内的同步代码，中间不会插入游戏的 Update；
            // 放在最前面是为了下面任何一步抛异常都不会把游戏输入永久冻住。
            PhotoInputFreeze.SetActive(false);

            try
            {
                RestoreUi();
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：恢复 UI 失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                for (int i = 0; i < _selfRenderers.Count; i++)
                {
                    if (_selfRenderers[i] != null)
                    {
                        _selfRenderers[i].enabled = true;
                    }
                }
                for (int i = 0; i < _selfLights.Count; i++)
                {
                    if (_selfLights[i] != null)
                    {
                        _selfLights[i].enabled = true;
                    }
                }
                _selfRenderers.Clear();
                _selfLights.Clear();
                _selfHidden = false;
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：恢复自身可见性失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                if (_paused)
                {
                    TimeManager.SystemTime.Resume("PhotoMode.Exit");
                    _paused = false;
                }
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：恢复时间失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                if (_locked && _cc != null)
                {
                    _cc.UnlockPlayerControl();
                    _locked = false;
                }
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：解除相机输入锁失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                if (_gameLocked)
                {
                    GameManager gameManager = Singleton<GameManager>.Instance;
                    if (gameManager != null)
                    {
                        gameManager.UnlockPlayerControl();
                    }
                    _gameLocked = false;
                }
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：解除玩家控制锁失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                for (int i = 0; i < _freeCameras.Count; i++)
                {
                    FreeCameraState st = _freeCameras[i];
                    if (st.Component != null)
                    {
                        st.Component.enabled = st.Enabled;
                    }
                }
                _freeCameras.Clear();
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：恢复 FreeCamera 失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                for (int i = 0; i < _brains.Count; i++)
                {
                    BehaviourState st = _brains[i];
                    if (st.Component != null)
                    {
                        st.Component.enabled = st.Enabled;
                    }
                }
                _brains.Clear();
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：恢复 CinemachineBrain 失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                if (_cam != null)
                {
                    _cam.nearClipPlane = _oldNearClip;
                    _cam.fieldOfView = _oldFov;
                    _cam.targetTexture = _oldTargetTexture;
                    _cam.transform.position = _oldCameraPos;
                    _cam.transform.rotation = _oldCameraRot;
                }
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：恢复相机失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                if (_cc != null)
                {
                    _cc.ReleaseExclusive();
                }
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式：释放主相机独占失败：" + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                Cursor.lockState = _oldCursorLock;
                Cursor.visible = _oldCursorVisible;
            }
            catch (Exception)
            {
            }

            MxHotkey.SetState(ToggleId, false);
            MxHotkey.SuppressPanel("photomode", false);
            MxHotkey.FreezeKeys(false);
            MxUiGate.PhotoMode = false;
            MxLog.I("拍照模式 退出：相机、时间、UI 已恢复（暂停计数=" + PauseCount()
                + "，控制锁=" + ControlLockCounts() + "）");

            _cc = null;
            _cam = null;
            _following = null;
            _pivot = null;
            _shotRunning = false;
            _radius = 0f;
            _radiusInit = 0f;
            _orbitOffset = Vector3.zero;
        }

        private void InitOrbit()
        {
            Vector3 fromPivot = _cam.transform.position - _pivotPos;
            _radius = fromPivot.magnitude;
            if (_radius < 0.1f)
            {
                _radius = 8f;
                _yaw = _following.eulerAngles.y;
                _pitch = 15f;
                return;
            }

            _radius = Mathf.Clamp(_radius, 0.5f, 40f);
            _yaw = Mathf.Atan2(fromPivot.x, -fromPivot.z) * Mathf.Rad2Deg;
            _pitch = Mathf.Asin(Mathf.Clamp(fromPivot.y / _radius, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private void OrbitUpdate()
        {
            // 光标一直是锁定的，鼠标一动就转，不用按右键
            if (Time.unscaledTime >= _lookArm)
            {
                float sense = MxTuning.Get("PhotoLookSense", 2f);
                float dx = Input.GetAxisRaw("Mouse X");
                float dy = Input.GetAxisRaw("Mouse Y");
                _yaw += dx * sense;
                _pitch -= dy * sense;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                _radius -= scroll * 0.8f;
                _radius = Mathf.Clamp(_radius, 0.5f, 40f);
            }

            // 焦段：Q 拉近（FOV 变小）、E 拉远；15° 是长焦压缩，90° 是广角
            float fovStep = 30f * Time.unscaledDeltaTime;
            if (Input.GetKey(KeyCode.Q))
            {
                _fov -= fovStep;
            }
            if (Input.GetKey(KeyCode.E))
            {
                _fov += fovStep;
            }
            _fov = Mathf.Clamp(_fov, 15f, 90f);

            // 自由平移：脱离轨道中心，WASD 沿视线平面推，Space/Ctrl 升降，Shift 三倍速
            float speed = Mathf.Clamp(_radius * 0.35f, 1.5f, 12f);
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                // 倍率仍 8，但封顶 80 m/s：超过这个数一按就冲出场景
                speed = Mathf.Min(speed * 8f, 80f);
            }

            Vector3 move = Vector3.zero;
            Transform camTransform = _cam.transform;
            if (Input.GetKey(KeyCode.W)) { move += camTransform.forward; }
            if (Input.GetKey(KeyCode.S)) { move -= camTransform.forward; }
            if (Input.GetKey(KeyCode.A)) { move -= camTransform.right; }
            if (Input.GetKey(KeyCode.D)) { move += camTransform.right; }
            if (Input.GetKey(KeyCode.Space)) { move += Vector3.up; }
            if (Input.GetKey(KeyCode.LeftControl)) { move -= Vector3.up; }
            if (move.sqrMagnitude > 0.0001f)
            {
                _orbitOffset += move.normalized * speed * Time.unscaledDeltaTime;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                Recenter();
            }
            if (Input.GetKeyDown(KeyCode.H))
            {
                ToggleSelf();
            }

            PlaceCamera();
        }

        /// <summary>复位到进入时的机位：偏移清零、焦段还原、半径还原、角度回到目标背后。</summary>
        private void Recenter()
        {
            _orbitOffset = Vector3.zero;
            _fov = _oldFov;
            _radius = _radiusInit;
            if (_following != null)
            {
                _yaw = _following.eulerAngles.y;
                _pitch = 15f;
            }
            ShowNotice("机位已复位");
        }

        /// <summary>藏/显跟随目标本体。切 Renderer 会连车灯投影一起藏掉，所以 Light 也要跟着关；退出时全部还原。</summary>
        private void ToggleSelf()
        {
            _selfHidden = !_selfHidden;
            if (_selfRenderers.Count == 0 && _following != null)
            {
                Renderer[] renderers = _following.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        _selfRenderers.Add(renderers[i]);
                    }
                }

                Light[] lights = _following.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null)
                    {
                        _selfLights.Add(lights[i]);
                    }
                }
            }
            for (int i = 0; i < _selfRenderers.Count; i++)
            {
                if (_selfRenderers[i] != null)
                {
                    _selfRenderers[i].enabled = !_selfHidden;
                }
            }
            for (int i = 0; i < _selfLights.Count; i++)
            {
                if (_selfLights[i] != null)
                {
                    _selfLights[i].enabled = !_selfHidden;
                }
            }
            ShowNotice(_selfHidden ? "已隐藏自身" : "已显示自身");
        }

        private void PlaceCamera()
        {
            if (_cam == null || _pivot == null)
            {
                return;
            }

            _pivotPos = _pivot.position + Vector3.up * _pivotLift + _orbitOffset;
            Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 direction = orbit * Vector3.back;
            float distance = ResolveDistance(direction);
            Vector3 pos = _pivotPos + direction * distance;

            _cam.transform.position = pos;
            _cam.transform.rotation = Quaternion.LookRotation(_pivotPos - pos, Vector3.up);
            _cam.fieldOfView = _fov;
        }

        private float ResolveDistance(Vector3 direction)
        {
            float nearest = _radius;
            int count = Physics.SphereCastNonAlloc(_pivotPos, 0.12f, direction, _hits, _radius,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.collider == null || hit.distance < 0.05f)
                {
                    continue;
                }
                if (_following != null && hit.collider.transform.IsChildOf(_following))
                {
                    continue;
                }
                if (hit.distance < nearest)
                {
                    nearest = hit.distance - 0.05f;
                }
            }
            return Mathf.Max(0.5f, nearest);
        }

        private void HideUi()
        {
            try
            {
                if (PerspectiveCanvas.Instance != null)
                {
                    PerspectiveCanvas.Instance.RequestCanvasHide();
                    _perspectiveHidden = true;
                }
            }
            catch (Exception ex)
            {
                MxLog.W("拍照模式：PerspectiveCanvas 隐藏失败：" + ex.Message);
            }

            Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null)
                {
                    continue;
                }
                _canvases.Add(new CanvasState { Canvas = canvas, Enabled = canvas.enabled });
                canvas.enabled = false;
            }
            _uiHidden = true;
        }

        private void RestoreUi()
        {
            if (_uiHidden)
            {
                for (int i = 0; i < _canvases.Count; i++)
                {
                    CanvasState st = _canvases[i];
                    if (st.Canvas != null)
                    {
                        st.Canvas.enabled = st.Enabled;
                    }
                }
                _canvases.Clear();
                _uiHidden = false;
            }

            if (_perspectiveHidden)
            {
                if (PerspectiveCanvas.Instance != null)
                {
                    PerspectiveCanvas.Instance.ReleaseCanvasHide();
                }
                _perspectiveHidden = false;
            }
        }

        private void RequestShot()
        {
            if (_shotRunning)
            {
                return;
            }
            StartCoroutine(ShotRoutine());
        }

        private IEnumerator ShotRoutine()
        {
            _shotRunning = true;

            // 自己的 IMGUI 不能进截图；先让这一帧的 OnGUI 跳过，再等渲染结束
            yield return null;
            yield return new WaitForEndOfFrame();

            // 等渲染期间用户可能已经 F7 退出；这时不要再用已恢复的相机拍一张
            if (!_active)
            {
                _shotRunning = false;
                yield break;
            }

            string path = Path.Combine(Paths.BepInExRootPath, "photos",
                "MMXR_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Shot(path);
                _lastShot = path;
                MxLog.I("拍照模式 已保存：" + path + "（" + Screen.width + "x" + Screen.height + "）");
            }
            catch (Exception ex)
            {
                MxLog.E("拍照模式 保存失败：" + ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                _shotRunning = false;
            }
        }

        /// <summary>
        /// 与 AgentBridge.Shot() 同一路径：抓当前屏幕到临时 RT，Blit 翻转，读回 Texture2D，写 PNG。
        /// 这里复制实现，不依赖开发件 DEV_AgentBridge。
        /// </summary>
        private void Shot(string path)
        {
            int w = Screen.width;
            int h = Screen.height;

            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);

            // CaptureScreenshotIntoRenderTexture 的像素相对 RT 坐标是上下颠倒的，用 Blit 翻一次
            RenderTexture rt2 = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(rt, rt2, new Vector2(1f, -1f), new Vector2(0f, 1f));
            RenderTexture.ReleaseTemporary(rt);

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt2;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt2);

            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        private void EnsureGui()
        {
            if (_box != null)
            {
                return;
            }

            if (_font == null)
            {
                try
                {
                    _font = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 14);
                }
                catch (Exception)
                {
                }
            }

            _box = new GUIStyle(GUI.skin.box);
            _bg = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _bg.SetPixel(0, 0, new Color(0.04f, 0.07f, 0.11f, 0.86f));
            _bg.Apply();
            _box.normal.background = _bg;
            _box.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
            if (_font != null)
            {
                _box.font = _font;
            }

            _title = new GUIStyle(GUI.skin.label);
            _title.fontSize = UiFont;
            _title.fontStyle = FontStyle.Bold;
            _title.normal.textColor = Color.white;
            if (_font != null)
            {
                _title.font = _font;
            }

            _line = new GUIStyle(GUI.skin.label);
            _line.fontSize = UiFont;
            _line.normal.textColor = new Color(0.88f, 0.94f, 1f, 1f);
            if (_font != null)
            {
                _line.font = _font;
            }

            // 退出提示挂标题行右端，用琥珀色：跟键帽上「要按住 Shift」那种强调同一层意思
            _quit = new GUIStyle(_title);
            _quit.alignment = TextAnchor.MiddleRight;
            _quit.normal.textColor = new Color(1f, 0.78f, 0.45f, 1f);
        }

        private struct BehaviourState
        {
            public Behaviour Component;
            public bool Enabled;
        }

        private struct FreeCameraState
        {
            public FreeCamera Component;
            public bool Enabled;
        }

        private struct CanvasState
        {
            public Canvas Canvas;
            public bool Enabled;
        }
    }
}

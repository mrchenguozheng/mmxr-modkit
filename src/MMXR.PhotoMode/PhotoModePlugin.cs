using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Library;
using Mm24f.UI;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.PhotoMode
{
    /// <summary>
    /// 拍照模式：独立插件，不改战斗逻辑，不碰存档。
    ///
    /// MVP：
    ///   - F5 进入/退出，F9 保存原生分辨率 PNG
    ///   - 进入时接管 CamController 主相机、暂停 SystemTime、隐藏游戏 Canvas
    ///   - 轨道机位：移动鼠标旋转（光标已锁），滚轮缩放，围绕当前跟随角色的 __CAMERA
    ///   - 退出时按进入前的快照反向恢复相机、CinemachineBrain、FreeCamera、时间、UI、光标
    ///
    /// 输入说明：
    ///   F5/F9 是插件自己的界面键，不读游戏动作；轨道鼠标用 Input.GetAxisRaw("Mouse X/Y")，
    ///   不是 Vehicle/Character 的游戏动作。游戏动作本身仍按工程规则走 Rewired。
    /// </summary>
    [BepInPlugin(MxId.PhotoMode, "MMXR 拍照模式", MxVersion.Value)]
    public class PhotoModePlugin : BaseUnityPlugin
    {
        private const string ToggleId = "photomode.toggle";
        private const string ShotId = "photomode.shot";
        private const string TimeBackId = "photomode.timeback";
        private const string TimeFwdId = "photomode.timefwd";
        private const string CameraLocator = "__CAMERA";

        private KeyCode _toggleKey = KeyCode.F5;
        private KeyCode _shotKey = KeyCode.F9;
        private KeyCode _timeBackKey = KeyCode.PageUp;
        private KeyCode _timeFwdKey = KeyCode.PageDown;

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
        /// <summary>本次隐藏覆盖的范围：true=整队（全部人 + 全部车），false=只有自己这一套。</summary>
        private int _selfPeople;
        private int _selfCars;
        private int _selfFollower;
        private readonly List<OwnPart> _selfParts = new List<OwnPart>();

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

        // 进拍照那一刻的时钟基线，退出时写回
        private double _enterCurrentTime;
        private int _enterSurvivedDay;
        private bool _hasEnterTime;

        /// <summary>提示面板统一字号：标题和正文同一档，靠粗体区分标题。</summary>
        private const int UiFont = 18;

        /// <summary>左下角提示面板的高度，随「已保存」那一行有无变化，别的界面据此避让。</summary>
        private float PanelHeight()
        {
            float lineH = Mathf.Round(UiFont * 1.45f);
            return 10f + lineH + 8f + BodyLines().Count * (lineH + 6f) + 10f;
        }

        /// <summary>面板正文。每行一件事，实时量取宽度用，也保证行数和框高一致。</summary>
        private List<string> BodyLines()
        {
            var lines = new List<string>();
            lines.Add("移动鼠标旋转   ·   滚轮缩放   ·   Q/E 变焦");
            lines.Add("WASD 平移   ·   Space/Ctrl 升降   ·   Shift ×8");
            // H 那一行直接把当前状态写出来：原来「隐藏了谁」是另一条横幅，挤在面板上沿会被框边裁掉半行
            string self = _selfHidden
                ? (_selfPeople + _selfCars > 0
                    ? "H 显示己方（已藏 人 " + _selfPeople + " · 车 " + _selfCars + "）"
                    : "H 显示己方（已藏自身）")
                : "H 隐藏己方（人 + 车）";
            lines.Add("R 复位机位   ·   " + self);
            lines.Add("时间 " + ClockText() + "   ·   档 " + (_timeIndex + 1) + "/" + Mathf.Max(1, _timeSteps.Count)
                + "   ·   [ ] / PgUp·PgDn 换档");

            string stat = "半径 " + _radius.ToString("0.0") + " m   ·   焦段 " + _fov.ToString("0") + "°";
            if (_orbitOffset.sqrMagnitude > 0.01f)
            {
                stat += "   ·   已离开目标";
            }
            lines.Add(stat);

            Vector3 camPos = _cam != null ? _cam.transform.position : Vector3.zero;
            lines.Add("高度 " + camPos.y.ToString("0.0") + " m   ·   位置 "
                + camPos.x.ToString("0.0") + ", " + camPos.z.ToString("0.0"));

            if (!string.IsNullOrEmpty(_lastShot))
            {
                lines.Add("已保存：" + Path.GetFileName(_lastShot));
            }
            // 临时提示并进面板当最后一行：单开一条横幅挂在面板上沿，文字下半会被框边切掉
            if (_active && !string.IsNullOrEmpty(_notice) && Time.unscaledTime <= _noticeUntil)
            {
                lines.Add(_notice);
            }
            return lines;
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
            // 只能按读取者打补丁；这 4 条补丁在这台 mono 上要 300 ms，改成第一次按 F5 时才装，
            // 不占启动期白窗。没进过拍照模式就完全不装，也不影响正常游玩。
            _harmony = new Harmony(MxId.PhotoMode);

            // 这里只做登记与 F1 一览显示。运行时不走 MxHotkey.Pressed：拍照模式必须能在 F1 收起时直接开。
            _toggleKey = MxHotkey.Register("MMXR 拍照模式", ToggleId, "拍照模式", KeyCode.F5, false,
                "F5 进入/退出；移动鼠标旋转，滚轮缩放", 20);
            _shotKey = MxHotkey.Register("MMXR 拍照模式", ShotId, "拍一张", KeyCode.F9, false,
                "F9 保存原生分辨率 PNG 到 BepInEx\\photos", 20);
            // 介入层：本插件自己读 Input，本来就不受面板开关约束；标上 Always 只为让面板把它算作常驻键
            MxHotkey.SetAlways(ToggleId, true);
            MxHotkey.SetAlways(ShotId, true);
            MxHotkey.SetState(ToggleId, false);

            // 时间两键同样自己读 Input（见 Update），登记只为 F1 一览里能查到当前绑的是什么
            _timeBackKey = MxHotkey.Register("MMXR 拍照模式", TimeBackId, "时间后退", KeyCode.PageUp, false,
                "PageUp 拍照时把时间退后一档，不跨天", 20);
            _timeFwdKey = MxHotkey.Register("MMXR 拍照模式", TimeFwdId, "时间前进", KeyCode.PageDown, false,
                "PageDown 拍照时把时间前进一档，不跨天", 20);
            MxHotkey.SetAlways(TimeBackId, true);
            MxHotkey.SetAlways(TimeFwdId, true);

            Logger.LogInfo("拍照模式已加载：F5 进入/退出，F9 拍照（输入闸门改为首次按 F5 时安装）");
        }

        /// <summary>输入闸门的 4 条补丁按需安装：只装一次，第一次进拍照模式时装。</summary>
        private void EnsureInputFreeze()
        {
            if (_inputFreezeReady)
            {
                return;
            }
            long t0 = System.Environment.TickCount;
            _inputFreezeReady = PhotoInputFreeze.Install(_harmony);
            MxLog.I("拍照模式 输入闸门 " + (_inputFreezeReady ? "已就绪" : "安装失败")
                + "（用时 " + (System.Environment.TickCount - t0) + " ms）");
        }

        private void Update()
        {
            if (Input.GetKeyDown(_toggleKey))
            {
                Toggle();
            }

            if (!_active)
            {
                return;
            }

            if (Input.GetKeyDown(_shotKey))
            {
                RequestShot();
            }

            if (Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.PageUp))
            {
                ShiftTime(-1);
            }

            if (Input.GetKeyDown(KeyCode.RightBracket) || Input.GetKeyDown(KeyCode.PageDown))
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
                const float padX = 14f;
                const float padY = 10f;
                string title = "MMXR 拍照模式";
                // 拍照键和退出键并排放标题右边：快门键原来埋在正文中间太不显眼
                string quit = MxHotkey.Describe(ToggleId) + " 退出拍照模式   ·   "
                    + MxHotkey.Describe(ShotId) + " 拍照";
                List<string> body = BodyLines();

                // 宽度按最长一行实量，不再写死 520：中文加粗、字库替换后不会右边截字
                float need = _line.CalcSize(new GUIContent(title)).x + 24f
                    + _line.CalcSize(new GUIContent(quit)).x;
                for (int i = 0; i < body.Count; i++)
                {
                    need = Mathf.Max(need, _line.CalcSize(new GUIContent(body[i])).x);
                }
                float boxW = Mathf.Clamp(need + padX * 2f, 440f, Screen.width - 32f);
                float boxH = padY + lineH + 8f + body.Count * step + padY;
                Rect rect = new Rect(16f, Screen.height - boxH - 16f, boxW, boxH);
                GUI.Box(rect, GUIContent.none, _box);

                float y = rect.y + padY;
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH), title, _title);
                GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH), quit, _quit);
                y += lineH + 8f;
                for (int i = 0; i < body.Count; i++)
                {
                    GUI.Label(new Rect(rect.x + padX, y, rect.width - padX * 2f, lineH), body[i], _line);
                    y += step;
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
                // 进拍照模式前先把输入闸门装上：之后战斗中那些直接读 Input 的点才不会动
                EnsureInputFreeze();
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

        /// <summary>档位 = 进入拍照那一刻的时刻 + 24 个整点，按时间顺序排成一圈。
        /// 除「进入时刻」那一格用存下来的原值，其余都调原版 TimeUtils.TimeSpecification。</summary>
        private readonly List<float> _timeSteps = new List<float>();
        private int _timeIndex;
        private double _enterClock;   // 进入时的钟点（秒，含 OFFSET，与 CurrentTime 同基准）

        private void BuildTimeSteps()
        {
            _timeSteps.Clear();
            _timeIndex = 0;
            var gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return;
            }
            float fullDay = gm.SecondsInFullDay;
            if (fullDay <= 1f)
            {
                return;
            }
            float hourSec = fullDay / 24f;
            _enterClock = gm.CurrentTime % fullDay;
            if (_enterClock < 0.0)
            {
                _enterClock += fullDay;
            }
            float entryHour = (float)(_enterClock / hourSec);

            _timeSteps.Add(entryHour);                       // 0 号：进入时刻（可以是 19:34 这种）
            int startHour = Mathf.Clamp((int)Math.Floor(entryHour), 0, 23);
            for (int i = 1; i <= 24; i++)
            {
                _timeSteps.Add((startHour + i) % 24);         // 之后 24 个整点，绕一圈回到 entry 前一小时
            }
            MxLog.I("拍照模式 时间档：进入 " + entryHour.ToString("0.00") + "h，共 " + _timeSteps.Count + " 档");
        }

        private void ShiftTime(int dir)
        {
            var gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                ShowNotice("改不了时间：GameManager 不在（还在标题页？）");
                return;
            }

            if (_timeSteps.Count == 0)
            {
                BuildTimeSteps();
            }
            if (_timeSteps.Count == 0)
            {
                ShowNotice("改不了时间：档位没建起来");
                return;
            }

            _timeIndex = (_timeIndex + dir + _timeSteps.Count) % _timeSteps.Count;
            float target = _timeSteps[_timeIndex];
            int dayBefore = gm.SurvivedDay;

            if (_timeIndex == 0)
            {
                // 回到进拍照那一刻：写回原值，免得 TimeSpecification 把它推到次日
                if (_hasEnterTime && gm.saveData != null)
                {
                    gm.saveData._currentTime = _enterCurrentTime;
                }
            }
            else
            {
                int hour = Mathf.Clamp(Mathf.RoundToInt(target), 0, 23);
                TimeUtils.TimeSpecification(hour, 0, 0);
            }

            MxLog.I("拍照模式 时间：" + (int)(target) + ":" + Mathf.RoundToInt((target - Mathf.Floor(target)) * 60f).ToString("00")
                + "（档 " + (_timeIndex + 1) + "/" + _timeSteps.Count + "），日 " + dayBefore + " → " + gm.SurvivedDay
                + "，现在 " + ClockText());
            // 不另弹提示：面板那一行本来就显示时刻和档位，再弹一次就是重复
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
            // 拍照中一律不画独立横幅：提示已经并进面板正文，这里只管「没进拍照」时的底部一行
            if (_active)
            {
                return;
            }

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
                string text = "拍照模式：" + _notice;
                float w = Mathf.Clamp(_line.CalcSize(new GUIContent(text)).x + 24f, 240f, Screen.width - 32f);
                float h = 40f;
                float y = _active ? Screen.height - PanelHeight() - 8f - h : Screen.height - h - 16f;
                Rect rect = new Rect(16f, y, w, h);
                GUI.Box(rect, GUIContent.none, _box);
                GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), text, _line);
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

            // 进拍照先存档一个时钟基线：退出时原样写回，拍照期间怎么调都不带出画面
            _hasEnterTime = false;
            GameManager gmBase = Singleton<GameManager>.Instance;
            if (gmBase != null && gmBase.saveData != null)
            {
                _enterCurrentTime = gmBase.saveData._currentTime;
                _enterSurvivedDay = gmBase.SurvivedDay;
                _hasEnterTime = true;
            }
            BuildTimeSteps();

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
                _selfParts.Clear();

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
                SetOwnVisible(true);
                _selfParts.Clear();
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

            // 把时钟写回进拍照那一刻：拍照期间调过的时间不带到外面
            if (_hasEnterTime)
            {
                try
                {
                    GameManager gmRestore = Singleton<GameManager>.Instance;
                    if (gmRestore != null && gmRestore.saveData != null)
                    {
                        int before = gmRestore.SurvivedDay;
                        string clockBefore = ClockText();
                        gmRestore.saveData._currentTime = _enterCurrentTime;
                        MxLog.I("拍照模式 退出：时钟还原 " + clockBefore + "（日 " + before
                            + "）→ 日 " + gmRestore.SurvivedDay + " " + ClockText());
                    }
                }
                catch (Exception ex)
                {
                    MxLog.E("拍照模式：时钟还原失败：" + ex.GetType().Name + ": " + ex.Message);
                }
                _hasEnterTime = false;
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

        /// <summary>
        /// 藏/显「己方」，一次是整队：全队人 + 全队车。
        ///
        /// 不做「只藏车、留人」的细分：存档里队友可以在车顶站着，那种状态下 HumanEntity.IsRiding
        /// 仍是 false（人没坐在座位上，是站在车的碰撞体上），任何按「是否乘车」判断的分法都会把人留在半空。
        /// 所以这里只有两级：全藏、全显。
        ///
        /// 只切 Renderer 有个副作用：车灯投影也在 Renderer 上，所以 Light 一起关；
        /// 另外部件本来就有禁用状态（损坏件、收起的天线之类），必须逐项记住原状，
        /// 退出时按原值还原，不能一律设回 true。
        /// </summary>
        private void ToggleSelf()
        {
            if (_selfHidden)
            {
                SetOwnVisible(true);
                _selfHidden = false;
                MxLog.I("拍照模式 H：显示己方（人 " + _selfPeople + " · 车 " + _selfCars + "）");
                return;
            }

            CollectOwn();
            SetOwnVisible(false);
            _selfHidden = true;

            MxLog.I("拍照模式 H：隐藏己方 人 " + _selfPeople + " · 车 " + _selfCars
                + " · 跟随目标 " + _selfFollower + "，Renderer+Light " + _selfParts.Count);
        }

        /// <summary>一个被临时关掉的渲染件：Renderer 和 Light 二选一，Enabled 是关之前的状态。</summary>
        private sealed class OwnPart
        {
            public Renderer Renderer;
            public Light Light;
            public bool Enabled;
        }

        private void CollectOwn()
        {
            _selfParts.Clear();
            _selfPeople = 0;
            _selfCars = 0;

            List<Transform> people = new List<Transform>();
            List<Transform> cars = new List<Transform>();
            HashSet<int> seen = new HashSet<int>();

            GameManager gm = Singleton<GameManager>.Instance;
            if (gm != null)
            {
                // 队伍成员：人一个根，车一个根（正在坐的优先，没有就取名下最近那辆）。
                // 站在车顶上的人 IsRiding 是 false，但人就在 people 里，所以照样被藏——这正是要的效果。
                IReadOnlyList<HumanEntity> members = gm.GetAllPartyMembers(includeDog: true);
                for (int i = 0; i < members.Count; i++)
                {
                    HumanEntity m = members[i];
                    if (m == null)
                    {
                        continue;
                    }

                    AddRoot(people, seen, HumanRoot(gm, m));

                    VehicleEntity own = m.IsRiding ? m.GetVehicle() : null;
                    if (own == null)
                    {
                        own = m.GetLastVehicle();
                    }
                    if (own != null)
                    {
                        AddRoot(cars, seen, VehicleRoot(gm, own));
                    }
                }
            }

            // 相机跟随目标（步行时是角色，乘车时是车）；上面没覆盖到就补一个，别漏主体
            _selfFollower = 0;
            if (_following != null && !seen.Contains(_following.GetInstanceID()))
            {
                AddRoot(cars, seen, _following);
                _selfFollower = 1;
            }

            _selfPeople = people.Count;
            _selfCars = cars.Count;

            HashSet<int> seenParts = new HashSet<int>();
            Flatten(people, seenParts);
            Flatten(cars, seenParts);
        }

        private static void AddRoot(List<Transform> list, HashSet<int> seen, Transform t)
        {
            if (t == null)
            {
                return;
            }
            if (seen.Add(t.GetInstanceID()))
            {
                list.Add(t);
            }
        }

        private static Transform HumanRoot(GameManager gm, HumanEntity e)
        {
            try
            {
                HumanBrain b = gm.FindHumanGameObject(e);
                return b != null ? b.transform : null;
            }
            catch (Exception)
            {
                // 字典里没这个实体（还没实例化、或不是 PC/NPC 字典里的），跳过即可
                return null;
            }
        }

        private static Transform VehicleRoot(GameManager gm, VehicleEntity v)
        {
            if (v == null)
            {
                return null;
            }
            try
            {
                VehicleBrain b = gm.FindVehicleGameObject(v);
                return b != null ? b.transform : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>展开整棵子树的 Renderer 与 Light，按 InstanceID 去重（车和乘客可能互相是父级）。</summary>
        private void Flatten(List<Transform> roots, HashSet<int> seenParts)
        {
            for (int i = 0; i < roots.Count; i++)
            {
                Transform t = roots[i];
                if (t == null)
                {
                    continue;
                }

                Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
                for (int k = 0; k < renderers.Length; k++)
                {
                    Renderer r = renderers[k];
                    if (r != null && seenParts.Add(r.GetInstanceID()))
                    {
                        _selfParts.Add(new OwnPart { Renderer = r, Enabled = r.enabled });
                    }
                }

                Light[] lights = t.GetComponentsInChildren<Light>(true);
                for (int k = 0; k < lights.Length; k++)
                {
                    Light l = lights[k];
                    if (l != null && seenParts.Add(l.GetInstanceID()))
                    {
                        _selfParts.Add(new OwnPart { Light = l, Enabled = l.enabled });
                    }
                }
            }
        }

        /// <summary>visible=true 时按记录的原状还原，false 时全部关掉。</summary>
        private void SetOwnVisible(bool visible)
        {
            for (int i = 0; i < _selfParts.Count; i++)
            {
                OwnPart p = _selfParts[i];
                if (p == null)
                {
                    continue;
                }
                if (p.Renderer != null)
                {
                    p.Renderer.enabled = visible ? p.Enabled : false;
                }
                else if (p.Light != null)
                {
                    p.Light.enabled = visible ? p.Enabled : false;
                }
            }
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

            // 等渲染期间用户可能已经 F5 退出；这时不要再用已恢复的相机拍一张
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

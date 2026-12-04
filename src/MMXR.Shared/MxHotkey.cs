using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// 全插件共用的快捷键登记处。
    ///
    /// 各插件在 Awake 里 Register(插件名, 动作id, 显示名, 默认键)，拿到实际分配的键；
    /// 运行时只问 Pressed(动作id)，不再各自去读 Input。
    ///
    /// 键位真正的归属是 BepInEx 的配置文件：插件 Awake 最前面把自己的 Config 递进来（UseConfig），
    /// 登记时就在该插件自己的 BepInEx\config\mmxr.xxxx.cfg 里开一个 [快捷键] 段，
    /// 每项是 BepInEx 原生的 KeyboardShortcut（可写 "F11"、"LeftControl + F2"）。
    /// 用户改 cfg 就等于改键，下次启动生效；代码里的默认键只在配置项还不存在时用来填初值。
    ///
    /// 另外挂一个常驻宿主（MxHotkeyHost），负责每帧轮询按键，并在左上角用 IMGUI 画「快捷键」速查表。
    /// </summary>
    public static class MxHotkey
    {
        private const string LogViewPlugin = "MMXR 快捷键";
        private const string OverlayId = "center.panel";

        private static readonly List<MxHotkeyEntry> _entries = new List<MxHotkeyEntry>();
        private static MxHotkeyHost _host;

        // F1 面板里额外挂的区块（原版按键图之类）：面板只负责给位置，内容由插件自己画
        private static readonly List<IMxPanelBlock> _blocks = new List<IMxPanelBlock>();

        internal static List<IMxPanelBlock> PanelBlocks
        {
            get { return _blocks; }
        }

        /// <summary>F1 面板当前是否展开：挂在面板上的区块只在这时候维护内容（收起时不做任何查询）。</summary>
        public static bool PanelOpen { get; internal set; }

        /// <summary>往 F1 面板里挂一段内容，按 Order 从小到大从上往下排。</summary>
        public static void AddPanelBlock(IMxPanelBlock block)
        {
            if (block == null || _blocks.Contains(block))
            {
                return;
            }
            _blocks.Add(block);
            _blocks.Sort((a, b) => a.Order.CompareTo(b.Order));
            _version++;
        }

        // 每个插件自己的 BepInEx Config：键位存在它自己的 cfg 里，卸载该插件时配置跟着走
        private static readonly Dictionary<string, ConfigFile> _cfgs = new Dictionary<string, ConfigFile>();
        private const string KeySection = "快捷键";

        /// <summary>
        /// 插件在 Awake 最前面调一次，把自己的 Config 交给快捷键表。之后 Register 的默认键
        /// 只会写进「配置里还没有这一项」的场合，已有值一律以 cfg 为准。
        /// </summary>
        public static void UseConfig(string plugin, ConfigFile config)
        {
            if (string.IsNullOrEmpty(plugin) || config == null)
            {
                return;
            }
            _cfgs[Clip(plugin, MaxPlugin, "插件名", plugin)] = config;
        }

        private static ConfigFile ConfigOf(string plugin)
        {
            ConfigFile cfg;
            if (_cfgs.TryGetValue(plugin, out cfg) && cfg != null)
            {
                return cfg;
            }
            // 面板自己（宿主）没有插件实例，用共享的 mmxr.hotkeys.cfg：F1 也能改，不必改代码
            if (plugin == LogViewPlugin)
            {
                try
                {
                    cfg = new ConfigFile(Path.Combine(Paths.ConfigPath, "mmxr.hotkeys.cfg"), true);
                }
                catch (Exception ex)
                {
                    MxLog.W("快捷键配置无法创建：" + ex.Message);
                    return null;
                }
                _cfgs[plugin] = cfg;
                return cfg;
            }
            return null;
        }

        /// <summary>读（或用默认键建）这一项的 KeyboardShortcut 配置项。</summary>
        private static ConfigEntry<KeyboardShortcut> BindKeyEntry(MxHotkeyEntry e, KeyCode wanted, bool ctrl)
        {
            ConfigFile cfg = ConfigOf(e.Plugin);
            if (cfg == null)
            {
                return null;
            }
            try
            {
                ConfigEntry<KeyboardShortcut> entry;
                if (cfg.TryGetEntry(KeySection, e.Id, out entry))
                {
                    return entry;
                }
                KeyboardShortcut def = ctrl
                    ? new KeyboardShortcut(wanted, KeyCode.LeftControl)
                    : new KeyboardShortcut(wanted);
                string desc = e.Label + (string.IsNullOrEmpty(e.Hint) ? "" : "　" + e.Hint);
                return cfg.Bind(KeySection, e.Id, def, desc);
            }
            catch (Exception ex)
            {
                MxLog.W("快捷键配置读写失败 " + e.Plugin + " · " + e.Label + "：" + ex.Message);
                return null;
            }
        }

        private static bool HasMod(KeyboardShortcut ks, KeyCode want)
        {
            foreach (KeyCode m in ks.Modifiers)
            {
                if (m == want)
                {
                    return true;
                }
            }
            return false;
        }

        // 登记内容或显示状态的版本号：面板据此判断要不要重建布局，内容没变就不重算
        private static int _version;
        internal static int Version { get { return _version; } }

        // 注册字符串的字数上限：面板是单列，任何一段超长都会把整块拉成全屏宽，
        // 所以统一在登记入口截断并留一行警告，插件写超长只影响自己那一行，不改面板形状。
        internal const int MaxPlugin = 16;   // 插件名（组标题）
        internal const int MaxId = 40;       // 动作 id（唯一键）
        internal const int MaxLabel = 24;    // 动作显示名
        internal const int MaxHint = 60;     // 用途/hint 一句话
        internal const int MaxState = 8;     // 多态每档名
        internal const int MaxStates = 8;    // 多态档数

        /// <summary>按字数上限截断；超长时记一条警告，告知是谁、哪一项、原长多少。</summary>
        internal static string Clip(string value, int max, string what, string plugin)
        {
            if (value == null || value.Length <= max)
            {
                return value;
            }
            MxLog.W("注册字符串超长已截断：" + plugin + " · " + what + " " + value.Length + " → " + max
                + " 字（" + value + "）");
            return value.Substring(0, max);
        }

        /// <summary>登记一个快捷键，返回最终分配到的键（可能因为冲突和默认值不同）。</summary>
        public static KeyCode Register(string plugin, string id, string label, KeyCode defaultKey, bool ctrl = false, string hint = null, int order = 0)
        {
            // 快捷键登记失败绝不能拖垮调用它的插件 Awake（补丁挂不上比没键位严重得多）
            try
            {
                return RegisterCore(plugin, id, label, defaultKey, ctrl, hint, null, order);
            }
            catch (Exception ex)
            {
                MxLog.E("快捷键登记失败 " + plugin + " · " + label + "：" + ex.Message);
                return defaultKey;
            }
        }

        /// <summary>
        /// 登记一个多态动作：按一次往下走一档，循环回第一档。
        /// states 是各档显示名（例如 不显示 / 仅距离 / 全部），面板据此显示 [档位名] 并按是否第 0 档上色。
        /// </summary>
        public static KeyCode RegisterCycle(string plugin, string id, string label, string[] states, KeyCode defaultKey, bool ctrl = false, string hint = null, int order = 0)
        {
            try
            {
                if (states == null || states.Length < 2)
                {
                    // 少于两档没有意义，退回普通一键动作
                    return RegisterCore(plugin, id, label, defaultKey, ctrl, hint, null, order);
                }
                return RegisterCore(plugin, id, label, defaultKey, ctrl, hint, states, order);
            }
            catch (Exception ex)
            {
                MxLog.E("快捷键登记失败 " + plugin + " · " + label + "：" + ex.Message);
                return defaultKey;
            }
        }

        /// <summary>
        /// 声明本插件是「被动生效」：启动即常驻工作，不给用户按键，也不占任何键位。
        /// 只是让一览能列出它、说明它在跑；Pressed 对它永远返回 false。
        /// </summary>
        public static void RegisterPassive(string plugin, string id, string label, string hint = null)
        {
            try
            {
                plugin = Clip(plugin, MaxPlugin, "插件名", plugin);
                id = Clip(id, MaxId, "动作 id", plugin);
                label = Clip(label, MaxLabel, "动作名", plugin);
                hint = Clip(hint, MaxHint, "用途", plugin);
                EnsureHost();
                if (plugin != LogViewPlugin || id != OverlayId)
                {
                    RegisterOverlay();
                }
                MxHotkeyEntry e = Find(plugin, id);
                if (e == null)
                {
                    WarnIfIdTaken(plugin, id);
                    e = new MxHotkeyEntry { Plugin = plugin, Id = id };
                    _entries.Add(e);
                }
                e.Label = label;
                e.Hint = hint;
                e.Passive = true;
                e.Key = KeyCode.None;
                e.Ctrl = false;
                e.Shift = false;
                e.Alt = false;
                _version++;
                MxLog.I("被动生效 " + plugin + " · " + label + "（不占键位）");
            }
            catch (Exception ex)
            {
                MxLog.E("被动声明失败 " + plugin + " · " + label + "：" + ex.Message);
            }
        }

        private static KeyCode RegisterCore(string plugin, string id, string label, KeyCode defaultKey, bool ctrl, string hint, string[] states, int order)
        {
            plugin = Clip(plugin, MaxPlugin, "插件名", plugin);
            id = Clip(id, MaxId, "动作 id", plugin);
            label = Clip(label, MaxLabel, "动作名", plugin);
            hint = Clip(hint, MaxHint, "用途", plugin);
            if (states != null)
            {
                if (states.Length > MaxStates)
                {
                    MxLog.W("多态档数超上限已截断：" + plugin + " · " + label + " " + states.Length + " → " + MaxStates + " 档");
                    string[] cut = new string[MaxStates];
                    Array.Copy(states, cut, MaxStates);
                    states = cut;
                }
                for (int i = 0; i < states.Length; i++)
                {
                    states[i] = Clip(states[i], MaxState, "档位名", plugin);
                }
            }

            EnsureHost();

            // 面板自己也要占一个键，先登记，免得被别人抢走
            if (plugin != LogViewPlugin || id != OverlayId)
            {
                RegisterOverlay();
            }

            WarnIfIdTaken(plugin, id);
            MxHotkeyEntry e = Find(plugin, id);
            if (e == null)
            {
                e = new MxHotkeyEntry
                {
                    Plugin = plugin,
                    Id = id,
                    Label = label,
                    Hint = hint,
                    States = states,
                    HasState = states != null,
                    Order = order
                };
                _entries.Add(e);
            }
            else
            {
                e.Label = label;
                e.Hint = hint;
                e.States = states;
                if (states != null)
                {
                    e.HasState = true;
                    e.StateIndex = Mathf.Clamp(e.StateIndex, 0, states.Length - 1);
                }
            }
            AssignFree(e, defaultKey, ctrl);
            _version++;
            MxLog.I("快捷键 " + plugin + " · " + label + " = " + Describe(e)
                + (states == null ? "" : "（" + states.Length + " 档：" + string.Join(" / ", states) + "）"));
            return e.Key;
        }

        /// <summary>这一帧该动作是否被按到（读一次即清）。</summary>
        public static bool Pressed(string id)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            if (e == null || !e.Fired)
            {
                return false;
            }
            e.Fired = false;
            return true;
        }

        /// <summary>登记/更新一个开关型动作的当前状态，供面板上色（绿=开、灰=关）。</summary>
        public static void SetState(string id, bool on)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            if (e == null)
            {
                return;
            }
            e.HasState = true;
            e.State = on;
            _version++;
        }

        /// <summary>
        /// 临时压掉左上角快捷键面板（拍照模式、日志回看等需要独占画面时用）。
        /// 只影响面板显示，不改变任何插件的键位分配、也不停轮询；退出时传 false 即可恢复。
        /// </summary>
        public static void SuppressPanel(bool suppress)
        {
            SuppressPanel("?", suppress);
        }

        private static readonly HashSet<string> _suppressors = new HashSet<string>();

        /// <summary>
        /// 同上，带占用者标记：几个插件可能同时要求让位（拍照、日志、按键提示），
        /// 用集合记谁在占，最后一个放开才真正恢复，免得互相顶掉。
        /// </summary>
        public static void SuppressPanel(string owner, bool suppress)
        {
            if (suppress)
            {
                _suppressors.Add(owner);
            }
            else
            {
                _suppressors.Remove(owner);
            }
            PanelSuppressed = _suppressors.Count > 0;
            // 只收面板显示，不改 F1 的开合状态：让位结束后面板自己回来，用户不用再按一次 F1。
            // 面板是每帧重画的 IMGUI，这里只立旗，OnGUI 里按旗跳过即可，没有需要额外隐藏的对象。
        }

        internal static bool PanelSuppressed { get; private set; }

        /// <summary>
        /// 彻底停掉所有插件键的轮询（拍照模式用：画面与输入都归它，别的插件键一律不响应）。
        /// 与 SuppressPanel 分开，因为日志回看要压掉面板但必须还能用 F6 关掉自己。
        /// </summary>
        public static void FreezeKeys(bool frozen)
        {
            KeysFrozen = frozen;
        }

        internal static bool KeysFrozen { get; private set; }

        /// <summary>把某个动作标成「不受 F1 开关限制」，介入层用（F1 收起时也能直接按）。</summary>
        public static void SetAlways(string id, bool always)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            if (e != null)
            {
                e.Always = always;
            }
        }

        /// <summary>登记/更新一个多态动作的当前档位，供面板显示 [档位名]。</summary>
        public static void SetState(string id, int index)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            if (e == null || e.States == null)
            {
                return;
            }
            e.HasState = true;
            e.StateIndex = Mathf.Clamp(index, 0, e.States.Length - 1);
            _version++;
        }

        /// <summary>取多态动作当前档位；不是多态动作返回 -1。</summary>
        public static int StateIndex(string id)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            return e == null || e.States == null ? -1 : e.StateIndex;
        }

        /// <summary>多态动作往下走一档（到末尾回到 0），返回新档位；不是多态动作返回 -1。</summary>
        public static int Cycle(string id)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            if (e == null || e.States == null || e.States.Length == 0)
            {
                return -1;
            }
            e.HasState = true;
            e.StateIndex = (e.StateIndex + 1) % e.States.Length;
            _version++;
            return e.StateIndex;
        }

        /// <summary>
        /// F1 面板的统一字号：页面上所有文字（标题、分组名、状态、键面功能名、提示行、键表、脚注）
        /// 都取这一个值，不再各写一套。键帽上的键名不在此列，它随键帽缩放。
        /// </summary>
        public static int PanelFont
        {
            get { return MxTheme.FontSize; }
        }

        /// <summary>面板里组名的金色，外挂区块的组名也用它，整页组名才是一套。</summary>
        public static Color GroupInk
        {
            get { return MxTheme.Group; }
        }

        /// <summary>取某个动作当前键位的文本，供别的 UI 引用，避免把键名写死。</summary>
        public static string Describe(string id)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            return e == null ? "?" : Describe(e);
        }

        /// <summary>
        /// 多态动作当前档位名（「全部」「仅距离」这种）；不是多态动作或没登记过状态就回 null。
        /// 面板与底部键位条共用这一处取值，免得两边各写一套档位表。
        /// </summary>
        public static string StateName(string id)
        {
            MxHotkeyEntry e = _entries.Find(x => x.Id == id);
            if (e == null || e.States == null || e.States.Length == 0 || !e.HasState)
            {
                return null;
            }
            return e.States[Mathf.Clamp(e.StateIndex, 0, e.States.Length - 1)];
        }

        internal static string Describe(MxHotkeyEntry e)
        {
            string s = e.Key.ToString();
            if (e.Ctrl)
            {
                s = "Ctrl+" + s;
            }
            if (e.Shift)
            {
                s = "Shift+" + s;
            }
            if (e.Alt)
            {
                s = "Alt+" + s;
            }
            return s;
        }

        internal static string KeyText(MxHotkeyEntry e)
        {
            return e.Passive ? "—" : Describe(e);
        }

        internal static List<MxHotkeyEntry> Entries()
        {
            return _entries;
        }

        private static void RegisterOverlay()
        {
            if (Find(LogViewPlugin, OverlayId) != null)
            {
                return;
            }
            MxHotkeyEntry e = new MxHotkeyEntry
            {
                Plugin = LogViewPlugin,
                Id = OverlayId,
                Label = Clip("快捷键面板", MaxLabel, "动作名", LogViewPlugin),
                Hint = Clip("左上角常驻；按一次收起，再按一次展开", MaxHint, "用途", LogViewPlugin)
            };
            _entries.Add(e);
            // 它是最底层依赖，先占 F1：别的插件想要 F1 只能在后面抢
            AssignFree(e, KeyCode.F1, false);
        }

        private static MxHotkeyEntry Find(string plugin, string id)
        {
            return _entries.Find(x => x.Plugin == plugin && x.Id == id);
        }

        /// <summary>
        /// id 是运行时查找键：Pressed / SetState / Describe 只按 id 查表，不认插件。
        /// 所以两个插件用了同一个 id，状态会互相覆盖，必须在登记时就喊出来。
        /// </summary>
        private static void WarnIfIdTaken(string plugin, string id)
        {
            MxHotkeyEntry other = _entries.Find(x => x.Id == id && x.Plugin != plugin);
            if (other != null)
            {
                MxLog.W("快捷键 id 冲突：" + id + " 已被「" + other.Plugin + "」占用，「" + plugin + "」再用会让状态互相覆盖");
            }
        }

        private static void AssignFree(MxHotkeyEntry e, KeyCode wanted, bool ctrl)
        {
            // 配置优先：cfg 里写的是用户的意思，只要它不撞上别的动作就照用
            ConfigEntry<KeyboardShortcut> ce = BindKeyEntry(e, wanted, ctrl);
            if (ce != null)
            {
                KeyboardShortcut ks = ce.Value;
                KeyCode mk = ks.MainKey;
                bool mc = HasMod(ks, KeyCode.LeftControl) || HasMod(ks, KeyCode.RightControl);
                bool ms = HasMod(ks, KeyCode.LeftShift) || HasMod(ks, KeyCode.RightShift);
                bool ma = HasMod(ks, KeyCode.LeftAlt) || HasMod(ks, KeyCode.RightAlt);
                if (mk == KeyCode.None)
                {
                    // 用户把这一项清空了：让这个动作没有键，但插件本身照常工作
                    e.Key = KeyCode.None;
                    e.Ctrl = false;
                    e.Shift = false;
                    e.Alt = false;
                    MxLog.I("快捷键未绑定（cfg 里为空）" + e.Plugin + " · " + e.Label);
                    return;
                }
                if (!IsTaken(mk, mc, ms, ma, e))
                {
                    e.Key = mk;
                    e.Ctrl = mc;
                    e.Shift = ms;
                    e.Alt = ma;
                    return;
                }
                MxLog.W("配置的键与别的动作撞了：" + e.Plugin + " · " + e.Label + " 用 "
                    + DescribeToken(mk, mc) + "，本次先改派；要保留请在 BepInEx\\config 里改那一项");
            }

            if (!IsTaken(wanted, ctrl, false, false, e))
            {
                e.Key = wanted;
                e.Ctrl = ctrl;
                e.Shift = false;
                e.Alt = false;
                return;
            }

            KeyCode[] bare =
            {
                KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5, KeyCode.F6,
                KeyCode.F7, KeyCode.F8, KeyCode.F9, KeyCode.F10, KeyCode.F11, KeyCode.F12
            };
            for (int i = 0; i < bare.Length; i++)
            {
                if (!IsTaken(bare[i], false, false, false, e))
                {
                    e.Key = bare[i];
                    e.Ctrl = false;
                    e.Shift = false;
                    e.Alt = false;
                    MxLog.W("快捷键冲突：" + e.Plugin + " · " + e.Label + " 的 " + DescribeToken(wanted, ctrl) + " 已被占用，改派 " + Describe(e));
                    SyncConfig(e, wanted, ctrl);
                    return;
                }
            }
            for (int i = 0; i < bare.Length; i++)
            {
                if (!IsTaken(bare[i], true, false, false, e))
                {
                    e.Key = bare[i];
                    e.Ctrl = true;
                    e.Shift = false;
                    e.Alt = false;
                    MxLog.W("快捷键冲突：" + e.Plugin + " · " + e.Label + " 的 " + DescribeToken(wanted, ctrl) + " 已被占用，改派 " + Describe(e));
                    SyncConfig(e, wanted, ctrl);
                    return;
                }
            }
            for (int i = 0; i < bare.Length; i++)
            {
                if (!IsTaken(bare[i], false, true, false, e))
                {
                    e.Key = bare[i];
                    e.Ctrl = false;
                    e.Shift = true;
                    e.Alt = false;
                    MxLog.W("快捷键冲突：" + e.Plugin + " · " + e.Label + " 的 " + DescribeToken(wanted, ctrl) + " 已被占用，改派 " + Describe(e));
                    SyncConfig(e, wanted, ctrl);
                    return;
                }
            }
            // 兜底：全占满就退回想要的键，并明确报出来
            e.Key = wanted;
            e.Ctrl = ctrl;
            e.Shift = false;
            e.Alt = false;
            MxLog.E("快捷键无可用键位：" + e.Plugin + " · " + e.Label + " 暂时与别人共用 " + Describe(e));
        }

        /// <summary>
        /// 冲突改派之后把实际生效的键写回 cfg，让配置文件和面板说的是一回事；
        /// 只在该项仍是代码里的默认值时才写，用户自己改过的值一律不覆盖。
        /// </summary>
        private static void SyncConfig(MxHotkeyEntry e, KeyCode defaultKey, bool defaultCtrl)
        {
            ConfigFile cfg = ConfigOf(e.Plugin);
            if (cfg == null)
            {
                return;
            }
            ConfigEntry<KeyboardShortcut> ce;
            if (!cfg.TryGetEntry(KeySection, e.Id, out ce))
            {
                return;
            }
            bool isDefaultMod = !HasMod(ce.Value, KeyCode.LeftControl) && !HasMod(ce.Value, KeyCode.RightControl)
                && !HasMod(ce.Value, KeyCode.LeftShift) && !HasMod(ce.Value, KeyCode.RightShift)
                && !HasMod(ce.Value, KeyCode.LeftAlt) && !HasMod(ce.Value, KeyCode.RightAlt);
            if (ce.Value.MainKey != defaultKey || isDefaultMod != !defaultCtrl)
            {
                return;
            }
            System.Collections.Generic.List<KeyCode> mods = new System.Collections.Generic.List<KeyCode>();
            if (e.Ctrl)
            {
                mods.Add(KeyCode.LeftControl);
            }
            if (e.Shift)
            {
                mods.Add(KeyCode.LeftShift);
            }
            if (e.Alt)
            {
                mods.Add(KeyCode.LeftAlt);
            }
            try
            {
                ce.Value = mods.Count == 0
                    ? new KeyboardShortcut(e.Key)
                    : new KeyboardShortcut(e.Key, mods.ToArray());
                cfg.Save();
            }
            catch (Exception ex)
            {
                MxLog.W("快捷键改派后写回配置失败：" + ex.Message);
            }
        }

        private static string DescribeToken(KeyCode k, bool ctrl)
        {
            return (ctrl ? "Ctrl+" : "") + k;
        }

        private static bool IsTaken(KeyCode k, bool ctrl, bool shift, bool alt, MxHotkeyEntry self)
        {
            if (k == KeyCode.None)
            {
                return false;
            }
            for (int i = 0; i < _entries.Count; i++)
            {
                MxHotkeyEntry o = _entries[i];
                if (o == self || o.Key != k || o.Ctrl != ctrl || o.Shift != shift || o.Alt != alt)
                {
                    continue;
                }
                // 只登记了键但还没分配（Key==None）不算占用
                if (o.Key != KeyCode.None)
                {
                    return true;
                }
            }
            return false;
        }

        private static void EnsureHost()
        {
            if (_host != null)
            {
                return;
            }
            try
            {
                GameObject go = new GameObject("MMXR Hotkey Host");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _host = go.AddComponent<MxHotkeyHost>();
                MxLog.I("快捷键表 已挂载：键位写在各自的 BepInEx\\config\\mmxr.*.cfg 里");
            }
            catch (Exception ex)
            {
                MxLog.E("快捷键表 挂载失败：" + ex.Message);
            }
        }
    }
}

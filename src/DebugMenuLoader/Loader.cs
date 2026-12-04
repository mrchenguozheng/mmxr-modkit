using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

namespace MMXR.DebugMenu
{
    /// <summary>
    /// 调试菜单是 Addressables 独立场景（key "DebugMenu"）。场景根 "[DebugMenu]/DebugMenu/MenuContent" 下
    /// 平铺着 18 个 <c>DebugXxxMenu</c> 面板，全部 inactive，每个都靠自己的 <c>Open()</c> 点亮第一层子节点。
    /// 这里按名字切换任意一个面板，入口是静态 <see cref="Toggle(string)"/>，由 AgentBridge 的
    /// <c>debugmenu &lt;面板名&gt;</c> 反射调用；0.10.0 起不绑任何游戏内热键，开关一律从游戏外发命令。
    /// </summary>
    [BepInPlugin("mmxr.debugmenu", "DEV_DebugMenuLoader", "0.11.1")]
    public class Loader : BaseUnityPlugin
    {
        private const string SceneKey = "DebugMenu";
        private const string IndexPanel = "#index";

        public static Loader Instance { get; private set; }

        private ManualLogSource _log;
        private bool _masterReady;
        private bool _busy;
        private float _busyAt;
        private bool _dumped;
        private bool _preloadAsked;
        private string _current;
        private int _lastTabIndex = -1;

        private void Awake()
        {
            Instance = this;
            _log = Logger;
            StartCoroutine(WaitMaster());
        }

        /// <summary>给 AgentBridge 用：name 为空取 SystemMenu，否则切到该面板；同名再调一次就是关闭。</summary>
        public static string Toggle(string name)
        {
            var inst = Instance;
            if (inst == null) { return "debugmenu: loader 没加载"; }
            if (!inst._masterReady) { return "debugmenu: master 还没就绪"; }
            if (inst._busy) { return "debugmenu: 正忙"; }

            var requested = string.IsNullOrEmpty(name) ? null : name.Trim();
            if (requested == "?") { return ListPanels(); }

            // ESC / B 键关面板是游戏自己动手，插件收不到通知，所以状态一律以实际可见性为准
            var open = VisiblePanel();
            var indexOpen = IndexVisible();

            if (requested == null)
            {
                if (indexOpen || open != null)
                {
                    inst.StartCoroutine(inst.CloseNow());
                    return "debugmenu: closing " + (indexOpen ? "index" : open.name);
                }
                inst.StartCoroutine(inst.Show("SystemMenu"));
                return "debugmenu: opening SystemMenu";
            }

            if (IsIndexAlias(requested))
            {
                if (indexOpen)
                {
                    inst.StartCoroutine(inst.CloseNow());
                    return "debugmenu: closing index";
                }
                if (!InGame()) { return "debugmenu: 不在游戏场景（" + Scenes.Now() + "）"; }
                inst.StartCoroutine(inst.ShowIndex());
                return "debugmenu: opening index";
            }

            // 序号（1 起，顺序同 debugpanels）也能指定面板
            int number;
            if (int.TryParse(requested, out number)) { requested = PanelNameByNumber(number) ?? requested; }

            if (indexOpen)
            {
                inst.StartCoroutine(inst.CloseIndexThen(requested));
                return "debugmenu: opening " + requested;
            }

            if (open != null && SamePanel(open.name, requested))
            {
                inst.StartCoroutine(inst.CloseNow());
                return "debugmenu: closing " + requested;
            }

            if (!InGame()) { return "debugmenu: 不在游戏场景（" + Scenes.Now() + "）"; }

            inst.StartCoroutine(inst.Show(requested));
            return "debugmenu: opening " + requested;
        }

        private static bool IsIndexAlias(string name)
        {
            return name == IndexPanel
                || name == "#"
                || string.Equals(name, "index", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>1 起的序号，和 debugpanels 里的顺序一致。</summary>
        private static string PanelNameByNumber(int number)
        {
            var content = MenuContent();
            if (content != null && number >= 1 && number <= content.childCount) { return content.GetChild(number - 1).name; }

            var hosts = Hosts();
            if (number >= 1 && number <= hosts.Count) { return hosts[number - 1].gameObject.name; }
            return null;
        }

        /// <summary>调试总索引（MenuHeader 的 19 个 tab）是否在屏幕上。</summary>
        private static bool IndexVisible()
        {
            var header = MenuHeader();
            return header != null && header.gameObject.activeInHierarchy;
        }

        private static Transform MenuHeader()
        {
            var content = MenuContent();
            if (content != null && content.parent != null)
            {
                var h = content.parent.Find("MenuHeader");
                if (h != null) { return h; }
            }

            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Transform)))
            {
                var t = o as Transform;
                if (t != null && t.name == "MenuHeader" && InDebugTree(t)) { return t; }
            }
            return null;
        }

        /// <summary>[DebugMenu]/DebugMenu 上的 MenuController —— 画 19 项目录页的那个。</summary>
        private static MonoBehaviour DebugMenuController()
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)))
            {
                var mb = o as MonoBehaviour;
                if (mb == null || mb.GetType().Name != "MenuController") { continue; }
                if (!InDebugTree(mb.transform)) { continue; }
                return mb;
            }
            return null;
        }

        /// <summary>当前真正在屏幕上的那个面板；游戏自己关掉时这里就变 null。</summary>
        private static Transform VisiblePanel()
        {
            var content = MenuContent();
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++)
                {
                    var c = content.GetChild(i);
                    if (IsVisible(c)) { return c; }
                }
                return null;
            }

            foreach (var mb in Hosts())
            {
                if (IsVisible(mb.transform)) { return mb.transform; }
            }
            return null;
        }

        /// <summary>给 AgentBridge 用：结构 dump —— 19 个 tab、各自 OnOpen 绑了谁、MenuTabGroup 的键与索引。</summary>
        public static string TabInfo()
        {
            var header = MenuHeader();
            if (header == null) { return "tabs: MenuHeader 没找到"; }

            var sb = new StringBuilder("tabs: ").Append(header.childCount).AppendLine();

            MonoBehaviour group = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)))
            {
                var mb = o as MonoBehaviour;
                if (mb != null && mb.GetType().Name == "MenuTabGroup" && InDebugTree(mb.transform)) { group = mb; break; }
            }

            if (group != null)
            {
                sb.AppendLine("group prev=" + StrField(group, "_prevTabKey") + " next=" + StrField(group, "_nextTabKey")
                    + " index=" + StrField(group, "_currentIndex") + " members=" + StrField(group, "_members"));
            }
            else
            {
                sb.AppendLine("group: MenuTabGroup 没找到");
            }

            for (int i = 0; i < header.childCount; i++)
            {
                var t = header.GetChild(i);
                var tab = FindBehaviour(t, "MenuTab");
                sb.Append(' ').Append(i + 1).Append('=').Append(t.name)
                  .Append(" active=").Append(t.gameObject.activeSelf)
                  .Append(" open=").Append(tab == null ? "no-tab" : DescribeEvent(ReadField(tab, "_onOpen")));
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>给 AgentBridge 用：切索引 tab。参数是 1 起的序号，或 next / prev。</summary>
        public static string Tab(string arg)
        {
            var inst = Instance;
            if (inst == null) { return "debugtab: loader 没加载"; }
            if (!inst._masterReady) { return "debugtab: master 还没就绪"; }
            if (inst._busy) { return "debugtab: 正忙"; }
            if (!InGame()) { return "debugtab: 不在游戏场景（" + Scenes.Now() + "）"; }

            var group = TabGroup();
            if (group == null)
            {
                int first;
                if (!int.TryParse((arg ?? "").Trim(), out first)) { first = 1; }
                inst.StartCoroutine(inst.ShowIndexThenTab(first - 1));
                return "debugtab: DebugMenu 场景还没加载，先加载再切到 tab " + first;
            }

            var members = ReadField(group, "_members") as System.Collections.IList;
            if (members == null || members.Count == 0) { return "debugtab: _members 空"; }

            int current = (int)ReadField(group, "_currentIndex");
            int target = current;

            var a = (arg ?? "").Trim().ToLowerInvariant();
            if (a == "next") { target = current + 1; }
            else if (a == "prev" || a == "back") { target = current - 1; }
            else
            {
                int n;
                if (!int.TryParse(a, out n)) { return "debugtab: 参数要是序号或 next/prev（当前 " + (current + 1) + "/" + members.Count + "）"; }
                target = n - 1;
            }

            if (target < 0) { target = 0; }
            if (target >= members.Count) { target = members.Count - 1; }

            if (!IndexVisible())
            {
                inst.StartCoroutine(inst.ShowIndexThenTab(target));
                return "debugtab: opening index + tab " + (target + 1) + " (" + TabPanelName(target) + ")";
            }

            inst.ActivateTab(target);
            return "debugtab: tab " + (target + 1) + " (" + TabPanelName(target) + ")";
        }

        private static MonoBehaviour TabGroup()
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)))
            {
                var mb = o as MonoBehaviour;
                if (mb != null && mb.GetType().Name == "MenuTabGroup" && InDebugTree(mb.transform)) { return mb; }
            }
            return null;
        }

        /// <summary>tab 的 OnOpen 最后绑的那个对象就是面板宿主（VehicleEquipment→VehicleWeapon，Camera/TestRun 无绑定就用 tab 名）。</summary>
        private static string TabPanelName(int index)
        {
            var group = TabGroup();
            if (group == null) { return null; }
            var members = ReadField(group, "_members") as System.Collections.IList;
            if (members == null || index < 0 || index >= members.Count) { return null; }

            var tab = members[index] as MonoBehaviour;
            if (tab == null) { return null; }

            try
            {
                var ev = ReadField(tab, "_onOpen");
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy;
                var t = ev.GetType();
                int n = (int)t.GetMethod("GetPersistentEventCount", F).Invoke(ev, null);
                for (int i = n - 1; i >= 0; i--)
                {
                    var target = t.GetMethod("GetPersistentTarget", F).Invoke(ev, new object[] { i });
                    if (target is Component) { return ((Component)target).gameObject.name; }
                    if (target is GameObject) { return ((GameObject)target).name; }
                }
            }
            catch { }
            return tab.gameObject.name;
        }

        private void ActivateTab(int index)
        {
            var group = TabGroup();
            if (group == null) { _log.LogError("tab: MenuTabGroup 没找到"); return; }

            var members = ReadField(group, "_members") as System.Collections.IList;
            if (members == null || index < 0 || index >= members.Count) { _log.LogError("tab: 序号越界 " + index); return; }

            int current = (int)ReadField(group, "_currentIndex");
            try
            {
                if (current >= 0 && current < members.Count && current != index)
                {
                    CallMethod(members[current] as Component, "Close");
                }
                CallMethod(members[index] as Component, "Open");
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                _log.LogError("tab switch threw " + inner.GetType().Name + ": " + inner.Message);
            }

            WriteField(group, "_currentIndex", index);
            _lastTabIndex = index;
            RequestTabPanel(index);
            _log.LogInfo("tab " + (index + 1) + " -> " + TabPanelName(index));
        }

        private void RequestTabPanel(int index)
        {
            var name = TabPanelName(index);
            if (string.IsNullOrEmpty(name) || _busy) { return; }
            StartCoroutine(Show(name));
        }

        private IEnumerator ShowIndexThenTab(int index)
        {
            yield return ShowIndex();
            while (_busy) { yield return null; }
            ActivateTab(index);
        }

        private static void CallMethod(Component target, string method)
        {
            if (target == null) { return; }
            var m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m != null) { m.Invoke(target, null); }
        }

        private static void WriteField(object o, string name, object value)
        {
            if (o == null) { return; }
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null) { f.SetValue(o, value); return; }
            }
        }

        private static MonoBehaviour FindBehaviour(Transform t, string typeName)
        {
            foreach (var mb in t.GetComponents<MonoBehaviour>())
            {
                if (mb != null && mb.GetType().Name == typeName) { return mb; }
            }
            return null;
        }

        private static object ReadField(object o, string name)
        {
            if (o == null) { return null; }
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null) { return f.GetValue(o); }
            }
            return null;
        }

        private static string StrField(object o, string name)
        {
            var v = ReadField(o, name);
            return v == null ? "-" : v.ToString();
        }

        private static string DescribeEvent(object ev)
        {
            if (ev == null) { return "null"; }
            var t = ev.GetType();
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy;
            try
            {
                var countM = t.GetMethod("GetPersistentEventCount", F);
                if (countM == null) { return "no-count"; }
                int n = (int)countM.Invoke(ev, null);
                if (n == 0) { return "0"; }

                var sb = new StringBuilder();
                for (int i = 0; i < n; i++)
                {
                    var target = t.GetMethod("GetPersistentTarget", F).Invoke(ev, new object[] { i });
                    var method = t.GetMethod("GetPersistentMethodName", F).Invoke(ev, new object[] { i }) as string;
                    var name = target is UnityEngine.Object ? ((UnityEngine.Object)target).name : "?";
                    sb.Append(name).Append('.').Append(method).Append(';');
                }
                return sb.ToString();
            }
            catch (Exception e) { return "err:" + e.Message; }
        }

        /// <summary>给 AgentBridge 用：列出场景里的面板和当前打开的那个（当前项带 *）。</summary>
        public static string ListPanels()
        {
            var names = new List<string>();
            var content = MenuContent();
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++) { names.Add(content.GetChild(i).name); }
            }
            else
            {
                foreach (var mb in Hosts())
                {
                    var n = mb.gameObject.name;
                    if (!names.Contains(n)) { names.Add(n); }
                }
            }

            var inst = Instance;
            var sb = new StringBuilder("panels:");
            for (int i = 0; i < names.Count; i++)
            {
                sb.Append(' ').Append(i + 1).Append('=').Append(names[i]);
                if (inst == null) { continue; }
                var p = FindPanelByExactName(names[i]);
                if (p != null && IsVisible(p)) { sb.Append('*'); }
            }
            if (IndexVisible()) { sb.Append(" | index*"); }
            return sb.ToString();
        }

        /// <summary>按对象名找面板（ListPanels 打星号用，不走模糊匹配）。</summary>
        private static Transform FindPanelByExactName(string name)
        {
            var content = MenuContent();
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++)
                {
                    var c = content.GetChild(i);
                    if (string.Equals(c.name, name, StringComparison.Ordinal)) { return c; }
                }
                return null;
            }
            foreach (var mb in Hosts())
            {
                if (string.Equals(mb.gameObject.name, name, StringComparison.Ordinal)) { return mb.transform; }
            }
            return null;
        }

        private static bool SamePanel(string a, string b)
        {
            return a != null && b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>调试菜单只有进入实际游戏场景后才有 UI 上下文，标题画面打开不会显示。</summary>
        private static bool InGame()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var n = SceneManager.GetSceneAt(i).name;
                if (n == "AppInitializer" || n == "Title" || n == "GameManager" || n == "Empty") { continue; }
                if (n.IndexOf(SceneKey, StringComparison.OrdinalIgnoreCase) >= 0) { continue; }
                return true;
            }
            return false;
        }

        /// <summary>Addressables 建的同名壳场景是空的（roots=0），真正的树在场景名含 DebugMenu 的那个里。</summary>
        private static bool SceneLoaded()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && s.name.IndexOf(SceneKey, StringComparison.OrdinalIgnoreCase) >= 0) { return true; }
            }
            return false;
        }

        internal static class Scenes
        {
            public static string Now()
            {
                var sb = new StringBuilder();
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    if (sb.Length > 0) { sb.Append('|'); }
                    sb.Append(SceneManager.GetSceneAt(i).name);
                }
                return sb.Length == 0 ? "(none)" : sb.ToString();
            }
        }

        private IEnumerator WaitMaster()
        {
            for (int i = 0; i < 3000; i++)
            {
                var t = FindType("Mm24f.Core.MasterManager");
                if (t != null && GetSingleton(t) != null)
                {
                    _masterReady = true;
                    _log.LogInfo("master ready, debug panels are manual (bridge `debugmenu <name>`, no hotkeys)");
                    yield break;
                }
                yield return null;
            }
            _log.LogError("master never appeared");
        }

        private void Update()
        {
            if (_busy && Time.unscaledTime - _busyAt > 3f)
            {
                _log.LogWarning("busy 卡了 " + (Time.unscaledTime - _busyAt).ToString("0.0") + "s，强制放开");
                _busy = false;
            }

            if (!_masterReady || _busy) { return; }
            if (!InGame()) { return; }

            // 进游戏后把 DebugMenu 场景预热一次：面板本身仍然全 inactive（看不见），
            // 但 call / gfx 这些"不进 UI 直接调功能"的命令就不用先 debugmenu 一次了。
            if (!_preloadAsked)
            {
                _preloadAsked = true;
                if (Hosts().Count == 0) { StartCoroutine(EnsureScene()); }
            }

            // 索引页开着时，游戏用 MainTab Prev/Next（默认 L / K）切 tab，这里跟着把对应面板点亮
            if (IndexVisible())
            {
                var group = TabGroup();
                if (group != null)
                {
                    int idx = (int)ReadField(group, "_currentIndex");
                    if (idx != _lastTabIndex)
                    {
                        _lastTabIndex = idx;
                        RequestTabPanel(idx);
                    }
                }
            }
            else
            {
                _lastTabIndex = -1;
            }
        }

        // ---------- 定位 ----------

        /// <summary>ADS 加载后整棵树落在 DontDestroyOnLoad 场景里，所以按根节点名认领，不看 scene 名。</summary>
        private static bool InDebugTree(Transform t)
        {
            if (t == null || !t.gameObject.scene.IsValid()) { return false; }   // prefab 资产没有有效 scene
            var root = t;
            while (root.parent != null) { root = root.parent; }
            return root.name.IndexOf(SceneKey, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Transform MenuContent()
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(Transform)))
            {
                var t = o as Transform;
                if (t != null && t.name == "MenuContent" && InDebugTree(t)) { return t; }
            }
            return null;
        }

        /// <summary>场景里的调试面板宿主：类型名 Debug 开头、带无参 Open()、落在 [DebugMenu] 树下。</summary>
        private static List<MonoBehaviour> Hosts()
        {
            var list = new List<MonoBehaviour>();
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)))
            {
                var mb = o as MonoBehaviour;
                if (mb == null || mb.gameObject == null) { continue; }

                var tn = mb.GetType().Name;
                if (!tn.StartsWith("Debug", StringComparison.Ordinal)) { continue; }
                if (mb.GetType().GetMethod("Open", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) == null) { continue; }
                if (!InDebugTree(mb.transform)) { continue; }
                list.Add(mb);
            }
            return list;
        }

        /// <summary>体检：Debug* 组件都在哪、属不属于有效场景。</summary>
        public static string Probe()
        {
            var sb = new StringBuilder("probe:");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                sb.Append("\n  scene ").Append(s.name).Append(" loaded=").Append(s.isLoaded).Append(" roots=").Append(s.GetRootGameObjects().Length);
            }

            int n = 0;
            foreach (var o in Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)))
            {
                var mb = o as MonoBehaviour;
                if (mb == null) { continue; }
                if (!mb.GetType().Name.StartsWith("Debug", StringComparison.Ordinal)) { continue; }
                if (n++ >= 60) { break; }
                var g = mb.gameObject;
                var sc = g.scene;
                sb.Append("\n  ").Append(mb.GetType().Name)
                  .Append(" go=").Append(g.name)
                  .Append(" scene=").Append(sc.name)
                  .Append(" valid=").Append(sc.IsValid())
                  .Append(" loaded=").Append(sc.isLoaded)
                  .Append(" active=").Append(g.activeInHierarchy)
                  .Append(" parent=").Append(g.transform.parent == null ? "-" : g.transform.parent.name);
            }
            sb.Append("\n  total Debug* components scanned see above");
            return sb.ToString();
        }

        /// <summary>面板名可以是 GameObject 名（Item / Scene）或组件类型名（DebugItemMenu）。</summary>
        private static Transform FindPanel(string name)
        {
            var content = MenuContent();
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++)
                {
                    var c = content.GetChild(i);
                    if (Matches(c.name, name)) { return c; }
                }

                for (int i = 0; i < content.childCount; i++)
                {
                    var c = content.GetChild(i);
                    foreach (var mb in c.GetComponents<MonoBehaviour>())
                    {
                        if (mb != null && Matches(mb.GetType().Name, name)) { return c; }
                    }
                }
                return null;
            }

            // 容器拿不到时按宿主组件反查（Addressables 场景的 root 列表是空的）
            foreach (var mb in Hosts())
            {
                if (Matches(mb.gameObject.name, name) || Matches(mb.GetType().Name, name)) { return mb.transform; }
            }
            return null;
        }

        private static bool Matches(string candidate, string name)
        {
            if (string.IsNullOrEmpty(candidate)) { return false; }
            if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)) { return true; }
            if (string.Equals(candidate, "Debug" + name, StringComparison.OrdinalIgnoreCase)) { return true; }
            return string.Equals(candidate, "Debug" + name + "Menu", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>面板上真正干活的组件：类型名 Debug 开头且带无参 Open()。</summary>
        private static MonoBehaviour Host(Transform panel)
        {
            foreach (var mb in panel.GetComponents<MonoBehaviour>())
            {
                if (mb == null) { continue; }
                if (!mb.GetType().Name.StartsWith("Debug", StringComparison.Ordinal)) { continue; }
                if (mb.GetType().GetMethod("Open", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null)
                {
                    return mb;
                }
            }
            return null;
        }

        // ---------- 开关 ----------

        private IEnumerator EnsureScene()
        {
            // 场景 root 列表是空的（Addressables 建的是空壳），所以只能拿实际面板对象当"已加载"证据
            if (Hosts().Count > 0) { yield break; }

            _log.LogInfo("loading " + SceneKey + " scene");
            var handle = Addressables.LoadSceneAsync(SceneKey, LoadSceneMode.Additive);
            yield return handle;
            if (handle.Status != AsyncOperationStatus.Succeeded)
            {
                _log.LogError("scene load failed: " + handle.OperationException);
                yield break;
            }
            _log.LogInfo("scene loaded");
            yield return new WaitForSeconds(1f);
        }

        private static void HideAllPanels()
        {
            var content = MenuContent();
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++)
                {
                    var c = content.GetChild(i);
                    if (c.gameObject.activeSelf) { c.gameObject.SetActive(false); }
                }
                return;
            }

            // 找不到容器就按宿主组件逐个关
            foreach (var mb in Hosts())
            {
                if (mb != null && mb.gameObject.activeSelf) { mb.gameObject.SetActive(false); }
            }
        }

        /// <summary>忙标记带时间戳：协程若因为异常中途死掉，标记会一直挂着，所有命令都回"正忙"。
        /// <see cref="Update"/> 里超过 3 秒就强制放开。</summary>
        private void Busy(bool on)
        {
            _busy = on;
            _busyAt = Time.unscaledTime;
        }

        /// <summary>把光标移进面板。面板打开后 MenuCursor 仍指着玩家自己的菜单（主菜单/状态页），
        /// 那时候方向键、确认就是在操作那套 UI —— 游戏内"串到正常菜单"多半是这个原因。</summary>
        private static string FocusPanel(Transform panel)
        {
            try
            {
                var t = FindType("Mm24f.UI.MenuCursor");
                var cur = t == null ? null : GetSingleton(t);
                if (cur == null) { return "no MenuCursor"; }

                var tt = FindType("Mm24f.UI.MenuCursorTarget");
                if (tt == null) { return "no MenuCursorTarget"; }

                Component first = null;
                var hits = panel.GetComponentsInChildren(tt, true);
                for (var i = 0; i < hits.Length; i++)
                {
                    var c = hits[i] as Component;
                    if (c == null) { continue; }
                    if (c.gameObject.activeInHierarchy) { first = c; break; }
                }
                if (first == null) { return "面板里没有可聚焦项"; }

                var m = t.GetMethod("ResetCurrent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (m == null) { return "no ResetCurrent"; }
                m.Invoke(cur, new object[] { first });
                return "focused " + first.gameObject.name;
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                return "聚焦失败 " + inner.GetType().Name + ": " + inner.Message;
            }
            catch (Exception e)
            {
                return "聚焦失败 " + e.GetType().Name + ": " + e.Message;
            }
        }

        private IEnumerator Show(string name)
        {
            Busy(true);

            yield return EnsureScene();

            var panel = FindPanel(name);
            if (panel == null)
            {
                _log.LogError("panel not found: " + name + " -> " + ListPanels());
                Busy(false);
                yield break;
            }

            HideAllPanels();

            // Open() 只 SetActive 自己第一个子节点，父链若关着整棵树都不渲染
            var chain = new StringBuilder();
            for (var t = panel; t != null; t = t.parent)
            {
                chain.Insert(0, t.name + " > ");
                if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); }
            }
            _log.LogInfo("chain " + chain);

            // 激活父链会顺手点亮同级面板，只留目标一个
            var parent = panel.parent;
            if (parent != null)
            {
                for (int i = 0; i < parent.childCount; i++)
                {
                    var s = parent.GetChild(i);
                    if (s != panel && s.gameObject.activeSelf) { s.gameObject.SetActive(false); }
                }
            }

            var host = Host(panel);
            if (host == null)
            {
                _log.LogError("panel has no Debug*/Open() component: " + PathOf(panel));
                Busy(false);
                yield break;
            }

            try
            {
                host.GetType().GetMethod("Open", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Invoke(host, null);
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                _log.LogError("Open() threw " + inner.GetType().Name + ": " + inner.Message);
                Busy(false);
                yield break;
            }

            _current = panel.name;
            _log.LogInfo("Open() ok: " + _current + " host=" + host.GetType().Name + " visible=" + IsVisible(panel)
                + " cursor=" + FocusPanel(panel));

            if (!_dumped)
            {
                _dumped = true;
                DumpShell(panel);
            }

            Busy(false);
        }

        /// <summary>调试总索引：19 个 tab 的目录页，由 [DebugMenu]/DebugMenu 上的 MenuController 绘制。</summary>
        private IEnumerator ShowIndex()
        {
            Busy(true);
            yield return EnsureScene();

            var root = DebugRoot();
            if (root == null)
            {
                _log.LogError("index: [DebugMenu] 根没找到");
                Busy(false);
                yield break;
            }

            for (var t = root; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); }
            }

            HideAllPanels();
            CallMenuController("Open");

            _current = IndexPanel;
            _lastTabIndex = 0;
            Busy(false);
            _log.LogInfo("index open, header visible=" + IndexVisible());

            // MenuController.Open() 只亮 header，默认 tab 的面板得自己点亮
            RequestTabPanel(0);
        }

        private IEnumerator CloseIndexThen(string name)
        {
            Busy(true);
            CallMenuController("Close");
            yield return null;
            Busy(false);
            _log.LogInfo("index closed, showing " + name);
            yield return Show(name);
        }

        private void CallMenuController(string method)
        {
            var mc = DebugMenuController();
            if (mc == null)
            {
                _log.LogError("index: MenuController 没找到");
                return;
            }

            try
            {
                var m = mc.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (m != null) { m.Invoke(mc, null); }
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                _log.LogError("MenuController." + method + "() threw " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        private IEnumerator CloseNow()
        {
            Busy(true);

            // 总索引是 MenuController 画的，先把它的内部开关复位，否则下次 Open 会以为已经开着
            if (IndexVisible()) { CallMenuController("Close"); }

            var content = MenuContent();
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++)
                {
                    var c = content.GetChild(i);
                    var host = Host(c);
                    if (host == null) { continue; }
                    try
                    {
                        var close = host.GetType().GetMethod("Close", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (close != null) { close.Invoke(host, null); }
                    }
                    catch (TargetInvocationException e)
                    {
                        var inner = e.InnerException ?? e;
                        _log.LogError("Close() threw " + inner.GetType().Name + ": " + inner.Message);
                    }
                }
            }
            else
            {
                foreach (var host in Hosts())
                {
                    try
                    {
                        var close = host.GetType().GetMethod("Close", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (close != null) { close.Invoke(host, null); }
                    }
                    catch { }
                }
            }

            HideAllPanels();

            // MenuContent 的兄弟 MenuHeader 是 DebugMenu 上的 MenuController 在画的 19 项索引，
            // 只关各面板会把它留在屏幕上，所以整个调试根一起收起（下次 Show 会逐级重新点亮）。
            var root = DebugRoot();
            if (root != null && root.gameObject.activeSelf) { root.gameObject.SetActive(false); }

            RestoreCursor();
            _log.LogInfo("debug panel closed (" + (_current ?? "?") + ")");
            Busy(false);
            yield break;
        }

        /// <summary>[DebugMenu] 那层根 GameObject。</summary>
        private static Transform DebugRoot()
        {
            var content = MenuContent();
            if (content != null) { return content.root; }
            foreach (var mb in Hosts()) { return mb.transform.root; }
            return null;
        }

        /// <summary>给 AgentBridge 用：列面板里所有可点的行，1 起编号。参数 <c>[面板] [最多几行]</c>，
        /// 不写面板就是当前屏幕上那个。</summary>
        public static string Rows(string arg)
        {
            var parts = (arg ?? "").Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var name = parts.Length > 0 ? parts[0] : "";
            int max = 100;
            if (parts.Length > 1) { int.TryParse(parts[1], out max); if (max < 1) { max = 100; } }

            Transform panel = name.Length == 0 ? VisiblePanel() : FindPanel(name);
            if (panel == null) { return name.Length == 0 ? "debugrows: 没有可见面板（先 debugmenu <面板>）" : "debugrows: 没这个面板 " + name; }

            var tt = FindType("Mm24f.UI.MenuCursorTarget");
            if (tt == null) { return "debugrows: 没有 MenuCursorTarget 类型"; }

            var list = RowsOf(panel, tt);
            var sb = new StringBuilder("rows " + panel.name + " 共 " + list.Count + " 行").AppendLine();
            var n = Math.Min(list.Count, max);
            for (var i = 0; i < n; i++)
            {
                var c = list[i];
                var hasInto = ReadMember(c, "Into") != null;
                sb.Append(i + 1).Append("  ").Append(TextOf(c)).Append(hasInto ? "  [>" : "").AppendLine();
            }
            if (list.Count > n) { sb.Append("…只列前 ").Append(n).Append(" 行"); }
            return sb.ToString().TrimEnd();
        }

        /// <summary>给 AgentBridge 用：对当前面板第 N 行执行一次「确认」，等同于用光标选中它再按确认。
        /// 走的是这一行自己的 <c>OnDecide</c> 事件，所以游戏原始的校验、刷新、音效全都照旧。</summary>
        public static string Act(string arg)
        {
            var parts = (arg ?? "").Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 1) { return "debugact: 用法 debugact <行号>（先用 debugrows 看行号）"; }
            int n;
            if (!int.TryParse(parts[0], out n)) { return "debugact: 行号不是数字 " + parts[0]; }

            var panel = VisiblePanel();
            if (panel == null) { return "debugact: 没有可见面板（先 debugmenu <面板>）"; }

            var tt = FindType("Mm24f.UI.MenuCursorTarget");
            if (tt == null) { return "debugact: 没有 MenuCursorTarget 类型"; }
            var list = RowsOf(panel, tt);
            if (n < 1 || n > list.Count)
            {
                return "debugact: 行号 " + n + " 越界（这一层 1–" + list.Count + "）";
            }
            var row = list[n - 1];

            var cursorType = FindType("Mm24f.UI.MenuCursor");
            var cursor = cursorType == null ? null : GetSingleton(cursorType);
            var moved = cursor == null ? "no-cursor" : CallCursor(cursor, "ResetCurrent", 1, row);
            if (moved != "ok")
            {
                // 光标动画进行中会抛 InvalidProgramException，等帧再试一次
                return "debugact: 设光标失败 " + moved + "（等一拍再发）";
            }

            var into = ReadMember(row, "Into");
            InvokeCursorEvent(row, "OnDecide", row);
            var stillInto = ReadMember(row, "Into");
            if (into != null && ReferenceEquals(stillInto, into))
            {
                CallCursor(cursor, "MoveInto", 1, into);
                var after = ReadField(cursor, "_current");
                return "debugact: " + n + " " + TextOf(row) + " -> 进入子列表";
            }
            return "debugact: " + n + " " + TextOf(row) + " -> 已确认";
        }

        /// <summary>给 AgentBridge 用：dump 当前面板第 N 行的事件绑定（OnDecide / OnCancel 的目标对象与方法）。
        /// 用来判断“点了没反应”是事件没绑、还是绑到了不存在的对象。</summary>
        public static string Bind(string arg)
        {
            var parts = (arg ?? "").Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 1) { return "debugbind: 用法 debugbind <行号>"; }
            int n;
            if (!int.TryParse(parts[0], out n)) { return "debugbind: 行号不是数字 " + parts[0]; }

            var panel = VisiblePanel();
            if (panel == null) { return "debugbind: 没有可见面板（先 debugmenu <面板>）"; }
            var tt = FindType("Mm24f.UI.MenuCursorTarget");
            if (tt == null) { return "debugbind: 没有 MenuCursorTarget 类型"; }

            var list = RowsOf(panel, tt);
            if (n < 1 || n > list.Count) { return "debugbind: 行号 " + n + " 越界（1–" + list.Count + "）"; }
            var row = list[n - 1];

            var sb = new StringBuilder("bind " + panel.name + " #" + n + " [" + TextOf(row) + "]");
            foreach (var evName in new[] { "OnDecide", "OnCancel", "OnMove", "OnFocus" })
            {
                var ev = ReadMember(row, evName);
                if (ev == null) { continue; }
                sb.AppendLine();
                sb.Append("  ").Append(evName).Append(" = ").Append(DescribeEvent(ev));
            }

            var into = ReadMember(row, "Into");
            sb.AppendLine();
            sb.Append("  Into = ").Append(into == null ? "null" : "set");
            return sb.ToString();
        }

        /// <summary>给 AgentBridge 用：直接调面板上的功能方法，面板不用亮、不用点、不用导航。
        /// 语法 <c>call &lt;面板&gt;.&lt;方法&gt; [参数…]</c>，参数按方法签名转成 string / int / float / bool / 枚举名。
        /// 调的是游戏自己的方法，所以刷新、音效、存档写入都和手动点一次完全一致。</summary>
        public static string Call(string arg)
        {
            var raw = (arg ?? "").Trim();
            if (raw.Length == 0) { return "call: 用法 call <面板>.<方法> [参数…]"; }

            var sp = raw.IndexOf(' ');
            var head = sp < 0 ? raw : raw.Substring(0, sp).Trim();
            var rest = sp < 0 ? "" : raw.Substring(sp + 1).Trim();
            var dot = head.LastIndexOf('.');
            if (dot <= 0 || dot == head.Length - 1)
            {
                return "call: 要写成 <面板>.<方法>，例如 call CharaFunc.OnDecideMoney 99999";
            }

            var panelName = head.Substring(0, dot);
            var methodName = head.Substring(dot + 1);
            var args = rest.Length == 0 ? new string[0] : rest.Split(' ');

            var panel = FindPanel(panelName);
            if (panel == null) { return "call: 没这个面板 " + panelName + "（debugpanels 看列表）"; }

            foreach (var mb in panel.GetComponents<MonoBehaviour>())
            {
                if (mb == null) { continue; }
                var type = mb.GetType();
                var m = PickMethod(type, methodName, args.Length);
                if (m == null) { continue; }
                object[] parsed;
                try { parsed = ConvertArgs(m, args); }
                catch (Exception ex) { return "call: 参数不对 " + ex.Message; }
                try
                {
                    var r = m.Invoke(mb, parsed);
                    return "call: " + type.Name + "." + methodName + " -> ok" + (r == null ? "" : " " + r);
                }
                catch (TargetInvocationException ex)
                {
                    var inner = ex.InnerException ?? ex;
                    return "call: " + type.Name + "." + methodName + " 抛了 " + inner.GetType().Name + ": " + inner.Message;
                }
                catch (Exception ex) { return "call: " + ex.GetType().Name + ": " + ex.Message; }
            }
            return "call: " + panelName + " 上没有 " + methodName + "(" + args.Length + " 个参数的方法";
        }

        private static MethodInfo PickMethod(Type type, string name, int argc)
        {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var m in type.GetMethods(flags))
            {
                if (!string.Equals(m.Name, name, StringComparison.Ordinal)) { continue; }
                if (m.GetParameters().Length == argc) { return m; }
            }
            return null;
        }

        private static object[] ConvertArgs(MethodInfo m, string[] args)
        {
            var ps = m.GetParameters();
            var res = new object[ps.Length];
            for (var i = 0; i < ps.Length; i++)
            {
                res[i] = ConvertOne(args[i], ps[i].ParameterType);
            }
            return res;
        }

        private static object ConvertOne(string text, Type t)
        {
            if (t == typeof(string)) { return text; }
            if (t == typeof(bool))
            {
                var s = text.ToLowerInvariant();
                return s == "1" || s == "true" || s == "on" || s == "yes";
            }
            if (t.IsEnum) { return Enum.Parse(t, text, true); }
            if (t == typeof(int)) { return int.Parse(text); }
            if (t == typeof(long)) { return long.Parse(text); }
            if (t == typeof(float)) { return float.Parse(text, System.Globalization.CultureInfo.InvariantCulture); }
            if (t == typeof(double)) { return double.Parse(text, System.Globalization.CultureInfo.InvariantCulture); }
            if (text == "null" || text == "-") { return null; }
            throw new InvalidOperationException("不支持 " + t.Name + "（只有 string/int/float/bool/枚举/null）");
        }

        /// <summary>给 AgentBridge 用：直接改后处理开关，不经过 Graphic 面板。
        /// <c>gfx</c> 列状态；<c>gfx &lt;效果&gt; on|off|toggle</c>；<c>gfx aa &lt;none|fxaa|smaa|taa|0-3&gt;</c>。</summary>
        public static string Gfx(string arg)
        {
            var volType = FindType("UnityEngine.Rendering.PostProcessing.PostProcessVolume");
            if (volType == null) { return "gfx: 找不到 PostProcessVolume 类型"; }
            var go = GameObject.FindWithTag("PostProcessingVolume");
            if (go == null) { return "gfx: 场景里没有 PostProcessingVolume"; }
            var vol = go.GetComponent(volType);
            if (vol == null) { return "gfx: PostProcessingVolume 上没有组件"; }

            var profile = ReadMember(vol, "profile");
            if (profile == null) { profile = ReadMember(vol, "sharedProfile"); }
            if (profile == null) { return "gfx: profile 是空的（volume 没挂 profile？）"; }
            var settings = ReadMember(profile, "settings") as System.Collections.IList;
            if (settings == null) { return "gfx: profile.settings 拿不到"; }

            var parts = (arg ?? "").Trim().Split(' ');
            var names = new List<string>();
            foreach (var s in settings)
            {
                if (s != null) { names.Add(s.GetType().Name); }
            }

            if (parts.Length == 0 || parts[0].Length == 0)
            {
                var sb = new StringBuilder("gfx:");
                foreach (var s in settings)
                {
                    if (s == null) { continue; }
                    var state = ReadMember(s, "enabled");
                    sb.AppendLine().Append("  ").Append(s.GetType().Name.PadRight(24)).Append(StateOf(state));
                }
                sb.AppendLine().Append("  Antialiasing            ").Append(AaText());
                sb.Append("  可填 ").Append(string.Join(" / ", names.ToArray()));
                return sb.ToString();
            }

            if (parts[0].ToLowerInvariant() == "aa")
            {
                if (parts.Length < 2) { return "gfx: gfx aa <none|fxaa|smaa|taa>"; }
                return SetAa(parts[1]);
            }

            var target = FindSetting(settings, parts[0]);
            if (target == null) { return "gfx: 没有效果 " + parts[0] + "（有 " + string.Join(" / ", names.ToArray()) + "）"; }
            var en = ReadMember(target, "enabled");
            if (en == null) { return "gfx: " + parts[0] + " 没有 enabled"; }

            var cur = StateOn(en);
            var want = false;
            if (parts.Length > 1)
            {
                var m = parts[1].ToLowerInvariant();
                if (m == "on" || m == "true" || m == "1") { want = true; }
                else if (m == "off" || m == "false" || m == "0") { want = false; }
                else if (m == "toggle") { want = !cur; }
                else { return "gfx: " + parts[0] + " 只认 on / off / toggle"; }
            }
            else { want = !cur; }

            Override(en, want);
            return "gfx: " + target.GetType().Name + " -> " + (want ? "true" : "false");
        }

        private static object FindSetting(System.Collections.IList settings, string name)
        {
            foreach (var s in settings)
            {
                if (s == null) { continue; }
                if (string.Equals(s.GetType().Name, name, StringComparison.OrdinalIgnoreCase)) { return s; }
            }
            return null;
        }

        private static bool StateOn(object parameter)
        {
            var v = ReadMember(parameter, "value");
            return v is bool && (bool)v;
        }

        private static string StateOf(object parameter)
        {
            if (parameter == null) { return "-"; }
            return StateOn(parameter) ? "true" : "false";
        }

        private static void Override(object parameter, bool value)
        {
            var m = parameter.GetType().GetMethod("Override", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
            if (m != null) { m.Invoke(parameter, new object[] { value }); return; }
            WriteField(parameter, "value", value);
            WriteField(parameter, "overrideState", true);
        }

        private static string AaText()
        {
            var layer = FindAa();
            if (layer == null) { return "no-layer"; }
            var mode = ReadMember(layer, "antialiasingMode");
            return mode == null ? "?" : mode.ToString();
        }

        private static string SetAa(string mode)
        {
            var layer = FindAa();
            if (layer == null) { return "gfx: 找不到带 PostProcessLayer 的相机"; }
            var f = layer.GetType().GetField("antialiasingMode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null) { return "gfx: PostProcessLayer 没有 antialiasingMode"; }

            var idx = -1;
            var m = mode.ToLowerInvariant();
            if (m == "none" || m == "off" || m == "0") { idx = 0; }
            else if (m == "fxaa" || m == "1") { idx = 1; }
            else if (m == "smaa" || m == "2") { idx = 2; }
            else if (m == "taa" || m == "3") { idx = 3; }
            if (idx < 0) { return "gfx: aa 只认 none / fxaa / smaa / taa"; }

            var value = Enum.ToObject(f.FieldType, idx);
            f.SetValue(layer, value);
            return "gfx: Antialiasing -> " + value;
        }

        // ---------- 可调用性探测 ----------

        /// <summary>给 AgentBridge 用：探测功能现在能不能直调，避免点下去只收到一条 NullReferenceException。
        /// <c>caps</c> 列全部 OnDecide 入口；<c>caps &lt;面板&gt;.&lt;方法&gt;</c> 只看一项。</summary>
        public static string Caps(string arg)
        {
            var raw = (arg ?? "").Trim();
            var dot = raw.LastIndexOf('.');
            if (raw.Length > 0 && dot > 0)
            {
                var panelName = raw.Substring(0, dot);
                var methodName = raw.Substring(dot + 1);
                var panel = FindPanel(panelName);
                if (panel == null) { return "caps: 没这个面板 " + panelName; }

                var host = Host(panel);
                if (host == null) { return "caps: " + panel.name + " 上没有 Debug 组件"; }
                var m = FindAnyMethod(host.GetType(), methodName);
                if (m == null) { return "caps: " + host.GetType().Name + " 上没有 " + methodName; }

                return "caps " + panelName + "." + methodName + ": " + Judge(host, panel, m);
            }

            var names = PanelNames();
            if (names.Count == 0) { return "caps: DebugMenu 场景还没加载（进游戏后 1 秒自动预热）"; }

            var sb = new StringBuilder("caps:");
            foreach (var n in names)
            {
                var panel = FindPanel(n);
                if (panel == null) { continue; }
                var host = Host(panel);
                if (host == null) { continue; }

                foreach (var m in host.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.IsGenericMethod) { continue; }
                    if (!m.Name.StartsWith("OnDecide", StringComparison.Ordinal)) { continue; }
                    var state = Judge(host, panel, m);
                    var label = n + "." + m.Name;
                    sb.AppendLine().Append("  ").Append(label).Append(new string(' ', Math.Max(2, 46 - label.Length))).Append(state);
                }
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>立绘开关：原版 &lt;-&gt; odanon 新绘。改的是 <c>GameManager.saveData._config_visualFlag</c>，
        /// 游戏内 Option 页要通关（难度解锁）后才放出这一行，这里绕过门控直接改；
        /// 改完再把当前已经显示的立绘全部换掉，不用重开界面。</summary>
        public static string Visual(string arg)
        {
            var t = FindTypeByName("GameManager");
            if (t == null) { return "visual: 找不到 GameManager 类型"; }
            var gm = GetSingleton(t);
            if (gm == null) { return "visual: GameManager 不在（还在标题页？）"; }

            var prop = t.GetProperty("VisualFlag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop == null) { return "visual: GameManager 上没 VisualFlag"; }

            bool now = (bool)prop.GetValue(gm, null);
            var mode = (arg ?? "").Trim().ToLowerInvariant();
            bool want = now;
            if (mode == "on" || mode == "1" || mode == "true" || mode == "new" || mode == "odanon") { want = true; }
            else if (mode == "off" || mode == "0" || mode == "false" || mode == "old" || mode == "org") { want = false; }
            else if (mode == "toggle") { want = !now; }   // 空参只报状态

            if (want != now)
            {
                var m = t.GetMethod("ConfigVisualFlag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (m == null) { return "visual: GameManager 上没 ConfigVisualFlag"; }
                m.Invoke(gm, new object[] { want });
            }

            int repaint = RepaintPortraits(want);
            bool after = (bool)prop.GetValue(gm, null);
            return "visual: " + (after ? "odanon 新绘" : "原版立绘")
                 + "  (VisualFlag=" + (after ? "true" : "false") + ", 重绘 " + repaint + " 张)";
        }

        private static bool IsPortraitName(string n)
        {
            if (string.IsNullOrEmpty(n)) { return false; }
            if (n.StartsWith("BustUp_", StringComparison.Ordinal)) { return true; }
            if (n.StartsWith("F_PC", StringComparison.Ordinal)) { return true; }
            if (n.EndsWith("_status", StringComparison.Ordinal)) { return true; }
            return false;
        }

        /// <summary>把所有 Image >= 名字是立绘的，按当前状态换成另一套。返回换掉的张数。</summary>
        private static int RepaintPortraits(bool odanon)
        {
            var spriteList = Resources.FindObjectsOfTypeAll<Sprite>();
            var atlases = Resources.FindObjectsOfTypeAll<SpriteAtlas>();
            var imgs = Resources.FindObjectsOfTypeAll<UnityEngine.UI.Image>();
            int n = 0;

            foreach (var img in imgs)
            {
                if (img == null || img.sprite == null) { continue; }
                var nm = img.sprite.name ?? "";
                var baseName = nm.EndsWith("_odanon", StringComparison.Ordinal)
                    ? nm.Substring(0, nm.Length - "_odanon".Length) : nm;
                if (!IsPortraitName(baseName)) { continue; }

                var wantName = odanon ? baseName + "_odanon" : baseName;
                if (string.Equals(nm, wantName, StringComparison.Ordinal)) { continue; }

                var found = FindSprite(wantName, spriteList, atlases);
                if (found == null) { continue; }
                img.sprite = found;
                img.SetNativeSize();
                n++;
            }
            return n;
        }

        /// <summary>先按名字在已加载 Sprite 里找，找不到再逐个 atlas 问。</summary>
        private static Sprite FindSprite(string name, Sprite[] sprites, SpriteAtlas[] atlases)
        {
            foreach (var s in sprites)
            {
                if (s != null && string.Equals(s.name, name, StringComparison.Ordinal)) { return s; }
            }
            foreach (var a in atlases)
            {
                if (a == null) { continue; }
                Sprite s = null;
                try { s = a.GetSprite(name); } catch { }
                if (s != null) { return s; }
            }
            return null;
        }

        /// <summary>把两套立绘导成 PNG。无参只报清单；给了目录就写盘（old / new 两个子目录）。</summary>
        public static string Export(string arg)
        {
            var dir = (arg ?? "").Trim().Trim('"');
            var all = Resources.FindObjectsOfTypeAll<Sprite>();
            var hits = new List<Sprite>();
            foreach (var s in all)
            {
                if (s == null) { continue; }
                var nm = s.name ?? "";
                if (IsPortraitName(nm) || nm.EndsWith("_odanon", StringComparison.Ordinal)) { hits.Add(s); }
            }

            var sb = new StringBuilder();
            sb.Append("export: 可见 Sprite ").Append(all.Length).Append(" 个，立绘 ").Append(hits.Count).Append(" 张");
            if (hits.Count == 0)
            {
                sb.AppendLine().Append("  （立绘还没加载 —— 先进主菜单或角色界面再导）");
                return sb.ToString();
            }
            if (dir.Length == 0)
            {
                foreach (var s in hits)
                {
                    var tr = s.textureRect;
                    var tex = s.texture;
                    sb.AppendLine().Append("  ").Append(s.name)
                      .Append("  rect=").Append((int)s.rect.width).Append('x').Append((int)s.rect.height)
                      .Append("  tex=").Append(tex == null ? "null" : tex.width + "x" + tex.height)
                      .Append("  tr=").Append((int)tr.x).Append(',').Append((int)tr.y).Append(',').Append((int)tr.width).Append(',').Append((int)tr.height)
                      .Append("  pk=").Append(s.packed ? "1" : "0")
                      .Append("  rd=").Append(tex != null && tex.isReadable ? "1" : "0");
                }
                return sb.ToString();
            }

            var oldDir = Path.Combine(dir, "old");
            var newDir = Path.Combine(dir, "new");
            Directory.CreateDirectory(oldDir);
            Directory.CreateDirectory(newDir);

            int ok = 0, fail = 0;
            foreach (var s in hits)
            {
                var odanon = s.name.EndsWith("_odanon", StringComparison.Ordinal);
                var sub = odanon ? newDir : oldDir;
                if (SavePng(s, Path.Combine(sub, s.name + ".png"))) { ok++; }
                else { fail++; sb.AppendLine().Append("  失败: ").Append(s.name); }
            }

            // 顺带把整张图集导出来，方便核对方位
            var texDir = Path.Combine(dir, "_atlas");
            Directory.CreateDirectory(texDir);
            var seen = new HashSet<int>();
            foreach (var s in hits)
            {
                if (s.texture == null) { continue; }
                if (!seen.Add(s.texture.GetInstanceID())) { continue; }
                SaveTexture(s.texture, Path.Combine(texDir, s.texture.name + ".png"));
            }
            sb.AppendLine().Append("  写入 ").Append(ok).Append(" 张 -> ").Append(dir).Append("（失败 ").Append(fail).Append("）");
            return sb.ToString();
        }

        private static bool SavePng(Sprite sp, string path)
        {
            var tex = sp.texture;
            if (tex == null) { return false; }

            Rect r = sp.textureRect;
            if (r.width <= 0f || r.height <= 0f) { r = sp.rect; }
            int x = Mathf.RoundToInt(r.x), y = Mathf.RoundToInt(r.y);
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            if (w <= 0 || h <= 0) { return false; }
            if (x + w > tex.width) { w = tex.width - x; }
            if (y + h > tex.height) { h = tex.height - y; }
            if (w <= 0 || h <= 0) { return false; }

            // 纹理可读就直接切；不可读才走 Blit + RenderTexture
            if (tex.isReadable)
            {
                Texture2D copy = null;
                try
                {
                    var px = tex.GetPixels(x, y, w, h);
                    copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    copy.SetPixels(px);
                    copy.Apply();
                    File.WriteAllBytes(path, ImageConversion.EncodeToPNG(copy));
                    return true;
                }
                catch (Exception e)
                {
                    Instance._log.LogWarning("export " + sp.name + " 直接读失败，改走 Blit: " + e.Message);
                }
                finally
                {
                    if (copy != null) { UnityEngine.Object.Destroy(copy); }
                }
            }

            RenderTexture rt = null;
            var prev = RenderTexture.active;
            Texture2D outTex = null;
            // Blit 到 RenderTexture 后 y 轴是反的，取裁剪区要把 y 翻过来
            int ry = tex.height - y - h;
            if (ry < 0) { ry = 0; }
            if (ry + h > tex.height) { h = tex.height - ry; }
            if (h <= 0) { return false; }
            try
            {
                rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;

                outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                outTex.ReadPixels(new Rect(x, ry, w, h), 0, 0, false);
                outTex.Apply();
                File.WriteAllBytes(path, ImageConversion.EncodeToPNG(outTex));
                return true;
            }
            catch (Exception e)
            {
                Instance._log.LogWarning("export " + sp.name + " 失败: " + e.Message);
                return false;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) { RenderTexture.ReleaseTemporary(rt); }
                if (outTex != null) { UnityEngine.Object.Destroy(outTex); }
            }
        }

        /// <summary>整张纹理导出（不可读也照搬，走 Blit）。</summary>
        private static bool SaveTexture(Texture2D tex, string path)
        {
            RenderTexture rt = null;
            var prev = RenderTexture.active;
            Texture2D outTex = null;
            try
            {
                rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                outTex = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                outTex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                outTex.Apply();
                File.WriteAllBytes(path, ImageConversion.EncodeToPNG(outTex));
                return true;
            }
            catch (Exception e)
            {
                Instance._log.LogWarning("atlas " + tex.name + " 失败: " + e.Message);
                return false;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) { RenderTexture.ReleaseTemporary(rt); }
                if (outTex != null) { UnityEngine.Object.Destroy(outTex); }
            }
        }

        /// <summary>游戏内时钟。无参读当前；<c>set HH[:MM]</c> 跳到该时刻（原版 TimeSpecification，只往前走）；
        /// <c>add ±分钟</c> 直接改 SaveData._currentTime，可以回拨。</summary>
        public static string Clock(string arg)
        {
            var t = FindTypeByName("GameManager");
            if (t == null) { return "time: 找不到 GameManager 类型"; }
            var gm = GetSingleton(t);
            if (gm == null) { return "time: GameManager 不在（还在标题页？）"; }

            var propCur = t.GetProperty("CurrentTime", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var propDay = t.GetProperty("SecondsInFullDay", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (propCur == null || propDay == null) { return "time: GameManager 上没有 CurrentTime / SecondsInFullDay"; }

            double cur = (double)propCur.GetValue(gm, null);
            float fullDay = (float)propDay.GetValue(gm, null);
            if (fullDay <= 0f) { return "time: SECONDS_IN_DAY 异常 = " + fullDay; }

            var a = (arg ?? "").Trim();
            var parts = a.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var head = parts.Length == 0 ? "" : parts[0].ToLowerInvariant();

            if (head == "set" && parts.Length > 1)
            {
                int hh, mm;
                if (!ParseClock(parts[1], out hh, out mm)) { return "time: 时刻要写成 HH 或 HH:MM，收到 " + parts[1]; }
                var tu = FindTypeByName("TimeUtils");
                var m = tu == null ? null : tu.GetMethod("TimeSpecification", BindingFlags.Public | BindingFlags.Static);
                if (m == null) { return "time: 找不到 TimeUtils.TimeSpecification"; }
                m.Invoke(null, new object[] { hh, mm, 0 });
                cur = (double)propCur.GetValue(gm, null);
                return "time set " + hh.ToString("00") + ":" + mm.ToString("00") + " -> " + DescribeClock(cur, fullDay);
            }

            if (head == "add" && parts.Length > 1)
            {
                double minutes;
                if (!double.TryParse(parts[1], out minutes)) { return "time: add 后面要跟分钟数，收到 " + parts[1]; }
                var sd = ReadMember(gm, "saveData");
                if (sd == null) { sd = ReadMember(gm, "_saveData"); }
                if (sd == null) { return "time: 读不到 saveData"; }
                var f = sd.GetType().GetField("_currentTime", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f == null) { return "time: SaveData 上没有 _currentTime"; }
                double old = (double)f.GetValue(sd);
                // 加的是"游戏内分钟"：一天 fullDay 秒 = 1440 游戏分钟
                f.SetValue(sd, old + minutes * (fullDay / 1440.0));
                cur = (double)propCur.GetValue(gm, null);
                return "time add " + minutes.ToString("0") + "m -> " + DescribeClock(cur, fullDay);
            }

            return "time: " + DescribeClock(cur, fullDay);
        }

        private static string DescribeClock(double cur, float fullDay)
        {
            int day = (int)Math.Floor(cur / fullDay) + 1;
            double tod = cur - Math.Floor(cur / fullDay) * fullDay;
            if (tod < 0) { tod += fullDay; }
            double hourSec = fullDay / 24.0;
            int hh = (int)Math.Floor(tod / hourSec);
            int mm = (int)Math.Floor((tod - hh * hourSec) / (hourSec / 60.0));
            if (hh > 23) { hh = 23; }
            return "第 " + day + " 天 " + hh.ToString("00") + ":" + mm.ToString("00")
                 + "  （一天 " + (fullDay / 60f).ToString("0.#") + " 分钟真实时长）";
        }

        private static bool ParseClock(string s, out int hh, out int mm)
        {
            hh = 0; mm = 0;
            var bits = s.Split(':');
            if (bits.Length == 0 || bits.Length > 2) { return false; }
            int h = 0, m = 0;
            if (!int.TryParse(bits[0], out h)) { return false; }
            if (bits.Length == 2 && !int.TryParse(bits[1], out m)) { return false; }
            if (h < 0 || h > 23 || m < 0 || m > 59) { return false; }
            hh = h; mm = m;
            return true;
        }

        private static Type FindTypeByName(string shortName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    if (string.Equals(t.Name, shortName, StringComparison.Ordinal)) { return t; }
                }
            }
            return null;
        }

        /// <summary>ready / blocked（缺字段）/ needs-param（参数不是基本类型）。</summary>
        private static string Judge(MonoBehaviour host, Transform panel, MethodInfo m)
        {
            var field = GatingField(m.Name);
            if (field != null && ReadMember(host, field) == null)
            {
                return "blocked   " + field + " 是空的 — 开一次 debugmenu " + panel.name + " 把光标停在某个对象上（选过之后关掉面板也能用）";
            }

            foreach (var p in m.GetParameters())
            {
                if (!Convertible(p.ParameterType))
                {
                    return "needs-param   " + p.ParameterType.Name + " " + p.Name + "（直调传不进去，走 debugact）";
                }
            }
            return m.IsPublic ? "ready" : "ready   (private 入口，内部若读焦点仍可能空)";
        }

        /// <summary>哪些方法依赖"当前选中项"，面板不开就是 null。</summary>
        private static string GatingField(string method)
        {
            switch (method)
            {
                case "OnDecideExp":
                case "OnDecideRecover":
                    return "_currentPcEntity";
                case "OnDecideRideVehicle":
                    return "_vehicleEntityList";
                default:
                    return null;
            }
        }

        private static bool Convertible(Type t)
        {
            return t == typeof(string) || t == typeof(bool) || t == typeof(int) || t == typeof(long)
                || t == typeof(float) || t == typeof(double) || t.IsEnum;
        }

        private static MethodInfo FindAnyMethod(Type type, string name)
        {
            foreach (var m in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (string.Equals(m.Name, name, StringComparison.Ordinal) && !m.IsGenericMethod) { return m; }
            }
            return null;
        }

        private static List<string> PanelNames()
        {
            var names = new List<string>();
            var content = MenuContent();
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++) { names.Add(content.GetChild(i).name); }
                return names;
            }
            foreach (var mb in Hosts())
            {
                var n = mb.gameObject.name;
                if (!names.Contains(n)) { names.Add(n); }
            }
            return names;
        }

        private static object FindAa()
        {
            var layerType = FindType("UnityEngine.Rendering.PostProcessing.PostProcessLayer");
            if (layerType == null) { return null; }
            foreach (var cam in Camera.allCameras)
            {
                var layer = cam.GetComponent(layerType);
                if (layer != null) { return layer; }
            }
            return null;
        }

        /// <summary>面板里所有 active 的 MenuCursorTarget，按层级遍历顺序。</summary></description>

        private static List<Component> RowsOf(Transform panel, Type tt)
        {
            var res = new List<Component>();
            var comps = panel.GetComponentsInChildren(tt, true);
            foreach (var c in comps)
            {
                if (!c.gameObject.activeInHierarchy) { continue; }
                if (c.transform == panel) { continue; }
                res.Add(c);
            }
            return res;
        }

        private static string TextOf(Component c)
        {
            var txt = c.GetComponentInChildren<UnityEngine.UI.Text>(true);
            var s = txt == null ? "" : (txt.text ?? "");
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            if (s.Length > 40) { s = s.Substring(0, 40) + "…"; }
            return s.Length == 0 ? "<无文本>" : s;
        }

        /// <summary>给 AgentBridge 用：游戏外驱动菜单光标。
        /// 注入按键会被游戏自己的 HUD / ActionMenu 一起吃掉（串键），所以外部操作一律直接调
        /// <c>MenuCursor</c>，顺序照抄它 Update 里那套「Move + OnXx 事件」。</summary>
        public static string Nav(string dir)
        {
            var inst = Instance;
            if (inst == null) { return "nav: loader 没加载"; }

            var t = FindType("Mm24f.UI.MenuCursor");
            var cursor = t == null ? null : GetSingleton(t);
            if (cursor == null) { return "nav: MenuCursor 不在"; }

            var now = ReadField(cursor, "_current");
            var d = (dir ?? "").Trim().ToLowerInvariant();
            if (d.Length == 0) { d = "state"; }

            if (now == null)
            {
                return "nav: 光标没目标（先 debugmenu <面板>）";
            }

            if (d == "state")
            {
                return "nav: " + PathOf(((Component)now).transform);
            }

            switch (d)
            {
                case "up":
                case "down":
                case "left":
                case "right":
                {
                    var prop = char.ToUpperInvariant(d[0]) + d.Substring(1);
                    var next = ReadMember(now, prop);
                    if (next == null) { return "nav: " + d + " 没有下一项"; }
                    var moved = CallCursor(cursor, "Move", 1, next);
                    if (moved != "ok") { return "nav: " + d + " 失败 " + moved; }
                    var after = ReadField(cursor, "_current");
                    InvokeCursorEvent(after, "On" + prop, after);
                    return "nav: " + d + " -> " + PathOf(((Component)after).transform);
                }

                case "decide":
                {
                    // 游戏原逻辑：先记 Into，发 OnDecide，若 Into 没被事件改掉才 MoveInto
                    var into = ReadMember(now, "Into");
                    InvokeCursorEvent(now, "OnDecide", now);
                    var stillInto = ReadMember(now, "Into");
                    if (into != null && ReferenceEquals(stillInto, into))
                    {
                        CallCursor(cursor, "MoveInto", 1, into);
                    }
                    var after = ReadField(cursor, "_current");
                    return "nav: decide ok -> " + PathOf(((Component)after).transform);
                }

                case "cancel":
                    InvokeCursorEvent(now, "OnCancel", now);
                    return "nav: cancel ok";

                case "into":
                {
                    var into = ReadMember(now, "Into");
                    if (into == null) { return "nav: 这一项没有 into"; }
                    CallCursor(cursor, "MoveInto", 1, into);
                    return "nav: into -> " + PathOf(((Component)into).transform);
                }

                case "back":
                    CallCursor(cursor, "MoveBack", 0, null);
                    return "nav: back";
            }

            return "nav: 认不出 " + d + "（up down left right decide cancel into back state）";
        }

        /// <summary>先属性后字段：<c>MenuCursorTarget</c> 的 Up/Down/Left/Right/Into 是公有属性。</summary>
        private static object ReadMember(object o, string name)
        {
            if (o == null) { return null; }
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                try
                {
                    var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (p != null && p.CanRead && p.GetIndexParameters().Length == 0) { return p.GetValue(o, null); }
                }
                catch { }
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null) { return f.GetValue(o); }
            }
            return null;
        }

        private static string CallCursor(object cursor, string method, int argc, object arg)
        {
            try
            {
                foreach (var m in cursor.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name != method || m.GetParameters().Length != argc) { continue; }
                    m.Invoke(cursor, argc == 0 ? null : new[] { arg });
                    return "ok";
                }
                return "没这个方法 " + method;
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                return "抛了 " + inner.GetType().Name + ": " + inner.Message;
            }
            catch (Exception e)
            {
                return "失败 " + e.GetType().Name + ": " + e.Message;
            }
        }

        /// <summary>UnityEvent&lt;MenuCursorTarget&gt; 走反射 Invoke，吞掉异常（菜单事件里偶尔有空引用）。</summary>
        private static void InvokeCursorEvent(object target, string evName, object arg)
        {
            try
            {
                var ev = ReadMember(target, evName);
                if (ev == null) { return; }
                var m = ev.GetType().GetMethod("Invoke", BindingFlags.Instance | BindingFlags.Public);
                if (m != null) { m.Invoke(ev, new[] { arg }); }
            }
            catch (TargetInvocationException e)
            {
                UnityEngine.Debug.LogWarning("[DebugMenuLoader] " + evName + " threw: " + (e.InnerException ?? e).Message);
            }
            catch { }
        }

        /// <summary>
        /// 关面板后光标还锁在已经不可见的调试 UI 上，玩家就动不了 — 把 MenuCursor 的当前目标清掉，
        /// 交回给游戏自己取。ESC 由游戏自己关时不走这里（它会自己复位光标）。
        /// </summary>
        private static void RestoreCursor()
        {
            try
            {
                var t = FindType("Mm24f.UI.MenuCursor");
                if (t == null) { return; }
                var inst = GetSingleton(t);
                if (inst == null) { return; }

                // ResetCurrent(MenuCursorTarget target)：传 null 就把 _current 清空并清掉 history
                var m = t.GetMethod("ResetCurrent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (m == null || m.GetParameters().Length != 1) { return; }
                m.Invoke(inst, new object[] { null });
            }
            catch { }
        }

        private static bool IsVisible(Transform panel)
        {
            if (panel == null || !panel.gameObject.activeInHierarchy) { return false; }
            return panel.childCount > 0 && panel.GetChild(0).gameObject.activeInHierarchy;
        }

        private static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) { sb.Insert(0, p.name + "/"); }
            return sb.ToString();
        }

        /// <summary>第一次打开时把目标面板的子树与列表内容打一遍，确认 Open() 真的填了条目。</summary>
        private void DumpShell(Transform panel)
        {
            _log.LogInfo("=== shell dump " + PathOf(panel));
            Walk(panel, 0);
        }

        private void Walk(Transform t, int depth)
        {
            if (depth > 3) { return; }
            var texts = t.GetComponents<UnityEngine.UI.Text>();
            var sb = new StringBuilder();
            sb.Append(new string('.', depth * 2)).Append(t.name)
              .Append(" self=").Append(t.gameObject.activeSelf)
              .Append(" hier=").Append(t.gameObject.activeInHierarchy)
              .Append(" kids=").Append(t.childCount);
            if (texts.Length > 0) { sb.Append(" T0=[").Append(texts[0].text).Append(']'); }
            _log.LogInfo(sb.ToString());
            for (int i = 0; i < t.childCount && i < 12; i++) { Walk(t.GetChild(i), depth + 1); }
        }

        // ---------- 反射小工具 ----------

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = asm.GetType(fullName, false); } catch { }
                if (t != null) { return t; }
            }
            return null;
        }

        private static object GetSingleton(Type t)
        {
            foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!t.IsAssignableFrom(f.FieldType)) { continue; }
                try
                {
                    var v = f.GetValue(null);
                    if (v != null) { return v; }
                }
                catch { }
            }
            try { return UnityEngine.Object.FindObjectOfType(t); } catch { }
            return null;
        }
    }
}



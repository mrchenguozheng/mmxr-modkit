using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// MMXR 调试台：游戏外的功能面板。
// 全部功能走 AgentBridge 的 7391 端口，用 loader 的 `call` / `gfx` 直接调游戏自己的方法，
// 不需要在游戏里把调试菜单打开（面板保持 inactive，屏幕上什么都看不到）。
public class DebugBoard : Form
{
    private const int Port = 7391;

    private TextBox _log;
    private Label _status;
    private CheckBox _cbBloom;
    private CheckBox _cbDof;
    private CheckBox _cbAo;
    private CheckBox _cbBlur;
    private ComboBox _cbAa;
    private NumericUpDown _numMoney;
    private NumericUpDown _numExp;
    private Button _btnExp;
    private Button _btnRecover;
    private Label _lblCap;
    private Label _lblVisual;
    private Label _lblTime;
    private NumericUpDown _numHour;
    private NumericUpDown _numMinute;
    private ComboBox _cbItemKind;
    private TextBox _txtItemId;
    private TextBox _txtItemSearch;
    private TreeView _treeItems;
    private Label _lblItemDesc;
    private Label _lblItemCount;
    private string[][] _items;
    private TextBox _txtCmd;
    public DebugBoard()
    {
        Text = "MMXR 调试台";
        Width = 950;
        Height = 650;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9f);
        BackColor = Color.FromArgb(246, 246, 248);

        _log = new TextBox();
        _log.Multiline = true;
        _log.ScrollBars = ScrollBars.Vertical;
        _log.ReadOnly = true;
        _log.Dock = DockStyle.Fill;
        _log.BackColor = Color.FromArgb(28, 30, 34);
        _log.ForeColor = Color.FromArgb(214, 220, 228);
        _log.Font = new Font("Consolas", 9f);
        _log.BorderStyle = BorderStyle.None;

        Panel top = new Panel();
        top.Dock = DockStyle.Top;
        top.Height = 38;
        top.BackColor = Color.FromArgb(40, 44, 52);

        _status = new Label();
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = Color.FromArgb(220, 226, 234);
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.Padding = new Padding(12, 0, 0, 0);
        _status.Text = "就绪（游戏内端口 7391）";

        Button ping = new Button();
        ping.Text = "检查连接";
        ping.Dock = DockStyle.Right;
        ping.Width = 96;
        ping.FlatStyle = FlatStyle.Flat;
        ping.FlatAppearance.BorderSize = 0;
        ping.BackColor = Color.FromArgb(64, 70, 82);
        ping.ForeColor = Color.White;
        ping.Click += delegate { Run("state"); };

        top.Controls.Add(_status);
        top.Controls.Add(ping);

        TabControl tabs = new TabControl();
        tabs.Dock = DockStyle.Fill;
        tabs.Padding = new Point(18, 6);
        tabs.TabPages.Add(BuildCommon());
        tabs.TabPages.Add(BuildItems());
        tabs.TabPages.Add(BuildGraphics());
        tabs.TabPages.Add(BuildSystem());
        tabs.TabPages.Add(BuildConsole());

        TableLayoutPanel root = new TableLayoutPanel();
        root.Dock = DockStyle.Fill;
        root.ColumnCount = 1;
        root.RowCount = 3;
        root.Padding = new Padding(0);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.Controls.Add(top, 0, 0);
        root.Controls.Add(tabs, 0, 1);
        root.Controls.Add(_log, 0, 2);
        Controls.Add(root);

        AppendLog("MMXR 调试台：功能直调，游戏里不会弹出调试菜单。");
        AppendLog("依赖：DebugMenuLoader 0.11.1（call / gfx / visual / export / time）+ AgentBridge 7391。");
        Load += delegate { Run("state"); ProbeCharaFunc(); RefreshVisual(); RefreshTime(); LoadItems(); };
    }

    // ---------------- 页 1：常用 ----------------

    // 批量发放前先过一道确认：默认焦点落在「否」，回车不会误发
    private void SendAll(int kind, string label, string command)
    {
        int n = ItemCountOfKind(kind);
        string count = n > 0 ? ("这一类共 " + n + " 件，") : "";
        string text = "确认发放「" + label + "」？\n\n" + count + "会一次性全部塞进背包，背包会变得很长，也不好退回。";
        if (MessageBox.Show(this, text, "批量发放确认", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            AppendLog("[确认] 已取消：" + label);
            return;
        }
        AppendLog("[确认] 发放 " + label);
        Run(command);
    }

    private int ItemCountOfKind(int kind)
    {
        if (_items == null) { return -1; }
        int n = 0;
        for (int i = 0; i < _items.Length; i++)
        {
            if (IntOf(_items[i][0]) == kind) { n++; }
        }
        return n;
    }

    private TabPage BuildCommon()
    {
        TabPage page = Page("常用");

        GroupBox money = Box(page, "金钱", 16, 12, 300, 96);
        _numMoney = Num(money, 16, 30, 130, 1, 5000000, 50000);
        Btn(money, "加金钱", 158, 28, 120, delegate
        {
            Run("call CharaFunc.OnDecideMoney " + _numMoney.Value.ToString("0"));
        });

        GroupBox time = Box(page, "时间（时钟）", 16, 114, 300, 190);
        _lblTime = new Label();
        _lblTime.SetBounds(16, 24, 268, 20);
        _lblTime.Text = "当前：未读取";
        time.Controls.Add(_lblTime);

        Btn(time, "0:00", 16, 50, 62, delegate { Run("time set 0"); RefreshTime(); });
        Btn(time, "6:00", 84, 50, 62, delegate { Run("time set 6"); RefreshTime(); });
        Btn(time, "12:00", 152, 50, 62, delegate { Run("time set 12"); RefreshTime(); });
        Btn(time, "18:00", 220, 50, 62, delegate { Run("time set 18"); RefreshTime(); });

        Btn(time, "-1时", 16, 86, 62, delegate { Run("time add -60"); RefreshTime(); });
        Btn(time, "-10分", 84, 86, 62, delegate { Run("time add -10"); RefreshTime(); });
        Btn(time, "+10分", 152, 86, 62, delegate { Run("time add 10"); RefreshTime(); });
        Btn(time, "+1时", 220, 86, 62, delegate { Run("time add 60"); RefreshTime(); });

        _numHour = Num(time, 16, 126, 54, 0, 23, 12);
        _numMinute = Num(time, 76, 126, 54, 0, 59, 0);
        _numHour.KeyDown += OnJumpKey;
        _numMinute.KeyDown += OnJumpKey;
        Btn(time, "跳到", 136, 124, 72, delegate { JumpTo(); });
        Btn(time, "读时间", 214, 124, 70, delegate { RefreshTime(); });
        Hint(time, "set 只往前推，越过零点即次日。\r\nadd 的单位是游戏内分钟，可正可负。", 16, 158, 268);

        GroupBox batch = Box(page, "批量（一次拿全套）", 330, 12, 420, 200);
        Btn(batch, "全部人間武器", 16, 30, 180, delegate { SendAll(0, "全部人間武器", "call Item.OnDecideGetAllHumanWeapon"); });
        Btn(batch, "全部人間防具", 212, 30, 180, delegate { SendAll(1, "全部人間防具", "call Item.OnDecideGetAllHumanProtector"); });
        Btn(batch, "全部人間其他物品", 16, 74, 180, delegate { SendAll(2, "全部人間其他物品", "call Item.OnDecideGetAllHumanItemOther"); });
        Btn(batch, "全部クルマ武器", 212, 74, 180, delegate { SendAll(3, "全部クルマ武器", "call Item.OnDecideGetAllVehicleWeapon"); });
        Btn(batch, "全部エンジン", 16, 118, 180, delegate { SendAll(4, "全部エンジン", "call Item.OnDecideGetAllVehicleEngine"); });
        Btn(batch, "全部特性チップ", 212, 118, 180, delegate { SendAll(5, "全部特性チップ", "call Item.OnDecideGetAllVehicleTraitChip"); });
        Hint(batch, "直接 AddItemIntoInventory，等于面板里按一次「全部获得」;\r\n每个类型会一次性塞进几百件，背包会很长。点下去先弹确认框。", 16, 166, 388);

        GroupBox note = Box(page, "需要先选中角色（可探测）", 330, 222, 420, 126);
        _numExp = Num(note, 16, 22, 110, 1, 999999, 100);
        _btnExp = Btn(note, "加经验", 140, 20, 110, delegate
        {
            Run("call CharaFunc.OnDecideExp " + _numExp.Value.ToString("0"));
            ProbeCharaFunc();
        });
        _btnRecover = Btn(note, "全员回复", 262, 20, 120, delegate
        {
            Run("call CharaFunc.OnDecideRecover");
            ProbeCharaFunc();
        });
        _lblCap = new Label();
        _lblCap.SetBounds(16, 58, 388, 50);
        _lblCap.ForeColor = Color.FromArgb(120, 128, 140);
        _lblCap.Text = "探测中…";
        note.Controls.Add(_lblCap);

        Btn(page, "打开调试面板（临时）", 16, 316, 200, delegate { Run("debugmenu charafunc"); ProbeCharaFunc(); });

        return page;
    }


    // 回包里挑出 caps 那一行，去掉 === run / === done 的噪声。
    private static string CapsLine(string raw)
    {
        foreach (string line in raw.Replace("\r", "").Split('\n'))
        {
            string t = line.Trim();
            if (t.StartsWith("caps ", StringComparison.OrdinalIgnoreCase)) { return t; }
        }
        return raw.Trim();
    }
    // 用 loader 的 caps 探测"面板里有没有选中角色"，决定这两颗按钮能不能点。
    private void ProbeCharaFunc()
    {
        string a = CapsLine(Send("caps CharaFunc.OnDecideExp"));
        string b = CapsLine(Send("caps CharaFunc.OnDecideRecover"));
        bool ok = a.IndexOf(": ready", StringComparison.OrdinalIgnoreCase) >= 0
               && b.IndexOf(": ready", StringComparison.OrdinalIgnoreCase) >= 0;
        _btnExp.Enabled = ok;
        _btnRecover.Enabled = ok;
        if (ok)
        {
            _lblCap.Text = "面板已选中角色，两项都能直调。";
            _lblCap.ForeColor = Color.FromArgb(42, 122, 74);
            return;
        }
        string reason = a;
        int i = reason.IndexOf(':');
        if (i >= 0 && i < reason.Length - 1) { reason = reason.Substring(i + 1).Trim(); }
        if (reason.StartsWith("caps ", StringComparison.Ordinal)) { reason = reason.Substring(5); }
        AppendLog("caps 探测: " + a);

        if (reason.IndexOf("_currentPcEntity", StringComparison.Ordinal) >= 0)
        {
            _lblCap.Text = "还没选中角色。先在 debugmenu CharaFunc 里挑一个，之后关掉面板也能直调。";
        }
        else
        {
            if (reason.Length > 70) { reason = reason.Substring(0, 70) + "…"; }
            _lblCap.Text = "不可直调 — " + reason;
        }
        _lblCap.ForeColor = Color.FromArgb(150, 92, 56);
    }
    // ---------------- 页 2：道具 ----------------

    private static readonly string[] KindNames = { "人間武器", "人間防具", "人間其他", "クルマ武器", "エンジン", "特性チップ" };

    private TabPage BuildItems()
    {
        TabPage page = Page("道具");

        _txtItemSearch = new TextBox();
        _txtItemSearch.SetBounds(16, 14, 600, 24);
        _txtItemSearch.TextChanged += delegate { BuildItemTree(); };
        page.Controls.Add(_txtItemSearch);

        Btn(page, "搜索", 620, 12, 96, delegate { FilterFromNative(); });

        _lblItemCount = new Label();
        _lblItemCount.SetBounds(724, 16, 176, 20);
        _lblItemCount.Text = "读取中…";
        page.Controls.Add(_lblItemCount);

        _treeItems = new TreeView();
        _treeItems.SetBounds(16, 48, 540, 240);
        _treeItems.HideSelection = false;
        _treeItems.ShowLines = true;
        _treeItems.ShowRootLines = true;
        _treeItems.ShowPlusMinus = true;
        _treeItems.AfterSelect += delegate { OnTreeSelect(); };
        // 展开一个分类时把同级其它分类收起来，一棵窄树才能一眼看完
        _treeItems.AfterExpand += delegate(object s, TreeViewEventArgs ev) { CollapseCategorySiblings(ev.Node); };
        page.Controls.Add(_treeItems);

        GroupBox one = Box(page, "选中项", 572, 48, 352, 240);

        _lblItemDesc = new Label();
        _lblItemDesc.SetBounds(16, 22, 324, 100);
        _lblItemDesc.Text = "在左树的条目上点一下，名称、数值、说明会显示在这里。";
        _lblItemDesc.ForeColor = Color.FromArgb(120, 128, 140);
        one.Controls.Add(_lblItemDesc);

        _txtItemId = new TextBox();
        _txtItemId.SetBounds(16, 130, 324, 24);
        _txtItemId.Text = "HWID_";
        one.Controls.Add(_txtItemId);

        _cbItemKind = new ComboBox();
        _cbItemKind.DropDownStyle = ComboBoxStyle.DropDownList;
        _cbItemKind.SetBounds(16, 162, 324, 24);
        _cbItemKind.Items.Add("人間武器");
        _cbItemKind.Items.Add("人間防具");
        _cbItemKind.Items.Add("人間其他");
        _cbItemKind.Items.Add("クルマ武器");
        _cbItemKind.Items.Add("エンジン");
        _cbItemKind.Items.Add("特性チップ");
        _cbItemKind.SelectedIndex = 0;
        one.Controls.Add(_cbItemKind);

        Btn(one, "发放", 16, 194, 324, delegate { SendItem(); });

        return page;
    }

    private string ItemMethod()
    {
        switch (_cbItemKind.SelectedIndex)
        {
            case 0: return "OnDecideHumanWeapon";
            case 1: return "OnDecideHumanProtector";
            case 2: return "OnDecideHumanOther";
            case 3: return "OnDecideVehicleWeapon";
            case 4: return "OnDecideVehicleEngine";
            case 5: return "OnDecideVehicleTraitChip";
            default: return null;
        }
    }

    private void SendItem()
    {
        string method = ItemMethod();
        if (method == null) { return; }
        string id = _txtItemId.Text.Trim();
        if (id.Length == 0) { AppendLog("物品 ID 是空的。"); return; }
        Run("call Item." + method + " " + id);
    }

    // items.tsv 列序：kind / id / nameZh / nameJa / nameEn / price / stat / desc / category
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr NativeMsg(IntPtr h, int msg, IntPtr w, IntPtr l);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "GetWindowTextW")]
    private static extern int NativeText(IntPtr h, StringBuilder sb, int n);

    private void FilterFromNative()
    {
        if (_txtItemSearch != null && _txtItemSearch.IsHandleCreated)
        {
            StringBuilder sb = new StringBuilder(512);
            NativeText(_txtItemSearch.Handle, sb, 512);
            string s = sb.ToString();
            if (s != _txtItemSearch.Text) { _txtItemSearch.Text = s; }
        }
        BuildItemTree();
    }

    private void LoadItems()
    {
        string path = System.IO.Path.Combine(Application.StartupPath, "items.tsv");
        if (!System.IO.File.Exists(path))
        {
            CountText("items.tsv 不在工具目录里，跑一次 tools\\gen-items.ps1");
            return;
        }
        string[] raw = System.IO.File.ReadAllLines(path, Encoding.UTF8);
        List<string[]> rows = new List<string[]>();
        for (int i = 1; i < raw.Length; i++)
        {
            if (raw[i].Length == 0) { continue; }
            string[] c = raw[i].Split('\t');
            if (c.Length < 9) { continue; }
            rows.Add(c);
        }
        _items = rows.ToArray();
        BuildItemTree();
    }

    private void CountText(string s)
    {
        if (_lblItemCount == null) { return; }
        _lblItemCount.Text = s;
    }

    private static int IntOf(string s)
    {
        int v;
        return int.TryParse(s, out v) ? v : -1;
    }

    // "7_小銃" -> "小銃"，其余原样
    private static string CatName(string s)
    {
        if (s.Length == 0) { return "その他"; }
        int u = s.IndexOf('_');
        if (u > 0 && u < 3)
        {
            bool digits = true;
            for (int i = 0; i < u; i++) { if (s[i] < '0' || s[i] > '9') { digits = false; break; } }
            if (digits) { return s.Substring(u + 1); }
        }
        return s;
    }

    private static int NumPrefix(string s)
    {
        int n = 0;
        int i = 0;
        while (i < s.Length && s[i] >= '0' && s[i] <= '9') { i++; }
        if (i == 0 || i >= s.Length || s[i] != '_') { return -1; }
        return int.TryParse(s.Substring(0, i), out n) ? n : -1;
    }

    private static int CompareCat(string a, string b)
    {
        int pa = NumPrefix(a);
        int pb = NumPrefix(b);
        if (pa >= 0 && pb >= 0) { return pa == pb ? 0 : (pa < pb ? -1 : 1); }
        if (pa >= 0) { return -1; }
        if (pb >= 0) { return 1; }
        return string.CompareOrdinal(a, b);
    }

    private static bool ItemMatch(string[] r, string[] keys)    {
        for (int k = 0; k < keys.Length; k++)
        {
            string key = keys[k].ToLower();
            bool hit = r[1].ToLower().Contains(key) || r[2].ToLower().Contains(key) || r[3].ToLower().Contains(key)
                || r[4].ToLower().Contains(key) || r[6].ToLower().Contains(key)
                || r[7].ToLower().Contains(key) || r[8].ToLower().Contains(key);
            if (!hit) { return false; }
        }
        return true;
    }

    private bool _treeBuilding;

    private void CollapseCategorySiblings(TreeNode node)
    {
        if (_treeBuilding || node == null || node.Parent == null) { return; }
        foreach (TreeNode sib in node.Parent.Nodes)
        {
            if (sib != node && sib.IsExpanded) { sib.Collapse(); }
        }
        // 收起兄弟后把所属类别拉回视野顶部，别让上下文滚丢
        node.Parent.EnsureVisible();
    }

    // 三级：类别（人間武器…）→ 分类（_type / _engineTrait / _useTiming）→ 条目
    private void BuildItemTree()
    {
        if (_treeItems == null || _items == null) { return; }
        string q = _txtItemSearch == null ? "" : _txtItemSearch.Text.Replace('\u3000', ' ').Trim();
        string[] keys = q.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        _treeBuilding = true;
        _treeItems.BeginUpdate();
        try
        {
            _treeItems.Nodes.Clear();
            int matched = 0;
            for (int k = 0; k < 6; k++)
            {
                int kindTotal = 0;
                int kindHit = 0;
                List<string> cats = new List<string>();
                for (int i = 0; i < _items.Length; i++)
                {
                    string[] r = _items[i];
                    if (IntOf(r[0]) != k) { continue; }
                    kindTotal++;
                    if (!ItemMatch(r, keys)) { continue; }
                    kindHit++;
                    string rawCat = r[8];
                    if (!cats.Contains(rawCat)) { cats.Add(rawCat); }
                }
                if (kindHit == 0) { continue; }
                matched += kindHit;
                // 按原始枚举名排序：带数字前缀的按数字（0_ナイフ < 1_刀 < 2_長物），其余按字面
                cats.Sort(CompareCat);
                TreeNode kn = _treeItems.Nodes.Add(KindNames[k] + "（" + kindHit + (keys.Length > 0 ? "/" + kindTotal : "") + "）");
                for (int c = 0; c < cats.Count; c++)
                {
                    string rawCat = cats[c];
                    string cat = CatName(rawCat);
                    int catHit = 0;
                    for (int i = 0; i < _items.Length; i++)
                    {
                        string[] r = _items[i];
                        if (IntOf(r[0]) == k && r[8] == rawCat && ItemMatch(r, keys)) { catHit++; }
                    }
                    TreeNode cn = kn.Nodes.Add(cat + "（" + catHit + "）");
                    for (int i = 0; i < _items.Length; i++)
                    {
                        string[] r = _items[i];
                        if (IntOf(r[0]) != k || r[8] != rawCat || !ItemMatch(r, keys)) { continue; }
                        TreeNode leaf = cn.Nodes.Add(r[2] + "  ｜ " + r[1]);
                        leaf.Tag = i;
                    }
                }
            }
            if (keys.Length > 0) { _treeItems.ExpandAll(); }
            else if (_treeItems.Nodes.Count > 0) { _treeItems.Nodes[0].Expand(); }

            if (matched == 0)
            {
                CountText("没有匹配项（共 " + _items.Length + " 条）");
                _lblItemDesc.Text = "换个词试试：ID 片段、中文名、日文名、英文名、分类、说明都能搜。";
                _lblItemDesc.ForeColor = Color.FromArgb(120, 128, 140);
            }
            else if (keys.Length == 0)
            {
                CountText("共 " + _items.Length + " 条 / " + _treeItems.Nodes.Count + " 类");
            }
            else
            {
                CountText("匹配 " + matched + " / 共 " + _items.Length);
            }
        }
        finally
        {
            _treeBuilding = false;
            _treeItems.EndUpdate();
        }
    }

    private void OnTreeSelect()
    {
        if (_treeItems == null || _treeItems.SelectedNode == null) { return; }
        object tag = _treeItems.SelectedNode.Tag;
        if (!(tag is int)) { return; }
        int i = (int)tag;
        if (i < 0 || i >= _items.Length) { return; }
        string[] r = _items[i];
        _txtItemId.Text = r[1];
        int kind = IntOf(r[0]);
        if (kind >= 0 && kind <= 5) { _cbItemKind.SelectedIndex = kind; }
        string body = r[7].Length == 0 ? "（这条没有说明文本）" : r[7];
        _lblItemDesc.Text = r[2] + "　价格 " + r[5] + "\r\n" + r[6] + "\r\n" + body;
        _lblItemDesc.ForeColor = Color.FromArgb(52, 58, 66);
        AppendLog("[清单] 选中 " + r[2] + " -> " + r[1]);
    }

    // ---------------- 页 3：画面 ----------------

    private TabPage BuildGraphics()
    {
        TabPage page = Page("画面");

        GroupBox fx = Box(page, "后处理开关", 16, 12, 420, 230);
        _cbBloom = Check(fx, "Bloom", 16, 28);
        _cbDof = Check(fx, "DepthOfField", 16, 62);
        _cbAo = Check(fx, "AmbientOcclusion", 16, 96);
        _cbBlur = Check(fx, "MotionBlur", 16, 130);
        Hint(fx, "写的是 PostProcessingVolume 的 profile，改完立刻生效。\r\nprofile 里实际只挂了这 4 个效果，Graphic 面板里另外三行是空的。", 16, 168, 388);

        GroupBox aa = Box(page, "抗锯齿", 16, 252, 420, 96);
        _cbAa = new ComboBox();
        _cbAa.DropDownStyle = ComboBoxStyle.DropDownList;
        _cbAa.SetBounds(16, 28, 200, 24);
        _cbAa.Items.Add("None");
        _cbAa.Items.Add("FXAA");
        _cbAa.Items.Add("SMAA");
        _cbAa.Items.Add("TAA");
        _cbAa.SelectedIndex = 3;
        aa.Controls.Add(_cbAa);
        Btn(aa, "应用", 232, 26, 120, delegate
        {
            Run("gfx aa " + _cbAa.Text);
        });
        Hint(aa, "AA 是 PostProcessLayer 的 antialiasingMode，直接写枚举。", 16, 60, 388);

        Btn(page, "应用全部后处理", 16, 358, 180, delegate
        {
            Run("gfx Bloom " + OnOff(_cbBloom.Checked));
            Run("gfx DepthOfField " + OnOff(_cbDof.Checked));
            Run("gfx AmbientOcclusion " + OnOff(_cbAo.Checked));
            Run("gfx MotionBlur " + OnOff(_cbBlur.Checked));
            RefreshGfx();
        });
        Btn(page, "读当前状态", 212, 358, 150, delegate { RefreshGfx(); RefreshVisual(); });

        // 立绘：原版 <-> odanon 新绘。游戏内要在通关解锁难度后 Option 里才出现这一行，
        // 这里直接写 GameManager.saveData._config_visualFlag，切完立刻换掉当前显示的图。
        GroupBox vis = Box(page, "角色立绘", 456, 12, 420, 152);
        _lblVisual = new Label();
        _lblVisual.SetBounds(16, 26, 388, 20);
        _lblVisual.Text = "当前：未读取";
        vis.Controls.Add(_lblVisual);
        Btn(vis, "原版立绘", 16, 54, 110, delegate { Run("visual off"); RefreshVisual(); });
        Btn(vis, "odanon 新绘", 134, 54, 120, delegate { Run("visual on"); RefreshVisual(); });
        Btn(vis, "导出两套 PNG", 262, 54, 142, delegate { Run("export \"" + PortraitDir + "\""); });
        Hint(vis, "游戏内 Option 里这一行要通关（难度解锁）后才出现；这里直接写存档开关。\r\n切完当前显示的立绘会一起换掉，不用重开界面。", 16, 90, 388);

        return page;
    }

    private void RefreshTime()
    {
        string r;
        try { r = Send("time"); }
        catch (Exception e) { AppendLog("> time 失败: " + e.Message); return; }
        AppendLog("> time\r\n" + r.TrimEnd());
        string line = null;
        foreach (string raw in r.Replace("\r", "").Split('\n'))
        {
            string t = raw.Trim();
            if (t.StartsWith("time:", StringComparison.OrdinalIgnoreCase)) { line = t; break; }
        }
        if (_lblTime == null) { return; }
        _lblTime.Text = line == null ? "当前：未读取（游戏没连上？）" : line.Substring(5).Trim();
        _lblTime.ForeColor = Color.FromArgb(52, 58, 66);
        if (line != null && _numHour != null && _numMinute != null)
        {
            Match m = Regex.Match(line, @"(\d{1,2}):(\d{2})");
            if (m.Success)
            {
                int hh = int.Parse(m.Groups[1].Value);
                int mm = int.Parse(m.Groups[2].Value);
                if (hh <= 23) { _numHour.Value = hh; }
                if (mm <= 59) { _numMinute.Value = mm; }
            }
        }
    }

    private void JumpTo()
    {
        Run("time set " + _numHour.Value.ToString("0") + ":" + _numMinute.Value.ToString("0"));
        RefreshTime();
    }

    private void OnJumpKey(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; JumpTo(); }
    }

    private const string PortraitDir = @"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\portraits";

    private void RefreshVisual()
    {
        string r;
        try { r = Send("visual"); }
        catch (Exception e) { AppendLog("> visual 失败: " + e.Message); return; }
        AppendLog("> visual\r\n" + r.TrimEnd());
        string line = null;
        foreach (string raw in r.Replace("\r", "").Split('\n'))
        {
            string t = raw.Trim();
            if (t.StartsWith("visual:", StringComparison.OrdinalIgnoreCase)) { line = t; break; }
        }
        if (_lblVisual == null) { return; }
        _lblVisual.Text = line == null ? "当前：未读取（游戏没连上？）" : "当前：" + line.Substring(7).Trim();
        _lblVisual.ForeColor = (line != null && line.IndexOf("odanon", StringComparison.OrdinalIgnoreCase) >= 0)
            ? Color.FromArgb(0, 118, 62) : Color.FromArgb(150, 58, 58);
    }

    private static string OnOff(bool on)
    {
        return on ? "on" : "off";
    }

    private void RefreshGfx()
    {
        string r = Send("gfx");
        AppendLog("> gfx\r\n" + r.TrimEnd());
        _cbBloom.Checked = HasTrue(r, "Bloom");
        _cbDof.Checked = HasTrue(r, "DepthOfField");
        _cbAo.Checked = HasTrue(r, "AmbientOcclusion");
        _cbBlur.Checked = HasTrue(r, "MotionBlur");
        string aa = FieldOf(r, "Antialiasing");
        if (aa == null) { return; }
        if (aa.IndexOf("None", StringComparison.OrdinalIgnoreCase) >= 0) { _cbAa.SelectedIndex = 0; }
        else if (aa.IndexOf("FXAA", StringComparison.OrdinalIgnoreCase) >= 0) { _cbAa.SelectedIndex = 1; }
        else if (aa.IndexOf("SMAA", StringComparison.OrdinalIgnoreCase) >= 0) { _cbAa.SelectedIndex = 2; }
        else if (aa.IndexOf("Temporal", StringComparison.OrdinalIgnoreCase) >= 0 || aa.IndexOf("TAA", StringComparison.OrdinalIgnoreCase) >= 0) { _cbAa.SelectedIndex = 3; }
    }

    private static bool HasTrue(string text, string name)
    {
        string v = FieldOf(text, name);
        return v != null && v.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string FieldOf(string text, string name)
    {
        foreach (string raw in text.Replace("\r", "").Split('\n'))
        {
            string line = raw.Trim();
            if (!line.StartsWith(name, StringComparison.OrdinalIgnoreCase)) { continue; }
            string rest = line.Substring(name.Length).Trim();
            if (rest.Length == 0) { continue; }
            return rest;
        }
        return null;
    }

    // ---------------- 页 4：系统 ----------------

    private TabPage BuildSystem()
    {
        TabPage page = Page("系统");

        GroupBox lang = Box(page, "语言", 16, 12, 380, 110);
        Btn(lang, "日本語", 16, 30, 150, delegate { Run("call SystemMenu.OnDecideJapanese"); });
        Btn(lang, "English", 186, 30, 150, delegate { Run("call SystemMenu.OnDecideEnglish"); });
        Hint(lang, "等于设置里的语言项，会立刻换掉界面文本。", 16, 68, 340);

        GroupBox sys = Box(page, "面板 / 退出", 16, 134, 380, 152);
        Btn(sys, "打开调试菜单", 16, 30, 150, delegate { Run("debugmenu"); });
        Btn(sys, "关闭调试菜单", 186, 30, 150, delegate { Run("debugmenu"); });
        Btn(sys, "退出游戏（回标题）", 16, 76, 320, delegate
        {
            if (MessageBox.Show("确定退出到标题画面？未存的进度会丢。", "确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) { return; }
            Run("call SystemMenu.OnDecideQuitGame");
        });
        Hint(sys, "「打开/关闭」是同一个命令，面板开着就关、关着就开。", 16, 120, 340);

        GroupBox nav = Box(page, "世界内导航", 420, 12, 300, 180);
        Btn(nav, "打开 #index 索引", 16, 30, 260, delegate { Run("debugmenu index"); });
        Btn(nav, "当前 tab 信息", 16, 74, 260, delegate { Run("debugtabs"); });
        Hint(nav, "索引页能用光标切 19 个 tab。", 16, 116, 260);

        return page;
    }

    // ---------------- 页 5：命令行 ----------------

    private TabPage BuildConsole()
    {
        TabPage page = Page("命令");

        Label l = new Label();
        l.Text = "任意 bridge 命令（call / gfx / debugrows / debugmenu / nav / state …）";
        l.SetBounds(16, 16, 700, 22);
        page.Controls.Add(l);

        _txtCmd = new TextBox();
        _txtCmd.SetBounds(16, 44, 640, 26);
        _txtCmd.Font = new Font("Consolas", 10f);
        _txtCmd.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { SendCmd(); }
        };
        page.Controls.Add(_txtCmd);

        Btn(page, "发送", 668, 42, 110, delegate { SendCmd(); });

        Hint(page, "例子：\r\n  call Time.OnDecide_12hours\r\n  gfx Bloom off\r\n  call Item.OnDecideHumanWeapon HWID_0301\r\n  debugrows item 40\r\n  nav state", 16, 90, 760);

        return page;
    }

    private void SendCmd()
    {
        string cmd = _txtCmd.Text.Trim();
        if (cmd.Length == 0) { return; }
        Run(cmd);
    }

    // ---------------- 通用 ----------------

    private void Run(string cmd)
    {
        _status.Text = "执行: " + cmd;
        Cursor = Cursors.WaitCursor;
        Application.DoEvents();
        string r = Send(cmd);
        Cursor = Cursors.Default;
        AppendLog("> " + cmd + "\r\n" + r.TrimEnd());
        _status.Text = "就绪（游戏内端口 7391）";
    }

    private static string Send(string cmd)
    {
        try
        {
            using (TcpClient c = new TcpClient())
            {
                c.Connect("127.0.0.1", Port);
                c.ReceiveTimeout = 30000;
                NetworkStream ns = c.GetStream();
                byte[] payload = Encoding.UTF8.GetBytes(cmd.TrimEnd() + "\n<<<END>>>");
                ns.Write(payload, 0, payload.Length);
                ns.Flush();

                StringBuilder sb = new StringBuilder();
                byte[] buf = new byte[8192];
                while (true)
                {
                    int n = ns.Read(buf, 0, buf.Length);
                    if (n <= 0) { break; }
                    sb.Append(Encoding.UTF8.GetString(buf, 0, n));
                }
                return sb.ToString();
            }
        }
        catch (Exception ex)
        {
            return "connect failed: " + ex.Message + "（游戏没开？端口 7391 没起？）";
        }
    }

    private void AppendLog(string text)
    {
        string s = text.Replace("\n", "\r\n").Replace("\r\r\n", "\r\n");
        _log.AppendText(s + "\r\n");
        _log.SelectionStart = _log.TextLength;
        _log.SelectionLength = 0;
        _log.ScrollToCaret();
    }

    private static TabPage Page(string title)
    {
        TabPage p = new TabPage(title);
        p.BackColor = Color.FromArgb(246, 246, 248);
        p.AutoScroll = true;
        return p;
    }

    private static GroupBox Box(Control parent, string title, int x, int y, int w, int h)
    {
        GroupBox g = new GroupBox();
        g.Text = title;
        g.SetBounds(x, y, w, h);
        g.ForeColor = Color.FromArgb(52, 58, 66);
        parent.Controls.Add(g);
        return g;
    }

    private static Button Btn(Control parent, string text, int x, int y, int w, EventHandler onClick)
    {
        Button b = new Button();
        b.Text = text;
        b.SetBounds(x, y, w, 32);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(190, 196, 206);
        b.BackColor = Color.FromArgb(252, 252, 254);
        b.ForeColor = Color.FromArgb(34, 38, 44);
        b.Click += onClick;
        parent.Controls.Add(b);
        return b;
    }

    private static CheckBox Check(Control parent, string text, int x, int y)
    {
        CheckBox c = new CheckBox();
        c.Text = text;
        c.SetBounds(x, y, 220, 24);
        c.ForeColor = Color.FromArgb(34, 38, 44);
        parent.Controls.Add(c);
        return c;
    }

    private static NumericUpDown Num(Control parent, int x, int y, int w, int min, int max, int value)
    {
        NumericUpDown n = new NumericUpDown();
        n.SetBounds(x, y, w, 24);
        n.Minimum = min;
        n.Maximum = max;
        n.Value = value;
        parent.Controls.Add(n);
        return n;
    }

    private static Label Hint(Control parent, string text, int x, int y, int w)
    {
        Label l = new Label();
        l.Text = text;
        l.SetBounds(x, y, w, 70);
        l.ForeColor = Color.FromArgb(120, 128, 140);
        parent.Controls.Add(l);
        return l;
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new DebugBoard());
    }
}

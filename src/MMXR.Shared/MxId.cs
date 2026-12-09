using System;

namespace MMXR.Shared
{
    /// <summary>
    /// 插件身份的唯一定义处。GUID 是 BepInEx 的插件身份，不是功能描述，
    /// 但也不该是一串看不懂的哈希：这里一律用 <c>mmxr.</c> + 有含义的短名，
    /// 和 docs\plugin-center-registry.md 里的「当前代号」逐字对得上，
    /// 日志、配置文件名、依赖声明里看到的就是这个名字本身。
    ///
    /// 规则：
    ///   1. 新插件先在 <c>docs\plugin-center-registry.md</c> 里登记一行，短名定下后不再改。
    ///   2. 短名一旦发布就当场是身份：改短名 = 改身份，会牵动依赖、Harmony id、
    ///      <c>BepInEx\config\mmxr.&lt;短名&gt;.cfg</c> 文件名，要改就得连配置一起迁移。
    ///   3. 代码里不许出现 GUID 字面量，一律引用这里的常量，避免改一处漏一处。
    /// </summary>
    public static class MxId
    {
        /// <summary>共享库（插件中心）。</summary>
        public const string Shared = "mmxr.shared";

        /// <summary>已退役：1.18.0 拆成 party / combat / aggro / dlc。保留常量只为历史核对，新代码不要再用。</summary>
        public const string Vehicle = "mmxr.vehicle";

        /// <summary>队友车与步行队员跟随、编队、跟随诊断与 CSV 遥测。</summary>
        public const string VehicleFollow = "mmxr.party";

        /// <summary>SE 连射与迎击互保（数值由 Master Overrides 提供）。</summary>
        public const string Combat = "mmxr.combat";

        /// <summary>警戒视距缩放 + 冻结警戒值。</summary>
        public const string AggroRange = "mmxr.aggro";

        /// <summary>DLC 存档闸门：CheckDLC 一律放行。</summary>
        public const string DlcGate = "mmxr.dlc";

        /// <summary>已退役：1.18.0 并入 aggro。保留常量只为历史核对。</summary>
        public const string Battle = "mmxr.battle";

        /// <summary>信息卡、距离、小地图、属性图标、底部插件键位条。</summary>
        public const string Hud = "mmxr.hud";

        /// <summary>键鼠按键提示面板。</summary>
        public const string KeyHints = "mmxr.keyhints";

        /// <summary>日志缓存与回看。</summary>
        public const string LogView = "mmxr.logview";

        /// <summary>车辆/人形聚光灯调参。</summary>
        public const string Headlamp = "mmxr.lights";

        /// <summary>普通游玩状态用鼠标转自由视角相机。</summary>
        public const string FreeLook = "mmxr.freelook";

        /// <summary>玩家战车自由视角下，主炮底座跟随相机水平朝向。</summary>
        public const string TurretFollow = "mmxr.turret";

        /// <summary>拍照模式：暂停、接管主相机、轨道机位、隐藏 UI、PNG 输出。</summary>
        public const string PhotoMode = "mmxr.photomode";

        /// <summary>掉落、制造、商店星级强制。</summary>
        public const string RarityBoost = "mmxr.loot";

        /// <summary>宝箱与资源点光效。</summary>
        public const string ChestGlow = "mmxr.chestglow";

        /// <summary>新档默认織田non 画风（贴图替换已剥离，见 src\_parked\portrait-replace）。</summary>
        public const string Portrait = "mmxr.portrait";

        /// <summary>补齐原版永远不解锁的第 43 条成就。</summary>
        public const string Achievements = "mmxr.achievements";

        /// <summary>按配置文件改写 MasterData 表（战斗改造的数值前提）。</summary>
        public const string MasterOverrides = "mmxr.masteroverrides";

        /// <summary>阻止 FULL 区域每次启动把已保存的语言强制切成英文。</summary>
        public const string LanguageFix = "mmxr.langfix";

        /// <summary>开发工具：进程内命令通道（截图/点击/状态）。</summary>
        public const string AgentBridge = "mmxr.agentbridge";

        /// <summary>开机跳过：跳过厂商启动画面。</summary>
        public const string BootSkip = "mmxr.bootskip";

        /// <summary>开发工具：加载原版调试菜单。</summary>
        public const string DebugMenu = "mmxr.debugmenu";

        /// <summary>标题画面轮播点唱机的曲子。</summary>
        public const string TitleBgm = "mmxr.titlebgm";

        /// <summary>标题画面相机缓慢环绕主角和战车。</summary>
        public const string TitleCamera = "mmxr.titlecamera";

        /// <summary>战车内电台：开车时用点唱机的曲子顶掉地图 BGM。</summary>
        public const string VehicleRadio = "mmxr.radio";

        /// <summary>视野两档（舒适/原版）与强制关运动模糊。</summary>
        public const string Fov = "mmxr.fov";

        /// <summary>窗口失焦时压帧率，回前台还原；逻辑按真实时间积分，不受影响。</summary>
        public const string BackgroundFps = "mmxr.bgfps";

        /// <summary>窗口失焦时不让 UI 模块再处理输入，避免切窗口后标题选单被键盘点掉。</summary>
        public const string BackgroundInput = "mmxr.bginput";

        /// <summary>改造兵器四页（大砲/机枪/SE/引擎）各自的排序档位记忆。</summary>
        public const string CustomSort = "mmxr.sort";
    }
}

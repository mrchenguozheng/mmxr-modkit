using System;

namespace MMXR.Shared
{
    /// <summary>
    /// 插件身份的唯一定义处。GUID 是 BepInEx 的插件身份，不是功能描述：
    /// 一律用 <c>mmxr.</c> + 8 位十六进制（原短名取 SHA-256 前 4 字节），一经发布永不修改，
    /// 显示名和用途可以随便改，不会牵动依赖、Harmony id、配置文件名。
    ///
    /// 规则：
    ///   1. 新插件先在 <c>docs\plugin-center-registry.md</c> 里登记一行「guid / 哈希源名 / 当前代号 / 显示名 / 范围」，
    ///      哈希源名（如 <c>mmxr.hud</c>）只用来算哈希，算完归档、永不改；当前代号是给人看的标签，随范围自由改。
    ///   2. 已有 GUID 永不重定义、永不复用；功能拆分给新插件新哈希，老插件保留自己的范围。
    ///   3. 代码里不许出现 GUID 字面量，一律引用这里的常量，避免改一处漏一处。
    /// </summary>
    public static class MxId
    {
        /// <summary>共享库（插件中心）。</summary>
        public const string Shared = "mmxr.a0eb60f1";

        /// <summary>已退役：1.18.0 拆成 Party / Combat / Aggro / Dlc。保留常量只为历史核对，新代码不要再用。</summary>
        public const string Vehicle = "mmxr.5a3c01d1";

        /// <summary>队友车与步行队员跟随、编队、跟随诊断（F9）与 CSV 遥测（F10）。</summary>
        public const string VehicleFollow = "mmxr.f5e95443";

        /// <summary>SE 连射与迎击互保（数值由 Master Overrides 提供）。</summary>
        public const string Combat = "mmxr.b592e24a";

        /// <summary>警戒视距缩放 + F8 冻结警戒值。</summary>
        public const string AggroRange = "mmxr.429809f7";

        /// <summary>DLC 存档闸门：CheckDLC 一律放行。</summary>
        public const string DlcGate = "mmxr.fa34ce80";

        /// <summary>已退役：1.18.0 并入 Aggro。保留常量只为历史核对。</summary>
        public const string Battle = "mmxr.8840434f";

        /// <summary>信息卡、距离、小地图、属性图标。</summary>
        public const string Hud = "mmxr.d1f98001";

        /// <summary>键鼠按键提示面板（F2）。</summary>
        public const string KeyHints = "mmxr.39fc28ca";

        /// <summary>日志缓存与 F6 回看。</summary>
        public const string LogView = "mmxr.d0093929";

        /// <summary>车辆/人形聚光灯调参。</summary>
        public const string Headlamp = "mmxr.9a853c71";

        /// <summary>普通游玩状态用鼠标转自由视角相机。</summary>
        public const string FreeLook = "mmxr.eec309c9";

        /// <summary>玩家战车自由视角下，主炮底座跟随相机水平朝向。</summary>
        public const string TurretFollow = "mmxr.cbf55d9d";

        /// <summary>拍照模式：暂停、接管主相机、轨道机位、隐藏 UI、PNG 输出。</summary>
        public const string PhotoMode = "mmxr.1b6ea1f5";

        /// <summary>掉落、制造、商店星级强制。</summary>
        public const string RarityBoost = "mmxr.25fc5485";

        /// <summary>宝箱与资源点光效。</summary>
        public const string ChestGlow = "mmxr.ebeb2fad";

        /// <summary>立绘套装切换与贴图替换。</summary>
        public const string Portrait = "mmxr.21de58b0";

        /// <summary>补齐原版永远不解锁的第 43 条成就。</summary>
        public const string Achievements = "mmxr.18d942d0";

        /// <summary>按配置文件改写 MasterData 表（战斗改造的数值前提）。</summary>
        public const string MasterOverrides = "mmxr.715a173d";

        /// <summary>阻止 FULL 区域每次启动把已保存的语言强制切成英文。</summary>
        public const string LanguageFix = "mmxr.5482681a";

        /// <summary>开发工具：进程内命令通道（截图/点击/状态）。</summary>
        public const string AgentBridge = "mmxr.b3764b64";

        /// <summary>开发工具：跳过厂商启动画面。</summary>
        public const string BootSkip = "mmxr.7d054ae5";

        /// <summary>开发工具：加载原版调试菜单。</summary>
        public const string DebugMenu = "mmxr.158d4649";

        /// <summary>标题画面轮播点唱机的曲子。</summary>
        public const string TitleBgm = "mmxr.6f2a41c7";

        /// <summary>标题画面相机缓慢环绕主角和战车。</summary>
        public const string TitleCamera = "mmxr.48b413ef";

        /// <summary>战车内电台：开车时用点唱机的曲子顶掉地图 BGM。</summary>
        public const string VehicleRadio = "mmxr.7e9731e0";

        /// <summary>视野两档（舒适/原版）与强制关运动模糊。</summary>
        public const string Fov = "mmxr.f100d864";
    }
}

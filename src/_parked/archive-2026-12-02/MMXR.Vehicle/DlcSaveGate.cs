using HarmonyLib;
using Mm24f.Core;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 拆掉 DLC 的存档闸门。
    ///
    /// 原版 SaveDataHeader.CheckDLC() 的逻辑是：存档头里记了 F_DLC_GET_010..070 任意一个 flag，
    /// 就用 Aoc.IsHave(i+1) 问 Steam「现在这台机器/这个账号还持有第 i 个 DLC 吗」，答 false 就返回 false，
    /// 调用方（存档列表、读档入口）于是弹 MSGID_SAVEDATA_DISABLE_BY_DLC，把整份存档标成不可用。
    ///
    /// 现实后果：DLC 已下架、买家退款/换号/家庭共享失效之后，自己打了几百小时的档直接变成"禁用"，
    /// 这跟"少一把引擎"完全不是一个量级。存档数据本身并不缺字段，DLC 物品在存档里就是普通 itemId，
    /// 只是模型/图标资源可能随 DLC 卸载而不在本地，最多显示成缺图，不会崩。
    ///
    /// 所以这里让 CheckDLC 一律返回 true：不再因为 DLC 授权变化锁死存档。
    /// 只动这一个返回值，不伪造 Aoc.IsHave，不影响 DLC 内容本身的可用性判断。
    /// </summary>
    [HarmonyPatch(typeof(SaveManager.SaveDataHeader), "CheckDLC")]
    internal static class PatchDlcSaveGate
    {
        private static bool _logged;

        private static void Postfix(ref bool __result)
        {
            if (__result)
            {
                return;
            }
            __result = true;
            if (!_logged)
            {
                _logged = true;
                VehiclePlugin.Log.LogInfo("存档 DLC 闸门已放行：存档头声明过 DLC、当前未授权，本插件忽略该限制");
            }
        }
    }
}

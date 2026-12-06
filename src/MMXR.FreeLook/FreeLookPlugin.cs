using BepInEx;
using HarmonyLib;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.FreeLook
{
    /// <summary>
    /// 普通游玩状态用鼠标转自由视角相机。
    ///
    /// 原版这条线上只有方向键：CamController.Update 读 "Camera Horizontal" / "Camera Vertical"，
    /// 乘 RealDeltaTime × _sensitivity 之后交给 FreeCamera.SetDeltaAngle(dX, dY)。
    /// 鼠标根本不在通路上（实测普通状态推 1000 px 画面一格不动），所以这里在 Update 之后补一次位移。
    ///
    /// 只管自由视角：瞄准、锁定、菜单、事件相机、拍照模式都不是 FREELOOK，一律不碰。
    /// 想关掉：mmxr-tuning.json 里 "MouseLook": 0。
    /// 灵敏度分两档，单位是「度 / Mouse X 轴值」（Unity 的 Mouse X ≈ 像素 × 0.1）：
    ///   MouseLookSensX（左右，默认 1.2）、MouseLookSensY（上下，默认 0.6），
    ///   老键 MouseLookSens 还在，作总乘数（默认 1）。
    /// 想看实际转了多少：把 "MouseLookLog" 设 1，每秒打一行位移与角度。
    /// 这个开关只在 Debug 构建里存在（deploy.ps1 -DebugBuild），Release 构建整段不编译。
    /// </summary>
    [BepInPlugin(MxId.FreeLook, "MMXR 鼠标视角", MxVersion.Value)]
    public class FreeLookPlugin : BaseUnityPlugin
    {
        internal static Harmony Harmony;
        internal static readonly System.Collections.Generic.List<System.Type> Pending = new System.Collections.Generic.List<System.Type>();

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 鼠标视角", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.FreeLook, "MMXR 鼠标视角", Info.Metadata.Version.ToString(),
                "普通游玩时用鼠标转自由视角相机");
            Harmony = new Harmony(MxId.FreeLook);
            MxPatches.PatchAll(Harmony, GetType().Assembly, "FREELOOK", Pending);
        }
    }
}

using System;
using BepInEx;
using MMXR.Shared;

namespace MMXR.TitleCamera
{
    /// <summary>
    /// 标题画面让战车和角色整体缓慢自转，相机不动。
    /// 开关走 mmxr-tuning.json 的 TitleCam（0 关）；转速 TitleCamDegPerSec（度/秒）；轴心高度偏移 TitleCamPivotY。
    /// 纯 Update 驱动，没有 Harmony 补丁（此前空调 MxPatches.PatchAll 会打「ok=0」，看着像挂载失败，已去掉）。
    /// </summary>
    [BepInPlugin(MxId.TitleCamera, "MMXR 标题转台", MxVersion.Value)]
    public class TitleCameraPlugin : BaseUnityPlugin
    {
        private void Awake()
        {
            MxDeps.RequireShared("MMXR 标题转台", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.TitleCamera, "MMXR 标题转台", Info.Metadata.Version.ToString(),
                "标题画面让战车和角色整体缓慢自转");
        }

        private void Update()
        {
            TitleSpin.Poll();
        }
    }
}

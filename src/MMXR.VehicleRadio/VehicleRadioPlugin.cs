using BepInEx;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.VehicleRadio
{
    /// <summary>
    /// 战车电台：开车时用 F7 切歌，F8 开关整台电台。
    ///
    /// 原版地图 BGM 每张图固定（BGM_Maps 容器 + Maps switch），这个插件在乘车期间
    /// 把它换成点唱机唱片，下车/进战斗/读图时自动交还。
    /// 参数：VehicleRadio（0/1）、VehicleRadioSecScale（调试加速）。
    /// </summary>
    [BepInPlugin(MxId.VehicleRadio, "MMXR 战车电台", MxVersion.Value)]
    public class VehicleRadioPlugin : BaseUnityPlugin
    {

        private void Awake()
        {
            MxDeps.RequireShared("MMXR 战车电台", MxDeps.MinApiVersion);
            MxDeps.Provide(MxId.VehicleRadio, "MMXR 战车电台", Info.Metadata.Version.ToString(),
                "乘车时把地图 BGM 换成点唱机唱片，F7 切歌，F8 开关");

            MxHotkey.Register("MMXR 战车电台", "radio.next", "电台切歌", KeyCode.F7, false,
                "F7 下一首（乘车时）", 31);
            MxHotkey.Register("MMXR 战车电台", "radio.toggle", "电台开关", KeyCode.F8, false,
                "F8 电台开/关（乘车时）", 31);
            // 介入层：F1 面板收起时也要能按，否则得先按 F1 才切得动歌
            MxHotkey.SetAlways("radio.next", true);
            MxHotkey.SetAlways("radio.toggle", true);

            MxLog.I("战车电台已加载：" + MxHotkey.Describe("radio.next") + " 切歌，" + MxHotkey.Describe("radio.toggle") + " 开关");
        }

        private void Update()
        {
            // 走 MxHotkey 统一判定：它处理焦点、输入法与「同键多插件」互斥
            if (MxHotkey.Pressed("radio.toggle"))
            {
                Radio.Toggle();
                MxHotkey.SetState("radio.toggle", MxTuning.Get("VehicleRadio", 1f) >= 0.5f);
            }

            if (MxHotkey.Pressed("radio.next"))
            {
                MxLog.D("战车电台：" + MxHotkey.Describe("radio.next") + " 按下");
                Radio.NextTrack();
            }

            Radio.Tick();
            MxRadioLabel.Text = Radio.NowPlaying;
        }

        private void OnDestroy()
        {
            Radio.Reset();
        }
    }
}

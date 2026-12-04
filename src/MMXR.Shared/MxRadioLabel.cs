namespace MMXR.Shared
{
    /// <summary>
    /// 战车电台正在放的那首，给 HUD 那条键位条上方的一行文本读。
    ///
    /// 放在共享库里是为了不让 MMXR.Hud 反向引用 MMXR.VehicleRadio：
    /// 电台插件每帧往这里写，HUD 每帧读，null 或空串表示不显示。
    /// </summary>
    public static class MxRadioLabel
    {
        public static string Text;
    }
}

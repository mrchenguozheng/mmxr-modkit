using TMPro;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// 原版界面资产的传递口：MMXR.Hud 从底部键位条上抄到字体/材质/键帽贴图后放到这里，
    /// 共享库里的自绘面板（F1 快捷键一览）直接取用，保证跟游戏 HUD 同一套字形与图标。
    ///
    /// 共享库不能引用 Assembly-CSharp（见 csproj 的边界说明），所以只能靠这种单向传递，
    /// 由插件侧在抓到外观时填进来。
    /// </summary>
    public static class MxNativeUi
    {
        public static TMP_FontAsset LabelFont;
        public static Material LabelMaterial;
        public static TMP_FontAsset KeyFont;
        public static Material KeyMaterial;
        public static Sprite CapSprite;

        public static void Provide(TMP_FontAsset labelFont, Material labelMaterial,
            TMP_FontAsset keyFont, Material keyMaterial, Sprite capSprite)
        {
            if (labelFont != null)
            {
                LabelFont = labelFont;
                LabelMaterial = labelMaterial;
            }
            if (keyFont != null)
            {
                KeyFont = keyFont;
                KeyMaterial = keyMaterial;
            }
            if (capSprite != null)
            {
                CapSprite = capSprite;
            }
        }
    }
}

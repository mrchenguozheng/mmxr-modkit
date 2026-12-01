using UnityEngine;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 从游戏本体 resources.assets 里抠出来的原版属性图标（AttributeIconFire/Electrical/Radiowave/Cold/Beam），
    /// 白底单色，运行时按原版 UiUtils 配色做着色，和游戏图鉴面板一模一样。
    /// </summary>
    internal static class AttributeIcons
    {
        private static readonly string[] B64 = new string[]
        {
            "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",
        };

        private static Texture2D[] _tex;

        internal static Texture2D Get(int index)
        {
            if (_tex == null)
            {
                _tex = new Texture2D[B64.Length];
                for (int i = 0; i < B64.Length; i++)
                {
                    byte[] raw = System.Convert.FromBase64String(B64[i]);
                    Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    t.LoadImage(raw);
                    t.hideFlags = HideFlags.HideAndDontSave;
                    _tex[i] = t;
                }
            }
            return _tex[Mathf.Clamp(index, 0, _tex.Length - 1)];
        }
    }
}

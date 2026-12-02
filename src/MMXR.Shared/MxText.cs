using System;
using System.Collections.Generic;
using UnityEngine;

namespace MMXR.Shared
{
    /// <summary>
    /// IMGUI 里的极简排版度量：按字符缓存宽度，用加法估长度，最后用一次真实测量兜底。
    ///
    /// 为什么不直接 CalcSize 整串：IMGUI 没有排版引擎，裁字只能反复给子串做测量，
    /// 一次 Fit 可能跑几十次 CalcSize；这里把每个字符的宽度测一次存下来，
    /// 之后按字符宽度累加（Unity 内置字体不做字距调整，逐字相加足够准）。
    /// </summary>
    internal static class MxText
    {
        private static readonly Dictionary<char, float> _glyph = new Dictionary<char, float>();
        private static int _fontSize = -1;
        private static FontStyle _fontStyle = FontStyle.Normal;

        private static void EnsureStyle(GUIStyle style)
        {
            if (style == null)
            {
                return;
            }
            if (_fontSize == style.fontSize && _fontStyle == style.fontStyle)
            {
                return;
            }
            // 字号/字型变了，旧表作废
            _glyph.Clear();
            _fontSize = style.fontSize;
            _fontStyle = style.fontStyle;
        }

        private static float CharW(GUIStyle style, char c)
        {
            float w;
            if (_glyph.TryGetValue(c, out w))
            {
                return w;
            }
            w = style.CalcSize(new GUIContent(c.ToString())).x;
            _glyph[c] = w;
            return w;
        }

        /// <summary>按字符表估算整串宽度（不做字距，与 IMGUI 的渲染一致）。</summary>
        internal static float Width(GUIStyle style, string text)
        {
            if (string.IsNullOrEmpty(text) || style == null)
            {
                return 0f;
            }
            EnsureStyle(style);
            float w = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                w += CharW(style, text[i]);
            }
            return w;
        }

        /// <summary>像素级裁字：先算，再用真实测量确认，最多回头几步。</summary>
        internal static string Fit(GUIStyle style, string text, float maxW)
        {
            if (string.IsNullOrEmpty(text) || style == null)
            {
                return text;
            }
            float full = Width(style, text);
            if (full <= maxW)
            {
                return text;
            }
            float ell = CharW(style, '…');
            float acc = 0f;
            int n = 0;
            for (; n < text.Length; n++)
            {
                float cw = CharW(style, text[n]);
                if (acc + cw + ell > maxW)
                {
                    break;
                }
                acc += cw;
            }
            if (n < 1)
            {
                n = 1;
            }
            // 估算可能差一两像素：先用真实测量确认，再试着多留一个字
            for (int k = 0; k < 3 && n < text.Length; k++)
            {
                if (style.CalcSize(new GUIContent(text.Substring(0, n + 1) + "…")).x > maxW)
                {
                    break;
                }
                n++;
            }
            for (int k = 0; k < 3 && n > 1; k++)
            {
                if (style.CalcSize(new GUIContent(text.Substring(0, n) + "…")).x <= maxW)
                {
                    break;
                }
                n--;
            }
            // 兜底：逐字砍到真的塞得下
            while (n > 1 && style.CalcSize(new GUIContent(text.Substring(0, n) + "…")).x > maxW)
            {
                n--;
            }
            return text.Substring(0, Math.Max(1, n)) + "…";
        }
    }
}

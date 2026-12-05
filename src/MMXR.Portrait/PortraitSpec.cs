using System;
using System.Collections.Generic;
using System.IO;
using MMXR.Shared;

namespace MMXR.Portrait
{
    /// <summary>
    /// 尺寸规格表：portraits\sprite-spec.tsv（name \t width \t height \t source），
    /// 由 tools\portrait-skin.ps1 从游戏资源包里扫出来。守卫只按这张表判尺寸：
    /// 表里有的名字，图必须是原尺寸的 1~8 整数倍、宽高倍率一致；表里没有的名字照旧放行，只提示一次。
    /// </summary>
    internal static class PortraitSpec
    {
        internal const string FileName = "sprite-spec.tsv";

        private static readonly Dictionary<string, int[]> Sizes = new Dictionary<string, int[]>(StringComparer.Ordinal);

        internal static int Count { get { return Sizes.Count; } }

        internal static bool Loaded { get { return Sizes.Count > 0; } }

        internal static void Load(string root)
        {
            Sizes.Clear();
            try
            {
                if (string.IsNullOrEmpty(root))
                {
                    return;
                }
                string path = Path.Combine(root, FileName);
                if (!File.Exists(path))
                {
                    return;
                }
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line) || line[0] == '#')
                    {
                        continue;
                    }
                    string[] a = line.Split('\t');
                    if (a.Length < 3)
                    {
                        continue;
                    }
                    string name = a[0].Trim();
                    int w;
                    int h;
                    if (name.Length == 0 || !int.TryParse(a[1].Trim(), out w) || !int.TryParse(a[2].Trim(), out h))
                    {
                        continue;
                    }
                    if (w > 0 && h > 0)
                    {
                        Sizes[name] = new[] { w, h };
                    }
                }
            }
            catch (Exception e)
            {
                MxLog.W("立绘 规格表读取失败 " + e.Message);
            }
        }

        internal static bool TrySize(string name, out int w, out int h)
        {
            w = 0;
            h = 0;
            int[] v;
            if (name == null || !Sizes.TryGetValue(name, out v))
            {
                return false;
            }
            w = v[0];
            h = v[1];
            return true;
        }

        /// <summary>规格检查；返回 null 表示通过（含"表里没登记"），否则返回不合规的原因。</summary>
        internal static string Check(string name, int w, int h)
        {
            int sw;
            int sh;
            if (!TrySize(name, out sw, out sh))
            {
                return null;
            }
            if (w <= 0 || h <= 0)
            {
                return "图片尺寸读不出来";
            }
            if (w % sw != 0)
            {
                return "宽必须是 " + sw + " 的整数倍，实际 " + w;
            }
            int scale = w / sw;
            if (scale < 1 || scale > 8)
            {
                return "宽是原图的 " + scale + " 倍，超出 1~8";
            }
            if (h != sh * scale)
            {
                return "高应为 " + (sh * scale) + "（原图 " + sh + " × " + scale + "），实际 " + h;
            }
            return null;
        }

        /// <summary>只读文件头拿宽高，不整张解码（PNG / JPEG）。</summary>
        internal static bool TryReadSize(string path, out int w, out int h)
        {
            w = 0;
            h = 0;
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] head = new byte[4096];
                    int n = fs.Read(head, 0, head.Length);
                    if (n < 24)
                    {
                        return false;
                    }
                    if (head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47)
                    {
                        w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
                        h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                        return w > 0 && h > 0;
                    }
                    if (head[0] == 0xFF && head[1] == 0xD8)
                    {
                        int i = 2;
                        while (i + 9 < n)
                        {
                            if (head[i] != 0xFF)
                            {
                                i++;
                                continue;
                            }
                            byte code = head[i + 1];
                            if (code == 0xD8 || code == 0x01 || (code >= 0xD0 && code <= 0xD7))
                            {
                                i += 2;
                                continue;
                            }
                            int len = (head[i + 2] << 8) | head[i + 3];
                            bool sof = code >= 0xC0 && code <= 0xCF && code != 0xC4 && code != 0xC8 && code != 0xCC;
                            if (sof)
                            {
                                h = (head[i + 5] << 8) | head[i + 6];
                                w = (head[i + 7] << 8) | head[i + 8];
                                return w > 0 && h > 0;
                            }
                            i += 2 + len;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return false;
        }
    }
}

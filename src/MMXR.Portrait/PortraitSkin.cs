using System;
using System.Collections.Generic;
using System.IO;
using MMXR.Shared;
using UnityEngine;

namespace MMXR.Portrait
{
    /// <summary>
    /// 画风套件：从 BepInEx\portraits\skin.ini 里读出要用的子文件夹，
    /// 把那个子文件夹里的图片按"文件名 = 立绘资源名"映射成 Sprite。
    /// 只替换"当前正在显示的那一套"里名字对得上的图；找不到就什么都不做，原版照常显示。
    /// </summary>
    internal static class PortraitSkin
    {
        internal static string SettingsName = "skin.ini";

        internal static string Root = "";

        private static string _folder = "";
        private static string _folderDir = "";

        private static readonly Dictionary<string, string> Paths = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        private static string _lastSignature = "";

        internal static string Folder => _folder;
        internal static int Count => Paths.Count;

        private static readonly string[] Exts = { ".png", ".jpg", ".jpeg" };

        internal static void ScanNow()
        {
            try
            {
                if (string.IsNullOrEmpty(Root) || !Directory.Exists(Root))
                {
                    return;
                }
                string settingsPath = Path.Combine(Root, SettingsName);

                long stamp = 0;
                if (File.Exists(settingsPath))
                {
                    stamp = File.GetLastWriteTimeUtc(settingsPath).Ticks;
                }
                string folder = ReadFolder(settingsPath);
                string folderDir = string.IsNullOrEmpty(folder) ? "" : Path.Combine(Root, folder);

                int fileCount = 0;
                long imgStamp = 0;
                List<string> files = new List<string>();
                if (!string.IsNullOrEmpty(folderDir) && Directory.Exists(folderDir))
                {
                    foreach (string path in Directory.GetFiles(folderDir, "*", SearchOption.TopDirectoryOnly))
                    {
                        if (!IsImage(path))
                        {
                            continue;
                        }
                        files.Add(path);
                        try
                        {
                            long t = File.GetLastWriteTimeUtc(path).Ticks;
                            if (t > imgStamp)
                            {
                                imgStamp = t;
                            }
                        }
                        catch (Exception)
                        {
                        }
                    }
                    fileCount = files.Count;
                }

                string signature = stamp + "|" + folder + "|" + fileCount + "|" + imgStamp;
                if (signature == _lastSignature)
                {
                    return;
                }
                _lastSignature = signature;

                _folder = folder;
                _folderDir = folderDir;
                Paths.Clear();
                Cache.Clear();

                for (int i = 0; i < files.Count; i++)
                {
                    string name = Path.GetFileNameWithoutExtension(files[i]);
                    if (!string.IsNullOrEmpty(name))
                    {
                        Paths[name] = files[i];
                    }
                }

                PortraitSpec.Load(Root);
                if (!PortraitSpec.Loaded)
                {
                    MxLog.W("立绘 缺规格表 " + PortraitSpec.FileName + "（" + Root + "），尺寸不校验");
                }
                else
                {
                    List<string> bad = new List<string>();
                    List<string> drop = new List<string>();
                    int unknown = 0;
                    foreach (KeyValuePair<string, string> kv in Paths)
                    {
                        int w;
                        int h;
                        if (!PortraitSpec.TryReadSize(kv.Value, out w, out h))
                        {
                            drop.Add(kv.Key);
                            bad.Add(kv.Key + "（读不出宽高）");
                            continue;
                        }
                        string why = PortraitSpec.Check(kv.Key, w, h);
                        if (why != null)
                        {
                            drop.Add(kv.Key);
                            bad.Add(kv.Key + " " + w + "x" + h + "：" + why);
                            continue;
                        }
                        int sw;
                        int sh;
                        if (!PortraitSpec.TrySize(kv.Key, out sw, out sh))
                        {
                            unknown++;
                        }
                    }
                    for (int i = 0; i < drop.Count; i++)
                    {
                        Paths.Remove(drop[i]);
                    }
                    if (bad.Count > 0)
                    {
                        int show = bad.Count > 6 ? 6 : bad.Count;
                        MxLog.W("立绘 尺寸不合规 已忽略 " + bad.Count + " 张：" + string.Join("；", bad.GetRange(0, show).ToArray()));
                    }
                    if (unknown > 0)
                    {
                        MxLog.I("立绘 未登记名字 " + unknown + " 张（规格表 " + PortraitSpec.Count + " 条，这些不校验尺寸）");
                    }
                }

                if (string.IsNullOrEmpty(folder))
                {
                    MxLog.I("立绘 套件=无（" + SettingsName + " 里没填 skin），用原版");
                }
                else if (Paths.Count == 0)
                {
                    MxLog.W("立绘 套件=" + folder + " 没有可用图（目录不存在 / 为空 / 全部尺寸不合规），回退原版：" + folderDir);
                }
                else
                {
                    MxLog.I("立绘 套件=" + folder + " 图=" + Paths.Count + " 规格表=" + PortraitSpec.Count + " 目录=" + folderDir);
                }
            }
            catch (Exception e)
            {
                MxLog.W("立绘 套件扫描失败 " + e.Message);
            }
        }

        private static string ReadFolder(string settingsPath)
        {
            if (!File.Exists(settingsPath))
            {
                return "";
            }
            string[] lines = File.ReadAllLines(settingsPath);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';')
                {
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }
                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim().Trim('"');
                if (key.Equals("skin", StringComparison.OrdinalIgnoreCase) || key.Equals("folder", StringComparison.OrdinalIgnoreCase))
                {
                    return value;
                }
            }
            return "";
        }

        private static bool IsImage(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            for (int i = 0; i < Exts.Length; i++)
            {
                if (ext == Exts[i])
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>当前 Sprite 有同名图时换成我们的；返回 true 表示已替换。</summary>
        internal static bool TryGet(Sprite original, out Sprite result)
        {
            result = null;
            try
            {
                if (original == null || Paths.Count == 0)
                {
                    return false;
                }
                string name = original.name;
                if (string.IsNullOrEmpty(name))
                {
                    return false;
                }
                string path;
                if (!Paths.TryGetValue(name, out path))
                {
                    // 运行时贴图常被 Unity 打上 "(Clone)" 后缀（如 taris_status_odanon(Clone)），
                    // 套件文件名按资源名写就行，这里去掉后缀再对一次。
                    string baseName = name.Replace("(Clone)", "").Trim();
                    if (baseName.Length == 0 || baseName == name || !Paths.TryGetValue(baseName, out path))
                    {
                        return false;
                    }
                    name = baseName;
                }
                Sprite cached;
                if (Cache.TryGetValue(name, out cached) && cached != null)
                {
                    result = cached;
                    return true;
                }
                result = Load(name, path, original);
                return result != null;
            }
            catch (Exception e)
            {
                MxLog.W("立绘 替换失败 " + e.Message);
                return false;
            }
        }

        private static Sprite Load(string key, string path, Sprite original)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, bytes, false))
            {
                MxLog.W("立绘 读图失败 " + path);
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.name = "mmxr_" + key;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            // native size 与原图一致：ppu 按宽度比例缩放
            float ppu = 100f;
            float ow = original.rect.width;
            if (ow > 0f)
            {
                ppu = 100f * (tex.width / ow);
            }
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            sp.name = key;
            Cache[key] = sp;
            if (PortraitPlugin.LogEach.Value)
            {
                MxLog.I("立绘 覆盖 " + key + " ← " + Path.GetFileName(path) + " " + tex.width + "x" + tex.height + " ppu=" + ppu.ToString("0.#"));
            }
            return sp;
        }
    }
}

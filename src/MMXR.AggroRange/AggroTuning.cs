using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using UnityEngine;

namespace MMXR.AggroRange
{
    /// <summary>
    /// 警戒缩放的全部旋钮，热读 BepInEx\config\mmxr-aggro.json。
    /// 拆出来之前这些字段挂在跟随插件里、与跟随调参共用 mmxr-tuning.json；
    /// 现在警戒是独立插件，旋钮也独立一份，改警戒参数不用碰跟随那份。
    /// </summary>
    internal static class AggroTuning
    {
        internal static float AggroScale = 1f;      // 0 = 完全不缩，走原版
        internal static float AggroLvFree = 3f;     // 这个等级之前不缩
        internal static float AggroLvPer = 0.05f;   // 每高一级缩多少
        internal static float AggroMin = 0.35f;     // 最低缩到原视距的多少
        internal static float AggroThreatWalk = 0.35f;  // 步行：弱杂兵视距再乘 (1-K)
        internal static float AggroThreatVeh = 0.55f;   // 坐车时同上，车更招眼所以缩得轻

        private static string _path;
#if DEBUG
        private static DateTime _stamp = DateTime.MinValue;
        private static float _next;
#else
        private static bool _loaded;
#endif
        private static Dictionary<string, FieldInfo> _fields;

        internal static void Tick()
        {
#if DEBUG
            // Debug：每秒最多查一次 mtime，文件改了就整份重读
            if (Time.unscaledTime < _next)
            {
                return;
            }
            _next = Time.unscaledTime + 1f;
#else
            // Release：只读一次，之后不再碰磁盘
            if (_loaded)
            {
                return;
            }
            _loaded = true;
#endif
            if (_path == null)
            {
                _path = Path.Combine(Paths.ConfigPath, "mmxr-aggro.json");
            }
            try
            {
                if (!File.Exists(_path))
                {
                    WriteTemplate();
#if DEBUG
                    _stamp = File.GetLastWriteTimeUtc(_path);
#endif
                    return;
                }
#if DEBUG
                DateTime st = File.GetLastWriteTimeUtc(_path);
                if (st == _stamp)
                {
                    return;
                }
                _stamp = st;
#endif
                Apply(File.ReadAllText(_path));
            }
            catch (Exception e)
            {
                Core.Log.LogWarning("警戒参数读取失败: " + e.Message);
            }
        }

        private static Dictionary<string, FieldInfo> Fields()
        {
            if (_fields != null)
            {
                return _fields;
            }
            _fields = new Dictionary<string, FieldInfo>();
            foreach (FieldInfo fi in typeof(AggroTuning).GetFields(
                         BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (fi.FieldType == typeof(float) && !fi.Name.StartsWith("_", StringComparison.Ordinal))
                {
                    _fields[fi.Name] = fi;
                }
            }
            return _fields;
        }

        private static void WriteTemplate()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            Dictionary<string, FieldInfo> fields = Fields();
            List<string> names = new List<string>(fields.Keys);
            names.Sort(StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                float v = (float)fields[names[i]].GetValue(null);
                sb.Append("  \"").Append(names[i]).Append("\": ")
                  .Append(v.ToString("0.###", CultureInfo.InvariantCulture))
                  .AppendLine(i + 1 < names.Count ? "," : "");
            }
            sb.AppendLine("}");
            File.WriteAllText(_path, sb.ToString());
            Core.Log.LogInfo("已生成警戒参数模板 " + _path + "（改完保存即生效）");
        }

        private static void Apply(string text)
        {
            Dictionary<string, FieldInfo> fields = Fields();
            int hit = 0;
            foreach (Match m in Regex.Matches(text, "\"([A-Za-z_][A-Za-z0-9_]*)\"\\s*:\\s*(-?[0-9.]+)"))
            {
                FieldInfo fi;
                if (!fields.TryGetValue(m.Groups[1].Value, out fi))
                {
                    continue;
                }
                float v;
                if (!float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                {
                    continue;
                }
                fi.SetValue(null, v);
                hit++;
            }
            Core.Log.LogInfo("警戒参数已更新（" + hit + " 项）");
        }
    }
}

using System;
using System.IO;
using System.Reflection;
using BepInEx;
using UnityEngine;

namespace MMXR.PvShell
{
    /// <summary>
    /// PartyVehicle 的热重载壳。BepInEx 5 只在启动时按 plugins 目录的 dll 加载一次，
    /// 直接替换 PartyVehicle.dll 必须重启游戏；这里把主体改成 PartyVehicle.bin，
    /// 由壳按字节载入，文件一改就 Destroy 旧实例（它会自己 UnpatchSelf + 关端口）再载入新的。
    /// </summary>
    [BepInPlugin("mmxr.pvshell", "PartyVehicle 热重载壳", "1.0.0")]
    public class PvShellPlugin : BaseUnityPlugin
    {
        private const string BinName = "PartyVehicle.bin";
        private const string TypeName = "MMXR.PartyVehicle.PartyVehiclePlugin";

        private GameObject _host;
        private DateTime _stamp = DateTime.MinValue;
        private float _nextCheck;
        private float _loadAt = -1f;
        private int _loads;

        private void Start()
        {
            Load("启动");
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck)
            {
                return;
            }
            _nextCheck = Time.unscaledTime + 0.5f;

            // 旧实例的 OnDestroy（UnpatchSelf / 关端口）跑完之后再载入新副本
            if (_loadAt > 0f && Time.unscaledTime >= _loadAt)
            {
                _loadAt = -1f;
                Load("重载");
                return;
            }

            string path = Path.Combine(Paths.PluginPath, BinName);
            if (!File.Exists(path) || _host == null)
            {
                return;
            }
            DateTime st = File.GetLastWriteTimeUtc(path);
            if (st == _stamp)
            {
                return;
            }
            Logger.LogInfo("[PVSHELL] " + BinName + " 有变化，0.3 s 后重载");
            _stamp = st;
            Unload();
            _loadAt = Time.unscaledTime + 0.3f;
        }

        private void Load(string why)
        {
            string path = Path.Combine(Paths.PluginPath, BinName);
            if (!File.Exists(path))
            {
                Logger.LogWarning("[PVSHELL] 找不到 " + path);
                return;
            }
            _stamp = File.GetLastWriteTimeUtc(path);
            try
            {
                Assembly asm = Assembly.Load(File.ReadAllBytes(path));
                Type type = asm.GetType(TypeName, throwOnError: true);
                GameObject go = new GameObject("PvShellHost");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent(type);
                _host = go;
                _loads++;
                Logger.LogInfo("[PVSHELL] " + why + " 第 " + _loads + " 次载入 PartyVehicle（" +
                               type.Assembly.GetName().Version + "）");
            }
            catch (Exception e)
            {
                Logger.LogError("[PVSHELL] 载入失败: " + e);
            }
        }

        private void Unload()
        {
            if (_host == null)
            {
                return;
            }
            Logger.LogInfo("[PVSHELL] 卸下旧实例");
            UnityEngine.Object.Destroy(_host);
            _host = null;
        }

        private void OnDestroy()
        {
            Unload();
        }
    }
}

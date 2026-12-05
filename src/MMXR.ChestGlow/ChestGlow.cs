using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MMXR.Shared;
using Mm24f.Core;
using Mm24f.UI.Hud;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 道具箱（Treasure）光效：只给离玩家最近的那一个挂原版蓝光。
    /// 位置与类别直接取小地图的 MapObjDic —— 里面就是"还没开、要在地图上画图标"的物件，
    /// 开箱后游戏自己 RemoveMapObject，我们的光晕随之撤掉。
    /// 每个箱子：脚下蓝白柔光 + 一根细长向上的蓝色光柱（原版废料堆同款，远处一眼可辨）+ 80 m 内最多 8 盏小点光。
    /// </summary>
    internal static class ChestGlow
    {
        private const float ScanEvery = 1.5f;
        private const float FxLift = 0.02f;     // 原版预制体几乎贴地，只抬一点防 z-fighting
        private const float LightRange = 160f;  // 最近宝箱在这个半径内才挂点光

        private static float _nextScan;
        private static FieldInfo _fMapDic;
        private static readonly Dictionary<System.Type, Dictionary<string, FieldInfo>> _fieldCache =
            new Dictionary<System.Type, Dictionary<string, FieldInfo>>();

        /// <summary>按类型缓存 FieldInfo：扫描时不再每次 GetField(string) 做按名反射查找。</summary>
        private static FieldInfo FieldOf(System.Type t, string name)
        {
            Dictionary<string, FieldInfo> m;
            if (!_fieldCache.TryGetValue(t, out m))
            {
                m = new Dictionary<string, FieldInfo>(System.StringComparer.Ordinal);
                _fieldCache[t] = m;
            }
            FieldInfo fi;
            if (!m.TryGetValue(name, out fi))
            {
                fi = t.GetField(name);
                m[name] = fi;
            }
            return fi;
        }

        private static readonly List<string> _seen = new List<string>();
        private static int _lastCount = -1;
        private static string _lastKey;
        // 只保留一套原版光效和点光，跟着“最近箱子”移动；换目标不再销毁/重建粒子系统。
        private static string _shownKey;
        private static GameObject _haloGo;
        private static ParticleSystem[] _haloPss;
        private static Light _light;
        private static Transform _root;
        private static bool _fieldLogged;
        private static GameObject _fxPrefab;
        private static bool _fxLoading;
        private static bool _fxFailed;
        private static bool _fxSpawnLogged;

        internal static void Tick()
        {
            if (MxTuning.Get("PickupGlow", 1f) < 0.5f)
            {
                // 关掉时把唯一的一套光效/点光收起，保留实例，下次打开直接复用
                if (_haloGo != null || _light != null)
                {
                    _seen.Clear();
                    Cull();
                    _lastCount = -1;
                }
                return;
            }
            // 标题和菜单里没有箱子：预制体加载与小地图字典扫描都推迟到进图后的第一帧，
            // 不给启动期白窗再添 0.7 s 的 Addressables 冷加载。
            if (!InMap())
            {
                return;
            }
            LoadFx();
            if (Time.unscaledTime < _nextScan)
            {
                return;
            }
            _nextScan = Time.unscaledTime + ScanEvery;

            IDictionary dic = null;
            try
            {
                MiniMapController mm = Singleton<MiniMapController>.Instance;
                if (mm != null)
                {
                    if (_fMapDic == null)
                    {
                        _fMapDic = typeof(MiniMapController).GetField("m_MapObjDic", BindingFlags.Instance | BindingFlags.NonPublic);
                    }
                    dic = _fMapDic != null ? _fMapDic.GetValue(mm) as IDictionary : null;
                }
            }
            catch (System.Exception e)
            {
                if (!_fieldLogged)
                {
                    _fieldLogged = true;
                    MxLog.I("宝箱光效 取小地图字典失败: " + e.Message);
                }
                return;
            }
            if (dic == null)
            {
                return;
            }

            // 原版废料堆的蓝光只在你身上有金属探测器时才出现（MapObject.CheckActionTargetCursorHide 同款判定），
            // 这里照同一口径：没探测器就整块不显示，捡到以后才亮。
            if (MxTuning.Get("PickupGlowRequireDetector", 0f) > 0.5f && !HasDetector())
            {
                CullAll();
                return;
            }

            // 只给离玩家最近的那个箱子挂原版蓝光，其余箱子不画：一屏一根柱子，不糊成一片。
            Vector3 player = PlayerPos();
            string bestKey = null;
            Vector3 bestPos = Vector3.zero;
            float bestSqr = float.MaxValue;
            int boxes = 0;
            foreach (DictionaryEntry de in dic)
            {
                string key = de.Key as string ?? "";
                object info = de.Value;
                string type = FieldName(info, "type");
                if (type != "Treasure")
                {
                    continue;
                }
                object posObj = FieldValue(info, "pos");
                if (posObj == null)
                {
                    continue;
                }
                Vector3 pos = (Vector3)posObj;
                boxes++;
                float sqr = (pos - player).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestKey = key;
                    bestPos = pos;
                }
            }

            _seen.Clear();
            float bestDist = -1f;
            if (bestKey != null)
            {
                bestDist = Mathf.Sqrt(bestSqr);
                EnsureRoot();
                _seen.Add(bestKey);
                EnsureHalo(bestKey, bestPos);
                if (_haloGo != null && bestDist <= LightRange)
                {
                    EnsureLight(bestPos);
                }
                else
                {
                    DisableLight();
                }
            }
            else
            {
                _shownKey = null;
                DisableLight();
            }
            Cull();

            if (boxes != _lastCount || bestKey != _lastKey)
            {
                _lastCount = boxes;
                _lastKey = bestKey;
                try
                {
                    MxLog.I("宝箱光效 在册宝箱=" + boxes + " 只标最近=" + (bestKey ?? "无")
                        + " 距离=" + bestDist.ToString("F1") + " 光效=" + (_haloGo != null ? 1 : 0) + " 点光=" + (_light != null && _light.enabled ? 1 : 0) + " 小地图物件=" + dic.Count);
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>原版废料蓝光的预制体地址（Addressables 键，取自 catalog.json）。</summary>
        private const string FxKey = "Effect_prefab_FX_MAP_Treasure_Scrap_01.prefab";
        private const string FxKeyAlt = "FX_MAP_Treasure_Scrap_01";

        internal static bool FxReady { get { return _fxPrefab != null; } }

        private static void EnsureHalo(string key, Vector3 pos)
        {
            if (_haloGo != null)
            {
                // 只移动同一个特效，不 Clear/Play；粒子系统是 Local 模拟，会跟着发射器走。
                // 每 1.5 秒换最近箱子时再清粒子，本身也会造成一次小卡顿。
                _haloGo.transform.position = pos + new Vector3(0f, FxLift, 0f);
                if (!_haloGo.activeSelf)
                {
                    _haloGo.SetActive(true);
                }
                _shownKey = key;
                return;
            }

            if (_fxPrefab == null)
            {
                return; // 还没加载到原版特效，或加载失败；不做任何自绘兜底
            }

            // 只实例化这一次：直接使用原版 FX_MAP_Treasure_Scrap_01，
            // 之后换最近箱子只移动 transform，不再销毁/重建粒子系统。
            _haloGo = Object.Instantiate(_fxPrefab, pos + new Vector3(0f, FxLift, 0f), Quaternion.identity);
            _haloGo.name = "mmxr_box_fx";
            _haloGo.transform.SetParent(_root, true);
            _haloGo.SetActive(true);
            _haloPss = _haloGo.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < _haloPss.Length; i++)
            {
                _haloPss[i].gameObject.SetActive(true);
                _haloPss[i].Clear(true);
                _haloPss[i].Play(true);
            }
            ParticleSystemRenderer[] prs = _haloGo.GetComponentsInChildren<ParticleSystemRenderer>(true);
            for (int i = 0; i < prs.Length; i++)
            {
                prs[i].enabled = true;
            }
            if (!_fxSpawnLogged)
            {
                _fxSpawnLogged = true;
                MxLog.I("宝箱光效 首个原版特效实例已生成：" + _haloGo.name + " 粒子系统=" + _haloPss.Length + " 渲染器=" + prs.Length);
            }
            _shownKey = key;
        }

        /// <summary>进图后（场上有主角）才算进入干活状态；标题画面读不到主角就整段跳过。</summary>
        private static bool InMap()
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                return gm != null && gm.GetLeaderHumanEntity() != null;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>异步取一次原版预制体；失败才退回 sprite 方案。</summary>
        private static void LoadFx()
        {
            if (_fxPrefab != null || _fxLoading || _fxFailed)
            {
                return;
            }
            _fxLoading = true;
            TryLoadFx(FxKey, true);
        }

        private static void TryLoadFx(string key, bool allowAlt)
        {
            try
            {
                UnityEngine.AddressableAssets.Addressables.LoadAssetAsync<GameObject>(key).Completed += op =>
                {
                    try
                    {
                        if (op.Status == UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded && op.Result != null)
                        {
                            _fxPrefab = op.Result;
                            _fxLoading = false;
                            MxLog.I("宝箱光效 已取到原版预制体 " + key + " -> " + op.Result.name);
                            return;
                        }
                        MxLog.W("宝箱光效 取预制体失败 " + key + " status=" + op.Status);
                    }
                    catch (System.Exception e)
                    {
                        MxLog.W("宝箱光效 预制体回调异常 " + e.Message);
                    }
                    if (allowAlt)
                    {
                        TryLoadFx(FxKeyAlt, false);
                        return;
                    }
                    _fxLoading = false;
                    _fxFailed = true;
                    MxLog.W("宝箱光效 原版预制体不可用，不显示宝箱光效");
                };
            }
            catch (System.Exception e)
            {
                _fxLoading = false;
                _fxFailed = true;
                MxLog.W("宝箱光效 Addressables 调用失败 " + e.Message);
            }
        }
        /// <summary>
        /// 所有光效实例统一挂到一个固定名的根节点下。热重载时静态字典会清空，旧实例就成孤儿，
        /// 所以每次重建根之前先把上一次留下的同名根整个销毁。
        /// </summary>
        private static void EnsureRoot()
        {
            if (_root != null)
            {
                return;
            }
            GameObject stale = GameObject.Find("mmxr_box_fx_root");
            if (stale != null)
            {
                Object.Destroy(stale);
            }
            GameObject g = new GameObject("mmxr_box_fx_root");
            Object.DontDestroyOnLoad(g);
            _root = g.transform;
        }

        private static void CullAll()        {
            _seen.Clear();
            Cull();
            _lastCount = -1;
        }

        private static bool HasDetector()
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                return gm != null && gm.HasItem("HOID_METAL_DETECTOR");
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private static void EnsureLight(Vector3 pos)
        {
            if (_light != null)
            {
                _light.transform.position = pos + new Vector3(0f, 1.1f, 0f);
                _light.enabled = true;
                return;
            }
            GameObject go = new GameObject("mmxr_box_light");
            go.transform.position = pos + new Vector3(0f, 1.1f, 0f);
            _light = go.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 13f;      // 原 6.5 m 的整两倍，远处也能看出蓝光
            _light.intensity = 1.8f;
            _light.color = new Color(0.45f, 0.72f, 1f);
            _light.shadows = LightShadows.None;
        }

        private static void DisableLight()
        {
            if (_light != null)
            {
                _light.enabled = false;
            }
        }

        /// <summary>不在小地图字典里了（已开箱 / 已离开区块），把光效收起；实例保留复用。</summary>
        private static void Cull()
        {
            bool show = _seen.Count > 0;
            if (_haloGo != null && _haloGo.activeSelf != show)
            {
                _haloGo.SetActive(show);
            }
            if (!show)
            {
                DisableLight();
            }
        }

        private static string FieldName(object info, string field)
        {
            object v = FieldValue(info, field);
            return v != null ? v.ToString() : "";
        }

        private static object FieldValue(object info, string field)
        {
            try
            {
                FieldInfo fi = FieldOf(info.GetType(), field);
                return fi != null ? fi.GetValue(info) : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static Vector3 PlayerPos()
        {
            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                if (gm != null)
                {
                    return gm.GetPlayerTransform().position;
                }
            }
            catch (System.Exception)
            {
            }
            return Vector3.zero;
        }
    }
}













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
    /// 道具箱（Treasure / Reserves）光效增强。
    /// 位置与类别直接取小地图的 MapObjDic —— 里面就是"还没开、要在地图上画图标"的物件，
    /// 开箱后游戏自己 RemoveMapObject，我们的光晕随之撤掉。
    /// 每个箱子：脚下蓝白柔光 + 一根细长向上的蓝色光柱（原版废料堆同款，远处一眼可辨）+ 80 m 内最多 8 盏小点光。
    /// </summary>
    internal static class TreasureGlow
    {
        private const float ScanEvery = 1.5f;
        private const float HaloSize = 1.35f;
        private const float HaloLift = 0.45f;
        // 原版那根柱子的真实尺寸是从粒子参数反推的：startSpeed=5、startLifetime=5，
        // 也就是粒子在 5 秒里匀速上升 5 m/s，整条光带高约 25 m；单粒子 startSize=1，靠一串
        // 半透明叠加 + HDR 加色材质（_Emissive_Power=4）才显出亮芯。这里按这个尺寸与亮度重搭。
        private const float CoreW = 0.05f;      // 亮芯：极细，接近原版的一根线
        private const float GlowW = 0.42f;      // 外圈辉光：撑出原版那种"发光柱"的体量
        private const float BeamH = 26f;
        private const float BeamBase = 1.3f;    // sprite 回退方案的柱底离地
        private const float FxLift = 0.02f;     // 原版预制体几乎贴地，只抬一点防 z-fighting
        // 原版废料堆光柱材质 FX_MT_Treasure_Line_blue 的 _MainColor = (0.108, 0.357, 1.0)，
        // 靠 _Emissive_Power = 4 的 HDR 叠出亮蓝；这里按贴图观感调成白心偏蓝，柱体再压一档蓝。
        private const float HaloR = 0.55f;      // 脚下光团：只比柱体亮一点点，别抢成白灯
        private const float HaloG = 0.78f;
        private const float HaloB = 1f;
        private const float BeamR = 0.55f;      // 柱体：更蓝，与光团形成冷暖层次
        private const float BeamG = 0.78f;
        private const float BeamB = 1f;
        private const int BeamPxW = 16;
        private const int BeamPxH = 256;
        private const float BeamPPU = 100f;    // 1 px = 1 cm，尺寸靠 transform 缩放精确控制
private const float LightRange = 160f;   // 最近宝箱在这个半径内才挂点光（80→160，翻倍）
        private const int LightBudget = 8;

        private static float _nextScan;
        private static Texture2D _haloTex;
        private static Sprite _haloSprite;
        private static Texture2D _coreTex;
        private static Sprite _coreSprite;
        private static Texture2D _glowTex;
        private static Sprite _glowSprite;
        private static Material _beamMat;
        private static readonly Dictionary<string, GameObject> _halo = new Dictionary<string, GameObject>();
        // sprite 兜底模式下逐帧调色：组件数组和不透明度基数只算一次，之后只改 color.a
        private static readonly Dictionary<string, SpriteRenderer[]> _haloSrs = new Dictionary<string, SpriteRenderer[]>();
        private static readonly Dictionary<string, float[]> _haloBase = new Dictionary<string, float[]>();
        private static readonly Dictionary<string, Light> _light = new Dictionary<string, Light>();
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
        private static readonly List<string> _drop = new List<string>();
        private static int _lastCount = -1;
        private static string _lastKey;
        private static Transform _root;
        private static bool _fieldLogged;
        private static GameObject _fxPrefab;
        private static bool _fxLoading;
        private static bool _fxFailed;
        private static bool _fxSpawnLogged;

        internal static void Tick()
        {
            if (MxTuning.Get("TreasureGlow", 1f) < 0.5f)
            {
                // 关掉时要把已经生成的光晕/光柱/点光收干净，否则会一直留在场景里
                if (_halo.Count > 0 || _light.Count > 0)
                {
                    _seen.Clear();
                    Cull();
                    _lastCount = -1;
                }
                return;
            }
            LoadFx();
            Pulse();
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
            if (MxTuning.Get("TreasureGlowRequireDetector", 0f) > 0.5f && !HasDetector())
            {
                CullAll();
                return;
            }

            // 只给离玩家最近的那个箱子挂原版蓝光，其余箱子不画：一屏一根柱子，不糊成一片。
            Vector3 player = PlayerPos();
            string bestKey = null;
            string bestType = null;
            Vector3 bestPos = Vector3.zero;
            float bestSqr = float.MaxValue;
            int boxes = 0;
            foreach (DictionaryEntry de in dic)
            {
                string key = de.Key as string ?? "";
                object info = de.Value;
                string type = FieldName(info, "type");
                if (type != "Treasure" && type != "Reserves")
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
                    bestType = type;
                    bestPos = pos;
                }
            }

            _seen.Clear();
            float bestDist = -1f;
            if (bestKey != null)
            {
                EnsureRoot();
                bestDist = Mathf.Sqrt(bestSqr);
                _seen.Add(bestKey);
                EnsureHalo(bestKey, bestPos, bestType);
                if (bestDist <= LightRange)
                {
                    EnsureLight(bestKey, bestPos, bestType);
                }
            }
            Cull();

            if (boxes != _lastCount || bestKey != _lastKey)
            {
                _lastCount = boxes;
                _lastKey = bestKey;
                try
                {
                    MxLog.I("宝箱光效 在册宝箱=" + boxes + " 只标最近=" + (bestKey ?? "无")
                        + " 距离=" + bestDist.ToString("F1") + " 光效=" + _halo.Count + " 点光=" + _light.Count + " 小地图物件=" + dic.Count);
                }
                catch (System.Exception)
                {
                }
            }
        }

        private static void Pulse()
        {
            // 原版粒子自己会动，不需要我们再调透明度；也顺便省掉每帧的组件数组分配。
            if (_fxPrefab != null)
            {
                return;
            }
            if (_halo.Count == 0)
            {
                return;
            }
            // 呼吸感：0.55~1.0，缓慢起伏；光柱比脚下的光团弱一档
            float k = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 2.2f);
            foreach (KeyValuePair<string, GameObject> kv in _halo)
            {
                if (kv.Value == null)
                {
                    continue;
                }
                SpriteRenderer[] srs;
                float[] baseA;
                if (!_haloSrs.TryGetValue(kv.Key, out srs) || srs == null || srs.Length == 0 || srs[0] == null)
                {
                    srs = kv.Value.GetComponentsInChildren<SpriteRenderer>();
                    baseA = new float[srs.Length];
                    for (int i = 0; i < srs.Length; i++)
                    {
                        baseA[i] = srs[i].name.StartsWith("beam") ? 0.9f : 0.8f;
                    }
                    _haloSrs[kv.Key] = srs;
                    _haloBase[kv.Key] = baseA;
                }
                else
                {
                    baseA = _haloBase[kv.Key];
                }
                for (int i = 0; i < srs.Length && i < baseA.Length; i++)
                {
                    if (srs[i] == null)
                    {
                        continue;
                    }
                    Color c = srs[i].color;
                    c.a = baseA[i] * k;
                    srs[i].color = c;
                }
            }
        }

        /// <summary>原版废料蓝光的预制体地址（Addressables 键，取自 catalog.json）。</summary>
        private const string FxKey = "Effect_prefab_FX_MAP_Treasure_Scrap_01.prefab";
        private const string FxKeyAlt = "FX_MAP_Treasure_Scrap_01";

        internal static bool FxReady { get { return _fxPrefab != null; } }

        private static void EnsureHalo(string key, Vector3 pos, string type)
        {
            GameObject go;
            if (_halo.TryGetValue(key, out go) && go != null)
            {
                go.transform.position = pos;
                return;
            }

            if (_fxPrefab != null)
            {
                // 直接实例化原版 FX_MAP_Treasure_Scrap_01：粒子系统 + HDR 自发光材质 + 滚动贴图，
                // 外观与原版废料堆的蓝光完全一致。
                go = Object.Instantiate(_fxPrefab, pos + new Vector3(0f, FxLift, 0f), Quaternion.identity);
                go.name = "mmxr_box_fx_" + key;
                go.transform.SetParent(_root, true);
                go.SetActive(true);
                ParticleSystem[] pss = go.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < pss.Length; i++)
                {
                    pss[i].gameObject.SetActive(true);
                    pss[i].Clear(true);
                    pss[i].Play(true);
                }
                ParticleSystemRenderer[] prs = go.GetComponentsInChildren<ParticleSystemRenderer>(true);
                for (int i = 0; i < prs.Length; i++)
                {
                    prs[i].enabled = true;
                }
                _halo[key] = go;
                if (!_fxSpawnLogged)
                {
                    _fxSpawnLogged = true;
                    MxLog.I("宝箱光效 首个原版特效实例已生成：" + go.name + " 粒子系统=" + pss.Length + " 渲染器=" + prs.Length);
                }
                return;
            }

            if (!_fxFailed)
            {
                return; // 预制体还在异步加载中，先别放半成品上去
            }

            Sprite halo = HaloSprite();
            Sprite core = BeamSprite(false);
            Sprite glow = BeamSprite(true);
            if (halo == null || core == null || glow == null)
            {
                return;
            }
            go = new GameObject("mmxr_box_glow_" + key);
            go.transform.position = pos;
            go.transform.SetParent(_root, true);
            go.transform.localScale = Vector3.one;

            GameObject h = new GameObject("halo");
            h.transform.SetParent(go.transform, false);
            h.transform.localPosition = new Vector3(0f, HaloLift, 0f);
            SpriteRenderer hr = h.AddComponent<SpriteRenderer>();
            hr.sprite = halo;
            hr.color = new Color(HaloR, HaloG, HaloB, 0.7f);
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hr.receiveShadows = false;

            MakeBeam(go.transform, "beam_core", core, CoreW, new Color(0.28f, 0.54f, 1f, 0.92f));
            MakeBeam(go.transform, "beam_glow", glow, GlowW, new Color(0.14f, 0.32f, 0.95f, 0.55f));

            _halo[key] = go;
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
                    MxLog.W("宝箱光效 原版预制体不可用，退回 sprite 光柱");
                };
            }
            catch (System.Exception e)
            {
                _fxLoading = false;
                _fxFailed = true;
                MxLog.W("宝箱光效 Addressables 调用失败 " + e.Message);
            }
        }
        private static GameObject MakeBeam(Transform parent, string name, Sprite spr, float width, Color col)
        {
            GameObject b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.localPosition = new Vector3(0f, BeamBase, 0f);
            b.transform.localScale = new Vector3(width / (BeamPxW / BeamPPU), BeamH / (BeamPxH / BeamPPU), 1f);
            SpriteRenderer br = b.AddComponent<SpriteRenderer>();
            br.sprite = spr;
            br.color = col;
            br.sharedMaterial = BeamMat();
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            br.receiveShadows = false;
            return b;
        }

        /// <summary>
        /// 材质就走 Sprites/Default（alpha 混合、不受环境光影响）。
        /// 试过 Particles/Standard Unlit 加色：SpriteRenderer 这套顶点流配粒子 shader 会丢掉贴图的纵向
        /// alpha 渐隐，光柱变成一整块实心蓝方块，把原来的观感全毁了，所以退回纯 sprite 方案，
        /// 亮度靠 亮芯 + 外辉 两层叠加来做。
        /// </summary>
        private static Material BeamMat()
        {
            if (_beamMat != null)
            {
                return _beamMat;
            }
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null)
            {
                return null;
            }
            _beamMat = new Material(sh);
            _beamMat.hideFlags = HideFlags.HideAndDontSave;
            _beamMat.renderQueue = 3100;
            return _beamMat;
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

        private static void EnsureLight(string key, Vector3 pos, string type)
        {
            Light l;
            if (_light.TryGetValue(key, out l) && l != null)
            {
                l.enabled = true;
                return;
            }
            GameObject go = new GameObject("mmxr_box_light_" + key);
            go.transform.position = pos + new Vector3(0f, 1.1f, 0f);
            l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 13f;      // 原 6.5 m 的整两倍，远处也能看出蓝光
            l.intensity = 1.8f;
            l.color = new Color(0.45f, 0.72f, 1f);
            l.shadows = LightShadows.None;
            _light[key] = l;
        }

        private static void DisableLight(string key)
        {
            Light l;
            if (_light.TryGetValue(key, out l) && l != null)
            {
                l.enabled = false;
            }
        }

        /// <summary>不在小地图字典里了（已开箱 / 已离开区块），把光效撤干净。</summary>
        private static void Cull()
        {
            _drop.Clear();
            foreach (KeyValuePair<string, GameObject> kv in _halo)
            {
                if (!_seen.Contains(kv.Key))
                {
                    _drop.Add(kv.Key);
                }
            }
            for (int i = 0; i < _drop.Count; i++)
            {
                string key = _drop[i];
                GameObject g;
                if (_halo.TryGetValue(key, out g))
                {
                    if (g != null)
                    {
                        Object.Destroy(g);
                    }
                    _halo.Remove(key);
                }
                Light l;
                if (_light.TryGetValue(key, out l))
                {
                    if (l != null)
                    {
                        Object.Destroy(l.gameObject);
                    }
                    _light.Remove(key);
                }
            }
            _drop.Clear();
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

        private static Sprite HaloSprite()
        {
            if (_haloSprite != null)
            {
                return _haloSprite;
            }
            const int N = 64;
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t.hideFlags = HideFlags.HideAndDontSave;
            float cx = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - cx) / cx;
                    float dy = (y - cx) / cx;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (1.7f - 0.7f * a);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.Apply();
            _haloTex = t;
            _haloSprite = Sprite.Create(t, new Rect(0f, 0f, N, N), new Vector2(0.5f, 0.5f), N / HaloSize, 0, SpriteMeshType.FullRect);
            return _haloSprite;
        }

        /// <summary>细长光柱贴图：底段最亮、向上均匀衰减；soft=true 时左右做成宽软辉光。</summary>
        private static Sprite BeamSprite(bool soft)
        {
            if (soft ? _glowSprite != null : _coreSprite != null)
            {
                return soft ? _glowSprite : _coreSprite;
            }
            int W = BeamPxW;
            int H = BeamPxH;
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.hideFlags = HideFlags.HideAndDontSave;
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1);
                // 底段满亮，越往上越淡，顶端归零，整体是"从地里升起来"的调子
                float vert = Mathf.Pow(1f - v, 0.85f);
                for (int x = 0; x < W; x++)
                {
                    float dx = ((float)x - (W - 1) * 0.5f) / ((W - 1) * 0.5f);
                    float horiz;
                    if (soft)
                    {
                        // 辉光层：中间稍实，两侧按余弦衰减，边缘完全透明
                        float a = Mathf.Cos(Mathf.Clamp(dx, -1f, 1f) * Mathf.PI * 0.5f);
                        horiz = a * a * a;
                    }
                    else
                    {
                        // 亮芯层：几乎一根实线，只留 1 px 抗锯齿软边
                        horiz = Mathf.Abs(dx) < 0.55f ? 1f : Mathf.Clamp01((1f - Mathf.Abs(dx)) / 0.45f);
                    }
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, vert * horiz));
                }
            }
            t.Apply();
            Sprite spr = Sprite.Create(t, new Rect(0f, 0f, W, H), new Vector2(0.5f, 0f), BeamPPU, 0, SpriteMeshType.FullRect);
            if (soft)
            {
                _glowTex = t;
                _glowSprite = spr;
            }
            else
            {
                _coreTex = t;
                _coreSprite = spr;
            }
            return spr;
        }
    }
}













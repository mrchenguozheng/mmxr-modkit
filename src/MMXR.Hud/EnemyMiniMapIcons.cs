using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.Master;
using Mm24f.UI.Hud;
using UnityEngine;
using MMXR.Shared;
using UnityEngine.UI;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 小地图补敌人标记：复用游戏自带的 9 张小地图图标里最贴语义的两种——
    /// Boss 用 miniMapIcon_Nephtech（怪物阵营标），小怪用 miniMapIcon_PopPoint（刷新点标）。
    ///
    /// 三条硬约束（按需求来）：
    /// ① 只标最近的 24 个，超出 m_Radius/DrawScale 的一律不画；
    /// ② 不留残留：图标用固定 8 个槽位复用，插件卸载/热重载时按名字清场；
    /// ③ 不高频扫描：FindObjectsOfType 每 2 s 一次，逐帧只做位置换算。
    ///
    /// Boss 判定（数据来自 out\masterdata\enemy.json 与 wanted.json）：
    /// - 赏金首 27 只：MasterManager.Instance.Wanteds.Dict 里有这个 enemyId；
    /// - 最终 Boss 一族 10 只：MmEnemy.Param.BattleBGM == "LastBoss"；
    /// - 大体积/高血量主线 Boss：HpMax >= 50000（排除 EC9999x 那批 1000 万血的调试靶子）。
    /// </summary>
    [HarmonyPatch(typeof(MiniMapController), "UpdateOne")]
    internal static class PatchMiniMapEnemyIcons
    {
        private const int MaxIcons = 24;
        private const string IconPrefix = "mmxr_minimap_enemy";

        private static FieldInfo _fMapImage;
        private static FieldInfo _fPlayerIcon;
        private static FieldInfo _fPlayer;
        private static FieldInfo _fMini;
        private static FieldInfo _fReady;
        private static FieldInfo _fRadius;
        private static FieldInfo _fSprites;
        private static bool _fieldInit;

        private static Type _miniType;
        private static PropertyInfo _pMapScale;
        private static PropertyInfo _pDrawScale;
        private static PropertyInfo _pOfsX;
        private static PropertyInfo _pOfsY;

        private static GameObject _parent;
        private static readonly List<Image> _pool = new List<Image>(MaxIcons);
        private static readonly List<Transform> _targets = new List<Transform>(MaxIcons);
        private static readonly List<bool> _targetsBoss = new List<bool>(MaxIcons);
        private static float _nextScan;
        private static float _nextLog;
        private static int _lastLogged;
        private static int _lastLoggedBoss;
        private static Dictionary<string, int> _bossFamily;
        private static Dictionary<string, int> _familyMin;

        private static Sprite _bossSprite;
        private static Sprite _mobSprite;

        private static float _nextPaint;
        private static void Postfix(MiniMapController __instance)
        {
            if (Time.unscaledTime < _nextPaint) { return; }
            _nextPaint = Time.unscaledTime + 0.25f;
            try
            {
                Init();

                if (_fReady == null || !(bool)_fReady.GetValue(__instance))
                {
                    HideAll();
                    return;
                }

                GameObject mapImage = _fMapImage != null ? _fMapImage.GetValue(__instance) as GameObject : null;
                if (mapImage == null)
                {
                    HideAll();
                    return;
                }

                if (_parent != mapImage)
                {
                    DestroyPool();
                    _parent = mapImage;
                }

                object mini = _fMini != null ? _fMini.GetValue(__instance) : null;
                if (mini == null)
                {
                    HideAll();
                    return;
                }

                if (_miniType != mini.GetType())
                {
                    _miniType = mini.GetType();
                    _pMapScale = _miniType.GetProperty("MapScale");
                    _pDrawScale = _miniType.GetProperty("DrawScale");
                    _pOfsX = _miniType.GetProperty("Ofs_x");
                    _pOfsY = _miniType.GetProperty("Ofs_y");
                }
                if (_pMapScale == null || _pOfsX == null || _pOfsY == null)
                {
                    return;
                }

                EnsureSprites(__instance);
                if (_bossSprite == null && _mobSprite == null)
                {
                    return;
                }

                float mapScale = (float)_pMapScale.GetValue(mini);
                float drawScale = _pDrawScale != null ? (float)_pDrawScale.GetValue(mini) : 1f;
                float radius = _fRadius != null ? (float)_fRadius.GetValue(__instance) : 0f;
                float ofsX = (int)_pOfsX.GetValue(mini);
                float ofsY = (int)_pOfsY.GetValue(mini);

                RectTransform rt = mapImage.transform as RectTransform;
                if (rt == null)
                {
                    HideAll();
                    return;
                }
                float num = rt.sizeDelta.x * 0.5f - ofsX;
                float num2 = rt.sizeDelta.y * 0.5f - ofsY;

                if (Time.unscaledTime >= _nextScan)
                {
                    _nextScan = Time.unscaledTime + 2f;   // 2 s 扫一次，够用且不烧
                    Rescan(radius, drawScale);
                }

                if (Time.unscaledTime >= _nextLog)
                {
                    _nextLog = Time.unscaledTime + 30f;
                    int bossCount = 0;
                    for (int i = 0; i < _targetsBoss.Count; i++)
                    {
                        if (_targetsBoss[i])
                        {
                            bossCount++;
                        }
                    }
                    if (_targets.Count != _lastLogged || bossCount != _lastLoggedBoss)
                    {
                        _lastLogged = _targets.Count;
                        _lastLoggedBoss = bossCount;
                        MxLog.I("小地图敌人标记 数量=" + _targets.Count + " boss=" + bossCount);
                    }
                }

                for (int i = 0; i < _targets.Count && i < MaxIcons; i++)
                {
                    Transform e = _targets[i];
                    if (e == null)
                    {
                        if (i < _pool.Count && _pool[i] != null)
                        {
                            _pool[i].gameObject.SetActive(false);
                        }
                        continue;
                    }

                    Image icon = Slot(i, mapImage, _targetsBoss[i]);
                    if (icon == null)
                    {
                        continue;
                    }
                    if (!icon.gameObject.activeSelf)
                    {
                        icon.gameObject.SetActive(true);
                    }
                    icon.transform.localPosition = new Vector3(
                        -(e.position.x * mapScale + num),
                        -(e.position.z * mapScale + num2),
                        0f);
                }

                for (int i = _targets.Count; i < _pool.Count; i++)
                {
                    if (_pool[i] != null && _pool[i].gameObject.activeSelf)
                    {
                        _pool[i].gameObject.SetActive(false);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>取槽位 i 的图标；不存在就新建。Boss 与小怪共用同一张图标，只差尺寸和颜色。</summary>
        private static Image Slot(int i, GameObject mapImage, bool boss)
        {
            while (_pool.Count <= i)
            {
                _pool.Add(null);
            }
            Image img = _pool[i];
            Sprite want = _mobSprite;
            string wantName = IconPrefix + "_" + i + (boss ? "_b" : "_s");
            if (img == null)
            {
                GameObject go = new GameObject(wantName);
                go.transform.SetParent(mapImage.transform, false);
                img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = true;
                img.sprite = want;
                img.SetNativeSize();
                ApplyStyle(img, boss);
                _pool[i] = img;
            }
            else if (img.gameObject.name != wantName)
            {
                img.gameObject.name = wantName;
                img.sprite = want;
                img.SetNativeSize();
                ApplyStyle(img, boss);
            }
            if (boss)
            {
                img.transform.SetAsLastSibling();   // Boss 永远压在小怪上面
            }
            return img;
        }

        /// <summary>Boss 与小怪同图标同颜色，只差尺寸：Boss 1.35 倍，小怪 0.7 倍。</summary>
        private static void ApplyStyle(Image img, bool boss)
        {
            Outline ol = img.GetComponent<Outline>();
            if (ol != null)
            {
                ol.enabled = false;   // 不再加描边，太花
            }
            if (boss)
            {
                img.transform.localScale = new Vector3(1.35f, 1.35f, 1f);
                img.color = new Color(1f, 0.10f, 0.12f, 1f);
            }
            else
            {
                img.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
                img.color = new Color(1f, 0.10f, 0.12f, 1f);   // 与小怪/Boss 共用的亮正红
            }
        }

        /// <summary>从 MiniMapController 的 m_SpliteList 里按顺序拿现成 sprite（4=Nephtech，2=PopPoint）。</summary>
        private static void EnsureSprites(MiniMapController inst)
        {
            if (_bossSprite != null && _mobSprite != null)
            {
                return;
            }
            if (_fSprites == null)
            {
                return;
            }
            List<Sprite> list = _fSprites.GetValue(inst) as List<Sprite>;
            if (list == null || list.Count < 9)
            {
                return;
            }
            _bossSprite = list[4];
            _mobSprite = list[2];
        }

        /// <summary>每 2 s 扫一次场景敌人，取范围内最近的 8 个。</summary>
        private static void Rescan(float radius, float drawScale)
        {
            _targets.Clear();
            _targetsBoss.Clear();

            Transform player = _fPlayer != null ? _fPlayer.GetValue(MiniMapController.Instance) as Transform : null;
            float rangeSqr = float.MaxValue;
            if (player != null && radius > 0f && drawScale > 0f)
            {
                float r = radius / drawScale;
                rangeSqr = r * r;
            }

            // 敌人清单走共享缓存（1 Hz、与血条/距离同一份），这里不再自己 2 s 扫一遍
            EnemyBrain[] all = EnemyCache.All();
            List<KeyValuePair<float, int>> hits = new List<KeyValuePair<float, int>>(all.Length);
            List<Transform> cand = new List<Transform>(all.Length);
            List<bool> candBoss = new List<bool>(all.Length);

            for (int i = 0; i < all.Length; i++)
            {
                EnemyBrain brain = all[i];
                if (brain == null)
                {
                    continue;
                }
                EnemyEntity ent = brain.GetEntity();
                if (ent == null)
                {
                    continue;
                }
                MmEnemy.Param md = ent.MasterData;
                if (md == null || md.NeverBattle)
                {
                    continue;
                }
                if (ent.Hp <= 0)
                {
                    continue;
                }
                Transform t = brain.transform;
                float d = 0f;
                if (player != null)
                {
                    Vector3 delta = t.position - player.position;
                    delta.y = 0f;
                    d = delta.sqrMagnitude;
                    if (d > rangeSqr)
                    {
                        continue;
                    }
                }
                cand.Add(t);
                candBoss.Add(IsBoss(ent, md));
                hits.Add(new KeyValuePair<float, int>(d, cand.Count - 1));
            }

            hits.Sort((a, b) => a.Key.CompareTo(b.Key));
            int take = Mathf.Min(hits.Count, MaxIcons);
            for (int i = 0; i < take; i++)
            {
                int idx = hits[i].Value;
                _targets.Add(cand[idx]);
                _targetsBoss.Add(candBoss[idx]);
            }
        }

        /// <summary>Boss 判据：赏金首（本体或 oneness）/ 赏金首同模变体 / 最终 Boss BGM / 高血量主线（排除调试靶子）。</summary>
        private static bool IsBoss(EnemyEntity ent, MmEnemy.Param md)
        {
            string id = ent.EnemyId;
            if (!string.IsNullOrEmpty(id) && id.StartsWith("EC9999", StringComparison.Ordinal))
            {
                return false;
            }
            if (md.BattleBGM == "LastBoss")
            {
                return true;
            }
            try
            {
                MmWanted wanteds = Singleton<MasterManager>.Instance.Wanteds;
                if (wanteds != null)
                {
                    if (!string.IsNullOrEmpty(id) && wanteds.Dict.ContainsKey(id))
                    {
                        return true;
                    }
                    if (!string.IsNullOrEmpty(md.OnenessId) && wanteds.Dict.ContainsKey(md.OnenessId))
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }

            // 赏金首同模变体（如 Cruise Rhinope Mk.II 的 EZ525_10）：不是随从、血量不低于同族赏金首的八成
            if (_bossFamily == null)
            {
                BuildBossFamily();
            }
            if (_bossFamily != null && !md.SoNz)
            {
                int famHp;
                if (_bossFamily.TryGetValue(Family(md.AssetName), out famHp) && famHp > 0 && md.HpMax >= famHp * 0.8f)
                {
                    return true;
                }
            }
            // SoNs（ソンズ）大单位：拦路/据点首领，血量 ≥10000 的都算 Boss
            if (md.SoNz && md.HpMax >= 10000)
            {
                return true;
            }
            // 同族巨化精英：这一族里有百来血的普通型号，而它自己上万血（如 Tyrannodozer EZ096_01 对 EZ096_00）
            if (!md.SoNz && md.HpMax >= 10000 && _familyMin != null)
            {
                int minHp;
                if (_familyMin.TryGetValue(Family(md.AssetName), out minHp) && minHp > 0 && md.HpMax >= minHp * 8)
                {
                    return true;
                }
            }
            return md.HpMax >= 50000;
        }

        /// <summary>assetName 去掉最后一段 _NN 得到模型家族，例如 EZ525_10 → EZ525。</summary>
        private static string Family(string asset)
        {
            if (string.IsNullOrEmpty(asset))
            {
                return string.Empty;
            }
            int k = asset.LastIndexOf('_');
            return k > 0 ? asset.Substring(0, k) : asset;
        }

        /// <summary>一次性建表：家族 → 该家族赏金首的最高血量。</summary>
        private static void BuildBossFamily()
        {
            Dictionary<string, int> map = new Dictionary<string, int>();
            Dictionary<string, int> mins = null;
            try
            {
                MasterManager mm = Singleton<MasterManager>.Instance;
                MmWanted wanteds = mm != null ? mm.Wanteds : null;
                MmEnemy enemies = mm != null ? mm.Enemies : null;
                if (wanteds != null && enemies != null)
                {
                    foreach (KeyValuePair<string, MmWanted.Param> kv in wanteds.Dict)
                    {
                        MmEnemy.Param p;
                        if (!enemies.Dict.TryGetValue(kv.Key, out p) || p == null)
                        {
                            continue;
                        }
                        string fam = Family(p.AssetName);
                        int cur;
                        if (!map.TryGetValue(fam, out cur) || p.HpMax > cur)
                        {
                            map[fam] = p.HpMax;
                        }
                    }
                    mins = new Dictionary<string, int>();
                    foreach (KeyValuePair<string, MmEnemy.Param> kv in enemies.Dict)
                    {
                        MmEnemy.Param p = kv.Value;
                        if (p == null || p.HpMax <= 0)
                        {
                            continue;
                        }
                        string fam2 = Family(p.AssetName);
                        int cur2;
                        if (!mins.TryGetValue(fam2, out cur2) || p.HpMax < cur2)
                        {
                            mins[fam2] = p.HpMax;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            _familyMin = mins != null && mins.Count > 0 ? mins : null;
            _bossFamily = map.Count > 0 ? map : null;   // 空表说明主数据还没好，下个周期重建
        }

        private static void Init()
        {
            if (_fieldInit)
            {
                return;
            }
            _fieldInit = true;
            Type t = typeof(MiniMapController);
            _fMapImage = AccessTools.Field(t, "m_MiniMapImage");
            _fPlayerIcon = AccessTools.Field(t, "m_PlayerIcon");
            _fPlayer = AccessTools.Field(t, "m_Player");
            _fMini = AccessTools.Field(t, "m_Mini");
            _fReady = AccessTools.Field(t, "m_ready");
            _fRadius = AccessTools.Field(t, "m_Radius");
            _fSprites = AccessTools.Field(t, "m_SpliteList");
            _bossSprite = null;
            _mobSprite = null;
            PurgeSceneIcons();
        }

        /// <summary>清 scene 里所有 mmxr_minimap_enemy* 图标（热重载后旧实例建的残留）。</summary>
        private static void PurgeSceneIcons()
        {
            Image[] all = Resources.FindObjectsOfTypeAll<Image>();
            for (int i = 0; i < all.Length; i++)
            {
                Image img = all[i];
                if (img == null || img.gameObject == null)
                {
                    continue;
                }
                if (!img.gameObject.scene.IsValid())
                {
                    continue;
                }
                if (img.gameObject.name.StartsWith(IconPrefix, StringComparison.Ordinal))
                {
                    UnityEngine.Object.Destroy(img.gameObject);
                }
            }
        }

        internal static void Cleanup()
        {
            DestroyPool();
            PurgeSceneIcons();
            _parent = null;
            _targets.Clear();
            _targetsBoss.Clear();
        }

        private static void HideAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null && _pool[i].gameObject.activeSelf)
                {
                    _pool[i].gameObject.SetActive(false);
                }
            }
        }

        private static void DestroyPool()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null)
                {
                    UnityEngine.Object.Destroy(_pool[i].gameObject);
                }
            }
            _pool.Clear();
        }
    }
}

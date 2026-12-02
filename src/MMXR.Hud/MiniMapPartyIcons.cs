using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using Mm24f.UI.Hud;
using UnityEngine;
using MMXR.Shared;
using UnityEngine.UI;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 在小地图上给每辆队友车补一个朝向箭头。原版 MiniMapController 只画玩家自己那个图标
    /// （m_PlayerIcon，位置钉在地图中心，只做旋转）。
    ///
    /// 做法：克隆 m_PlayerIcon 当模板，挂到当前地图图像 m_MiniMapImage 下，
    /// 位置用原版 PosResetMapIcon 的同一套公式（-pos * MapScale - 半图偏移），
    /// 旋转沿用玩家图标的 -yaw + 180。这样队友箭头和原版图标的坐标系完全一致，
    /// 地图缩放、切层（SetLayer）、换图（ResetMiniMap）都自动跟随。
    /// </summary>
    [HarmonyPatch(typeof(MiniMapController), "UpdateOne")]
    internal static class PatchMiniMapPartyIcons
    {
        private static FieldInfo _fMapImage;
        private static FieldInfo _fPlayerIcon;
        private static FieldInfo _fPlayer;
        private static FieldInfo _fMini;
        private static FieldInfo _fReady;
        private static FieldInfo _fRadius;
        private static bool _fieldInit;

        private static readonly Dictionary<int, GameObject> _icons = new Dictionary<int, GameObject>();
        private static readonly List<Transform> _cars = new List<Transform>();
        private static readonly HashSet<int> _seen = new HashSet<int>();
        private static float _nextCountLog;
        private static int _lastLoggedCars = -1;
        private static int _lastLoggedIcons = -1;
        private static GameObject _parent;
        private static string _playerEntityId;
        private static float _nextScan;
        private static bool _snapWarned;
        private static Type _miniType;
        private static PropertyInfo _pMapScale;
        private static PropertyInfo _pDrawScale;
        private static PropertyInfo _pOfsX;
        private static PropertyInfo _pOfsY;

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

                // 换图/换层会换掉地图图像实例，旧的箭头挂在不存在的父物体上，整批重建。
                if (_parent != mapImage)
                {
                    DestroyAll();
                    _parent = mapImage;
                }

                object mini = _fMini != null ? _fMini.GetValue(__instance) : null;
                if (mini == null)
                {
                    HideAll();
                    return;
                }

                // 比例与偏移都在 MiniMapInfo 上，按原版公式换算。PropertyInfo 缓存一次，
                // 别每帧反射查三遍。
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
                    _nextScan = Time.unscaledTime + 1f;
                    Rescan();
                }

                // 原版 CheckDistance 的显示口径：超出 m_Radius / DrawScale 就不画。
                // 小地图本身有遮罩裁剪，但遮罩层级未必罩住我们这批克隆图标，自己先筛一遍。
                GameObject template = _fPlayerIcon != null ? _fPlayerIcon.GetValue(__instance) as GameObject : null;
                Transform player = _fPlayer != null ? _fPlayer.GetValue(__instance) as Transform : null;
                float rangeSqr = float.MaxValue;
                if (player != null && radius > 0f && drawScale > 0f)
                {
                    float r = radius / drawScale;
                    rangeSqr = r * r;
                }

                _seen.Clear();

                if (Time.unscaledTime >= _nextCountLog)
                {
                    _nextCountLog = Time.unscaledTime + 30f;
                    // 只在数量变化时打一条，别拿它刷日志
                    if (_cars.Count != _lastLoggedCars || _icons.Count != _lastLoggedIcons)
                    {
                        _lastLoggedCars = _cars.Count;
                        _lastLoggedIcons = _icons.Count;
                        MxLog.I("小地图图标 车=" + _cars.Count
                            + " 图标实例=" + _icons.Count);
                    }
                }

                for (int i = 0; i < _cars.Count; i++)
                {
                    Transform car = _cars[i];
                    if (car == null)
                    {
                        continue;
                    }

                    int key = car.GetInstanceID();
                    _seen.Add(key);
                    GameObject icon;
                    if (!_icons.TryGetValue(key, out icon) || icon == null)
                    {
                        if (template == null)
                        {
                            continue;
                        }
                        icon = UnityEngine.Object.Instantiate(template, mapImage.transform, false);
                        icon.name = "mmxr_minimap_party";
                        // 保持原版图标原样（不改颜色），只缩小一号
                        Image[] parts = icon.GetComponentsInChildren<Image>(true);
                        for (int k = 0; k < parts.Length; k++)
                        {
                            parts[k].raycastTarget = false;
                        }
                        icon.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
                        _icons[key] = icon;
                    }

                    bool inRange = true;
                    if (player != null && rangeSqr != float.MaxValue)
                    {
                        Vector3 delta = car.position - player.position;
                        delta.y = 0f;
                        inRange = delta.sqrMagnitude <= rangeSqr;
                    }

                    if (!inRange)
                    {
                        if (icon.activeSelf)
                        {
                            icon.SetActive(false);
                        }
                        continue;
                    }

                    icon.transform.localPosition = new Vector3(
                        -(car.position.x * mapScale + num),
                        -(car.position.z * mapScale + num2),
                        0f);
                    icon.transform.rotation = Quaternion.Euler(0f, 0f, 0f - car.rotation.eulerAngles.y + 180f);

                    if (!icon.activeSelf)
                    {
                        icon.SetActive(true);
                    }
                }

                // 这一帧没扫到的车（被换掉、卖了、场景切换）留着箭头就变成"越来越多的标记"，
                // 先把它们的图标关掉；车回来时同一个 key 还会复用这只图标。
                foreach (KeyValuePair<int, GameObject> kv in _icons)
                {
                    if (!_seen.Contains(kv.Key) && kv.Value != null && kv.Value.activeSelf)
                    {
                        kv.Value.SetActive(false);
                    }
                }
            }
            catch (Exception)
            {
            }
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
            // 热重载后静态表是空的，但上一版实例建的箭头还挂在场景里：
            // 先按名字把残留全清掉，否则每重载一次就多一套标记。
            PurgeSceneIcons();
        }

        /// <summary>把场景里所有 "mmxr_minimap_party" 物体删掉（只删场景对象，不碰资源）。</summary>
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
                if (img.gameObject.name == "mmxr_minimap_party")
                {
                    UnityEngine.Object.Destroy(img.gameObject);
                }
            }
        }

        /// <summary>插件卸载（含热重载）时由 VehiclePlugin.OnDestroy 调，别把标记留在场景里。</summary>
        internal static void Cleanup()
        {
            DestroyAll();
            PurgeSceneIcons();
            _parent = null;
            _cars.Clear();
        }

        /// <summary>
        /// 每 1 s 重扫一次场上的车：只留「有司机、不是玩家在开」的队友车。
        /// 每帧 FindObjectsOfType 太贵，车辆数量变化又是稀疏事件，1 s 足够。
        /// </summary>
        private static void Rescan()
        {
            _cars.Clear();
            _playerEntityId = null;

            try
            {
                GameManager gm = Singleton<GameManager>.Instance;
                if (gm != null)
                {
                    HumanEntity leader = gm.GetLeaderHumanEntity(considerIronbase: true);
                    if (leader != null)
                    {
                        VehicleEntity pv = leader.GetVehicle();
                        if (pv != null)
                        {
                            _playerEntityId = pv.EntityId;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            // 载具清单由 MMXR 队伍跟随 的服务给（1 Hz 扫描、两边共用），这里不再自己扫
            object snap = MxService.Fetch(MxService.WorldVehicles);
            VehicleAiInput[] all = snap as VehicleAiInput[];
            if (all == null)
            {
                // 服务没人提供或还没扫过：只报一次，别每 1 s 刷屏
                if (!_snapWarned)
                {
                    _snapWarned = true;
                    MxLog.W("小地图队友箭头：载具服务快照为空，等服务先扫一轮");
                }
                all = new VehicleAiInput[0];
            }
            else
            {
                _snapWarned = false;
            }
            for (int i = 0; i < all.Length; i++)
            {
                VehicleAiInput ai = all[i];
                if (ai == null)
                {
                    continue;
                }
                VehicleBrain brain = ai.GetComponent<VehicleBrain>();
                if (brain == null)
                {
                    continue;
                }
                VehicleEntity ent = brain.GetEntity();
                if (ent == null || ent.EntityId == _playerEntityId)
                {
                    continue;
                }
                // 只认我方车：IsOwned 是原版区分敌我载具的标记，配合司机非空，
                // 才不会把敌车和路边无主的车也标成绿色队友箭头。
                if (!ent.IsOwned || ent.GetDriver() == null)
                {
                    continue;
                }
                // HIDING 是原版的隐形态（车贴在玩家身上、物理关掉），此时不该有图标。
                if (ai.AiState == VehicleAiInput.State.HIDING)
                {
                    continue;
                }
                _cars.Add(ai.transform);
            }
        }

        private static void HideAll()
        {
            foreach (KeyValuePair<int, GameObject> kv in _icons)
            {
                if (kv.Value != null)
                {
                    kv.Value.SetActive(false);
                }
            }
        }

        private static void DestroyAll()
        {
            foreach (KeyValuePair<int, GameObject> kv in _icons)
            {
                if (kv.Value != null)
                {
                    UnityEngine.Object.Destroy(kv.Value);
                }
            }
            _icons.Clear();
        }
    }
}

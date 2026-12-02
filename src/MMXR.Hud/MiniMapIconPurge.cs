using System;
using UnityEngine;
using UnityEngine.UI;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 进场景时清掉自己留下的图标实例（热重载、重进场景后旧实例会残留）。
    ///
    /// EnemyMiniMapIcons 与 MiniMapPartyIcons 原来各写了一份一模一样的实现——都是
    /// Resources.FindObjectsOfTypeAll&lt;Image&gt;() 全量搜一遍场景，只是筛法不同。
    /// 合并到这里，实现只有一份；两边仍按自己的时机各调一次（敌人/队友的生命周期不同步，
    /// 不合并成一次调用，免得互相拆掉对方正在用的实例）。
    /// 只在场景切换时触发，不影响帧率。
    /// </summary>
    internal static class MiniMapIconPurge
    {
        /// <summary>按名字前缀清（敌人图标 mmxr_minimap_enemy*）。</summary>
        public static void ByPrefix(string prefix)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return;
            }
            Purge(delegate (string name) { return name.StartsWith(prefix, StringComparison.Ordinal); });
        }

        /// <summary>按精确名字清（队友图标 mmxr_minimap_party）。</summary>
        public static void ByExactName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }
            Purge(delegate (string n) { return n == name; });
        }

        private static void Purge(Func<string, bool> match)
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
                if (match(img.gameObject.name))
                {
                    UnityEngine.Object.Destroy(img.gameObject);
                }
            }
        }
    }
}

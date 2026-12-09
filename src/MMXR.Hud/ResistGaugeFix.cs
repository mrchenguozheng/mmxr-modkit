using System;
using System.Reflection;
using HarmonyLib;
using Mm24f.Character;
using Mm24f.UI;
using Mm24f.UI.MainMenu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MMXR.Shared;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 敌人信息面板的 5 根属性条，原版只画得动负抗性：
    /// <c>SetGaugeFill</c> 把值 Clamp 到 [-100, 0]，正抗性（抵抗 / 吸收）一律压成 0，
    /// 条是空的；<c>_gaugeTextStrong/Weak</c> 两个文本从头到尾没赋过 text，所以也没有数字。
    /// 结果就是「抗性 150 的怪」和「抗性 0 的怪」在面板上长得一模一样。
    ///
    /// 这里在原方法跑完之后重画：按绝对值画条，文字写成「属性 + 类别」——
    /// 火吸 150（吸收回血）/ 火抗 30（减伤）/ 火弱 -45（易伤）/ 火平（抗性 0，伤害全额）。
    /// 不靠颜色承载信息，色盲或换配色都不影响判读；不动 prefab、不动布局。
    /// </summary>
    [HarmonyPatch(typeof(ActionMenuInformation), "SetGaugeFill")]
    internal static class PatchResistGaugeFill
    {
        private const float Absorb = 100f;

        /// <summary>五根条的属性顺序，跟 prefab 里 _gaugeBlue / _iconBlue 的数组下标一致。</summary>
        private static readonly string[] Elements = { "火", "电", "音", "冷", "光" };

        private static FieldInfo _blueField;

        private static void Postfix(ActionMenuInformation __instance, Image imageBlue, Image imageRed,
            TextMeshProUGUI textBlue, TextMeshProUGUI textRed, Image iconBlue, Image iconRed, float gaugeValue)
        {
            try
            {
                if (imageBlue == null)
                {
                    return;
                }

                string label = Label(ElementOf(__instance, imageBlue), gaugeValue);
                Color color = UiUtils.GetImageColor(UiUtils.ColorType.NORMAL);

                float fill = Mathf.Clamp01(Mathf.Abs(gaugeValue) / Absorb);
                imageBlue.fillAmount = fill;
                imageBlue.enabled = true;
                imageBlue.color = color;

                if (imageRed != null)
                {
                    imageRed.enabled = false;
                }
                if (iconBlue != null)
                {
                    iconBlue.enabled = true;
                    iconBlue.color = color;
                }
                if (iconRed != null)
                {
                    iconRed.enabled = false;
                }
                if (textBlue != null)
                {
                    StripLocalize(textBlue);
                    textBlue.enabled = true;
                    textBlue.color = color;
                    textBlue.text = label;
                }
                if (textRed != null)
                {
                    textRed.enabled = false;
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 摘掉同物体上的 <see cref="LocalizeText"/>：它会在 Start 里按 prefab 的 _msgid
        /// 把文字写成静态标签（「火焰」「光束」…），覆盖我们算出来的「火弱-80」「物 12」。
        /// 先禁用再销毁，赶在它 Start 之前生效。
        /// </summary>
        internal static void StripLocalize(Component target)
        {
            if (target == null)
            {
                return;
            }
            MonoBehaviour[] all = target.GetComponents<MonoBehaviour>();
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb != null && mb.GetType().Name == "LocalizeText")
                {
                    mb.enabled = false;
                    UnityEngine.Object.Destroy(mb);
                }
            }
        }

        /// <summary>按 Image 引用反查它是第几根条，取对应属性字。查不到就退回「?」。</summary>
        private static string ElementOf(ActionMenuInformation instance, Image image)
        {
            try
            {
                if (_blueField == null)
                {
                    _blueField = AccessTools.Field(typeof(ActionMenuInformation), "_gaugeBlue");
                }
                Image[] arr = _blueField == null ? null : _blueField.GetValue(instance) as Image[];
                if (arr != null)
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        if (ReferenceEquals(arr[i], image))
                        {
                            return Elements[Mathf.Clamp(i, 0, Elements.Length - 1)];
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return "?";
        }

        /// <summary>
        /// 「属性字 + 类别字 + 数值」：吸 = 吸收回血（≥100）、抗 = 减伤（1~99）、弱 = 易伤（负数）。
        /// 抗性 0 返回空串 —— 空着就是「没修正」，不写字比写「平」更干净。
        /// </summary>
        internal static string Label(string element, float value)
        {
            if (value >= Absorb)
            {
                return element + "吸" + Format(value);
            }
            if (value > 0.5f)
            {
                return element + "抗" + Format(value);
            }
            if (value < -0.5f)
            {
                return element + "弱" + Format(value);
            }
            return string.Empty;
        }

        private static string Format(float value)
        {
            return Mathf.RoundToInt(value).ToString();
        }
    }

    /// <summary>
    /// 原版抗性条只有 5 根（火 / 电 / 音 / 冷 / 光束），物理没位置放。
    /// 但物理恰恰是大多数怪的分水岭（拿非琳之牆 0、其余变体 100），
    /// 所以在 Resist 那组条的最后一行下面再挂一行文字，只显示「物 + 类别 + 数值」。
    /// 行是从第 5 根条的文字框克隆的，字体、字号、对齐都跟原生那五根一致；
    /// 抗性 0 时 Label 返回空串，这一行就空着，不写「平」。
    /// </summary>
    [HarmonyPatch(typeof(ActionMenuInformation), "Initialize",
        new Type[] { typeof(EnemyEntity), typeof(EnemyBrain) })]
    internal static class PatchEnemyPhysicalResist
    {
        private const string LineName = "MMXR_PhysResistLine";
        private const float RowHeight = 41.6f;

        private static FieldInfo _textField;

        private static void Postfix(ActionMenuInformation __instance, EnemyEntity enemyEntity)
        {
            try
            {
                if (__instance == null || enemyEntity == null || enemyEntity.MasterData == null)
                {
                    return;
                }
                string label = PatchResistGaugeFill.Label("物", enemyEntity.MasterData.PhysicalResistance);
                TextMeshProUGUI line = EnsureLine(__instance);
                if (line != null)
                {
                    line.text = label;
                }
            }
            catch (Exception)
            {
            }
        }

        private static TextMeshProUGUI EnsureLine(ActionMenuInformation instance)
        {
            Transform resist = instance.transform.Find("Information02/Resist");
            if (resist == null)
            {
                return null;
            }
            Transform found = resist.Find(LineName);
            if (found != null)
            {
                return found.GetComponent<TextMeshProUGUI>();
            }

            if (_textField == null)
            {
                _textField = AccessTools.Field(typeof(ActionMenuInformation), "_gaugeTextStrong");
            }
            TextMeshProUGUI[] texts = _textField == null
                ? null
                : _textField.GetValue(instance) as TextMeshProUGUI[];
            if (texts == null || texts.Length == 0 || texts[texts.Length - 1] == null)
            {
                return null;
            }
            TextMeshProUGUI template = texts[texts.Length - 1];
            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, resist, false);
            clone.name = LineName;
            TextMeshProUGUI line = clone.GetComponent<TextMeshProUGUI>();
            if (line == null)
            {
                UnityEngine.Object.Destroy(clone);
                return null;
            }
            line.raycastTarget = false;
            // 模板那行的文字是 LocalizeText 按 _msgid 写进去的（光束那行就是「光束」），
            // 组件被一起克隆过来，下一帧 Start 会把我们算的「物 12」覆盖回 key 文本，
            // 面板上就多出一行「光束」。这里把它摘掉，只留我们自己赋值的那个 TMP。
            PatchResistGaugeFill.StripLocalize(line);
            RectTransform src = template.rectTransform;
            RectTransform rt = line.rectTransform;
            // 行距不写死像素：直接量第 4、5 根条的世界坐标差，克隆行再往下挪同样一段。
            // 世界坐标差里已经含 CanvasScaler 的当前缩放，1920×1080 / 2560×1440 / 超宽屏
            // 都是同一段相对距离，不会因为换分辨率错位或叠行。
            Vector3 step;
            if (texts.Length >= 2 && texts[texts.Length - 2] != null)
            {
                step = texts[texts.Length - 1].rectTransform.position
                       - texts[texts.Length - 2].rectTransform.position;
            }
            else
            {
                step = new Vector3(0f, -src.lossyScale.y * RowHeight, 0f);
            }
            rt.position = src.position + step;
            return line;
        }
    }
}

using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace MMXR.BootSkip
{
    /// <summary>
    /// 开场企业 Logo（KADOKAWA / 24frame）是一段 Animator 演出，
    /// 它自己支持跳过：把 SKIP 布尔打开，动画就会直接过渡到 Out 状态。
    /// </summary>
    [BepInPlugin("mmxr.bootskip", "Boot Skip", "0.1.0")]
    public class Plugin : BaseUnityPlugin
    {
        private ManualLogSource _log;
        private float _next;
        private bool _kadokawaSkipped;
        private bool _frame24Skipped;
        private bool _endSet;
        private Type _type;

        private void Awake()
        {
            _log = Logger;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) { return; }
            _next = Time.unscaledTime + 0.4f;

            if (_type == null) { _type = FindType("Mm24f.UI.CompanyLogo"); }
            if (_type == null) { return; }

            // AppInitializer 和 Load() 都用 CompanyLogo.IsEnd() 卡着不往下走，
            // 这个值只在 Exec 协程末尾才置 true，所以直接替它置上，正式启动流程照常继续。
            if (!_endSet) { _endSet = ForceEnd(); }

            var inst = UnityEngine.Object.FindObjectOfType(_type);
            if (inst == null) { return; }

            if (!_titleJumped) { TryJumpTitle(); }

            if (inst == null) { return; }

            if (!_visualHidden) { _visualHidden = HideVisual(inst); }
            if (!_kadokawaSkipped) { _kadokawaSkipped = Skip(inst, "_anim_kadokawa", "kadokawa"); }
            if (!_frame24Skipped) { _frame24Skipped = Skip(inst, "_anim_24frame", "24frame"); }
        }

        private bool _visualHidden;

        /// <summary>
        /// 光把逻辑放行不够，logo 的画布还在屏幕上播完才卸载。
        /// 直接把它的画布和渲染器关掉，画面立刻消失。
        /// </summary>
        private bool HideVisual(UnityEngine.Object inst)
        {
            var comp = inst as Component;
            if (comp == null) { return false; }

            int hit = 0;
            foreach (var fname in new[] { "_anim_base", "_anim_kadokawa", "_anim_24frame" })
            {
                var f = _type.GetField(fname, BindingFlags.Instance | BindingFlags.NonPublic);
                var a = f == null ? null : f.GetValue(inst) as Animator;
                if (a == null) { continue; }

                _log.LogInfo("anim " + fname + " @ " + PathOf(a.transform) + " kids=" + a.transform.childCount);

                foreach (var g in a.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) { g.enabled = false; hit++; }
                foreach (var r in a.GetComponentsInChildren<Renderer>(true)) { r.enabled = false; hit++; }
            }

            _log.LogInfo("logo visuals hidden: hit=" + hit);

            // Canvas/CompanyLogo 就是整块 Logo 的宿主，直接停掉这棵子树，
            // 动画再怎么改 alpha/scale 也拉不回来
            var baseField = _type.GetField("_anim_base", BindingFlags.Instance | BindingFlags.NonPublic);
            var baseAnim = baseField == null ? null : baseField.GetValue(inst) as Animator;
            if (baseAnim != null && baseAnim.gameObject.activeSelf)
            {
                baseAnim.gameObject.SetActive(false);
                _log.LogInfo("logo root disabled: " + PathOf(baseAnim.transform));
            }

            return hit > 0;
        }

        private static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) { sb.Insert(0, p.name + "/"); }
            return sb.ToString();
        }

        private bool ForceEnd()
        {
            var f = _type.GetField("_end", BindingFlags.Static | BindingFlags.NonPublic);
            if (f == null) { _log.LogWarning("no _end field"); return false; }

            f.SetValue(null, true);
            _log.LogInfo("logo end flag forced, boot continues");
            return true;
        }

        private bool Skip(UnityEngine.Object inst, string field, string label)
        {
            var f = _type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            var anim = f == null ? null : f.GetValue(inst) as Animator;
            if (anim == null) { return false; }

            // 动画还没进到正式的 InOut 状态时不设，避免状态机被空状态吃掉
            var st = anim.GetCurrentAnimatorStateInfo(0);
            if (!st.IsName("CompanyLogoInOut") && st.length <= 0f) { return false; }

            anim.SetBool("SKIP", true);
            _log.LogInfo("logo skip: " + label);
            return true;
        }

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = asm.GetType(fullName, false); } catch { }
                if (t != null) { return t; }
            }
            return null;
        }
    }
}

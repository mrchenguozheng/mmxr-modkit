using Mm24f.Character;
using Mm24f.Core;
using Mm24f.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MMXR.Vehicle
{
    /// <summary>
    /// 只修正“常驻距离”克隆出来的 AimViewMarker。
    ///
    /// 原版 AimViewMarker.UpdatePosition() 固定用 ReferenceHelper.HitLocatorPosition，
    /// 也就是敌人层级里的 root/offset/hip/__HIT：比机体根节点高约 1.6m。
    /// 目标倒地或半埋时，这个 hip 点会明显浮在机体上方。
    ///
    /// 炮镜里的原版 marker 不动，只在本组件所在的克隆上，等 AimViewMarker 的
    /// LateUpdate 跑完后再把 marker 挪到目标根节点。执行顺序设成 1000，
    /// 保证晚于默认顺序的 AimViewMarker。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    internal sealed class MarkerAnchorFix : MonoBehaviour
    {
        private AimViewMarker _marker;
        private EnemyBrain _target;

        internal void Bind(AimViewMarker marker, EnemyBrain target)
        {
            _marker = marker;
            _target = target;
            HideDiamond(marker);
        }

        /// <summary>
        /// 常驻版本只保留距离数字：把 AimViewMarker 自带的菱形 Image 全部关掉。
        /// 只作用于本克隆，炮镜里的原版 marker 不受影响。
        /// </summary>
        private static void HideDiamond(AimViewMarker marker)
        {
            try
            {
                Image[] images = marker.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < images.Length; i++)
                {
                    if (images[i] != null)
                    {
                        images[i].enabled = false;
                    }
                }
            }
            catch (System.Exception)
            {
            }
        }

        private void LateUpdate()
        {
            if (_marker == null || _target == null || !_target.isActiveAndEnabled)
            {
                return;
            }

            CamController cc = Singleton<CamController>.Instance;
            Camera cam = cc != null ? cc.Camera : null;
            PerspectiveCanvas canvas = Singleton<PerspectiveCanvas>.Instance;
            if (cam == null || canvas == null)
            {
                return;
            }

            Vector3 sp = cam.WorldToScreenPoint(_target.transform.position);
            if (sp.z <= 0f)
            {
                return;
            }

            Camera uiCam = canvas.UiCameraController != null
                ? canvas.UiCameraController.GetComponent<Camera>()
                : null;
            if (uiCam == null)
            {
                return;
            }

            RectTransform rt = _marker.transform as RectTransform;
            if (rt == null)
            {
                return;
            }

            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    (RectTransform)canvas.transform, sp, uiCam, out local))
            {
                rt.localPosition = local;
            }
        }
    }
}

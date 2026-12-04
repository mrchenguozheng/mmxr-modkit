using System;
using MMXR.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MMXR.TitleCamera
{
    /// <summary>
    /// 标题画面把「战车 + 两个角色 + 狗」整体慢慢自转，相机和背景全部保持原样。
    ///
    /// 标题的远景不是天空盒，是一块贴图板（title_bg，MeshFilter + MeshRenderer）加地面 Plane，
    /// 尺寸只够原机位那个角度：相机一偏、一后退就会露出板子边缘和纯色空区。所以只转物体，
    /// 背景板、地面、灯光、沙尘粒子都不动。
    ///
    /// 转的是 title_work_tank 的父节点（根级的 GameObject），但绕的是车自身的世界位置：
    /// 那层父节点的原点离车身好几米，直接绕它转会画一个大圈把车甩出画面。
    /// 车身带 Rigidbody 和六只 WheelCollider，转父节点等于整体搬运，比直接扭刚体稳。
    /// </summary>
    internal static class TitleSpin
    {
        private const string TitleScene = "Title";

        private static bool _inTitle;
        private static bool _engaged;
        private static Transform _rig;
        private static Transform _tank;
        private static Vector3 _basePos;
        private static Quaternion _baseRot;
        private static Vector3 _tankPos;
        private static float _yaw;
        private static float _armAt;
        private static float _logAt;
        private static bool _driftLogged;

        internal static bool On
        {
            get { return MxTuning.Get("TitleSpin", 1f) >= 0.5f; }
        }

        internal static void Poll()
        {
            bool inTitle = SceneManager.GetActiveScene().name == TitleScene;
            if (inTitle && !_inTitle)
            {
                _inTitle = true;
                // 刚切场景那两秒物体还在落地摆位，等稳了再接管
                _armAt = Time.unscaledTime + 2.5f;
                _driftLogged = false;
            }
            else if (!inTitle && _inTitle)
            {
                _inTitle = false;
                Disengage();
            }

            if (!_inTitle)
            {
                return;
            }

            if (!On)
            {
                Disengage();
                return;
            }

            if (!_engaged && Time.unscaledTime >= _armAt)
            {
                Engage();
            }

            if (_engaged)
            {
                Tick();
            }
        }

        private static void Engage()
        {
            GameObject tank = GameObject.Find("title_work_tank");
            if (tank == null)
            {
                tank = GameObject.Find("GameObject");
            }
            if (tank == null)
            {
                return;
            }

            _tank = tank.transform;
            Transform parent = tank.transform.parent;
            _rig = parent != null ? parent : tank.transform;
            _basePos = _rig.position;
            _baseRot = _rig.rotation;
            _tankPos = _tank.position;
            _yaw = 0f;
            _engaged = true;
            MxLog.I("标题转台：接管 " + _rig.name + "（战车 " + _tank.name + "），车位置=" + _tankPos.ToString("0.00"));
        }

        private static void Tick()
        {
            if (_rig == null)
            {
                _engaged = false;
                return;
            }

            float speed = MxTuning.Get("TitleSpinDegPerSec", 2f);
            _yaw += speed * Time.deltaTime;

            // 绕车自身的世界位置转，并反向补偿父节点的位置偏移，车才是原地打转
            Quaternion delta = Quaternion.AngleAxis(_yaw, Vector3.up);
            _rig.rotation = delta * _baseRot;
            _rig.position = _tankPos + delta * (_basePos - _tankPos);

            if (!_driftLogged && _tank != null && Mathf.Abs(_tank.position.y - _tankPos.y) > 0.3f)
            {
                _driftLogged = true;
                MxLog.W("标题转台：车身高度在变，从 " + _tankPos.y.ToString("0.00") + " 到 " + _tank.position.y.ToString("0.00"));
            }

            if (Time.unscaledTime >= _logAt)
            {
                _logAt = Time.unscaledTime + 15f;
                MxLog.D("标题转台：yaw=" + (_yaw % 360f).ToString("0.0")
                    + " 车身=" + (_tank != null ? _tank.position.ToString("0.00") : "?"));
            }
        }

        private static void Disengage()
        {
            if (!_engaged)
            {
                return;
            }

            if (_rig != null)
            {
                _rig.position = _basePos;
                _rig.rotation = _baseRot;
            }

            _engaged = false;
            _rig = null;
            _tank = null;
            MxLog.I("标题转台：退出，姿态还原");
        }
    }
}

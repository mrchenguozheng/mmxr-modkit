"""检查 bundle 里的缩放对象与碰撞体尺寸，判定模型的游戏内真实尺寸。

用法：python mesh_probe.py <bundle 路径>
"""
import sys

import UnityPy

path = sys.argv[1]
env = UnityPy.load(path)

print("== %s" % path.rsplit("\\", 1)[-1])

for obj in env.objects:
    if obj.type.name == "Transform":
        try:
            t = obj.read()
            s = t.m_LocalScale
            if abs(s.x - 1) > 1e-3 or abs(s.y - 1) > 1e-3 or abs(s.z - 1) > 1e-3:
                go = t.m_GameObject.read()
                print("  scale != 1: %-34s (%.2f, %.2f, %.2f)" % (go.m_Name, s.x, s.y, s.z))
        except Exception:
            pass

for obj in env.objects:
    if obj.type.name in ("BoxCollider", "MeshCollider", "CapsuleCollider"):
        try:
            c = obj.read()
            go = c.m_GameObject.read()
            size = getattr(c, "m_Size", None)
            if size is None:
                bs = getattr(c, "m_Bounds", None)
                size = None if bs is None else bs.m_Size
            if size is None:
                print("  %s on %s (无 size 字段)" % (obj.type.name, go.m_Name))
            else:
                print("  %s on %-30s size=(%.2f, %.2f, %.2f)" % (obj.type.name, go.m_Name, size.x, size.y, size.z))
        except Exception:
            pass

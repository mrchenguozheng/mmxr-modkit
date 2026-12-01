"""检查 bundle 里 Transform 的局部缩放，确认模型是否被整体缩放。

用法：python mesh_scale.py <bundle 路径>
"""
import sys

import UnityPy

path = sys.argv[1]
env = UnityPy.load(path)

n = 0
odd = []
for obj in env.objects:
    if obj.type.name != "Transform":
        continue
    try:
        t = obj.read()
        s = t.m_LocalScale
        n += 1
        if abs(s.x - 1) > 1e-3 or abs(s.y - 1) > 1e-3 or abs(s.z - 1) > 1e-3:
            odd.append((getattr(t, "m_Name", "?"), (s.x, s.y, s.z)))
    except Exception:
        pass

print("%s  共 %d 个 Transform" % (path.rsplit("\\", 1)[-1], n))
if not odd:
    print("  全部缩放为 1 —— 网格尺寸即游戏内米制尺寸")
else:
    print("  非 1 缩放 %d 个：" % len(odd))
    for name, s in odd[:15]:
        print("    %-30s %s" % (name, s))

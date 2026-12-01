"""读载具 bundle 里所有 Mesh 的局部包围盒，合并出整车尺寸（单位即米，Unity 1 unit = 1 m）。

用法：python mesh_aabb.py <bundle 或目录>
"""
import os
import sys

import UnityPy


def dump(path):
    env = UnityPy.load(path)
    lo = [1e9, 1e9, 1e9]
    hi = [-1e9, -1e9, -1e9]
    found = False
    for obj in env.objects:
        if obj.type.name != "Mesh":
            continue
        try:
            m = obj.read()
            aabb = getattr(m, "m_LocalAABB", None)
            if aabb is None:
                continue
            c = aabb.m_Center
            e = aabb.m_Extent
            found = True
            for i, (ci, ei) in enumerate(((c.x, e.x), (c.y, e.y), (c.z, e.z))):
                lo[i] = min(lo[i], ci - ei)
                hi[i] = max(hi[i], ci + ei)
        except Exception:
            pass
    name = os.path.basename(path)
    if not found:
        print("  %-52s 无 Mesh" % name)
        return
    size = [hi[i] - lo[i] for i in range(3)]
    print("  %-52s 宽%.2f 高%.2f 长%.2f (单位米)" % (name, size[0], size[1], size[2]))


target = sys.argv[1]
if os.path.isdir(target):
    for f in sorted(os.listdir(target)):
        if f.endswith(".bundle"):
            dump(os.path.join(target, f))
else:
    dump(target)

"""列出 Unity AssetBundle 里的对象类型与网格名。

用法：python list_bundle.py <bundle 路径>
"""
import collections
import sys

import UnityPy

path = sys.argv[1]
env = UnityPy.load(path)

counts = collections.Counter()
meshes = []
skinned = []
for obj in env.objects:
    t = obj.type.name
    counts[t] += 1
    if t == "Mesh":
        try:
            d = obj.read()
            vc = 0
            try:
                vc = d.m_VertexData.m_VertexCount
            except Exception:
                pass
            meshes.append((getattr(d, "m_Name", "?"), vc))
        except Exception as e:
            meshes.append(("<read failed: %s>" % e, 0))
    elif t == "SkinnedMeshRenderer":
        try:
            d = obj.read()
            skinned.append(getattr(d, "m_Name", "?"))
        except Exception:
            pass

print("== %s" % path)
for k, v in counts.most_common():
    print("  %-24s %d" % (k, v))
print("Mesh: %d 件" % len(meshes))
for name, vc in meshes[:60]:
    print("    %-40s verts=%s" % (name, vc))
if skinned:
    print("SkinnedMeshRenderer: %d" % len(skinned))
    for n in skinned[:20]:
        print("    %s" % n)

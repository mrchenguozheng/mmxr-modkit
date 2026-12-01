"""把指定 bundle 里的 Mesh 导成 OBJ，验证导出链路可用。

用法：python export_bundle_meshes.py <bundle 路径> <输出目录> [名字过滤]
"""
import os
import sys

import UnityPy

path = sys.argv[1]
outdir = sys.argv[2]
filt = sys.argv[3] if len(sys.argv) > 3 else ""

os.makedirs(outdir, exist_ok=True)
env = UnityPy.load(path)

written = 0
for obj in env.objects:
    if obj.type.name != "Mesh":
        continue
    d = obj.read()
    name = getattr(d, "m_Name", "mesh%d" % obj.path_id)
    if filt and filt not in name:
        continue
    try:
        text = d.export()
    except Exception as e:
        print("  ! %s 导出失败: %s" % (name, e))
        continue
    if not text:
        print("  ! %s 返回空内容" % name)
        continue
    dst = os.path.join(outdir, "%s.obj" % name)
    with open(dst, "w", encoding="utf-8") as f:
        f.write(text)
    written += 1
    print("  -> %s (%d 字节)" % (dst, os.path.getsize(dst)))

print("共导出 %d 个 Mesh" % written)

"""从游戏包里导出立绘原图当底版：python tools/portrait_export.py <通配> <输出目录>

只覆盖存放在 defaultlocalgroup_assets_portrait.bundle 里的大立绘（S_PC* / S_Dog*）。
菜单里的小头像、BustUp 由游戏运行时拼图集，包里没有独立 Sprite，只有尺寸表可查。
"""
import fnmatch
import os
import re
import sys

import UnityPy

AA = r"C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64"
BUNDLE = os.path.join(AA, "defaultlocalgroup_assets_portrait.bundle")


def main():
    if len(sys.argv) < 3:
        print("usage: portrait_export.py <pattern> <outdir>", file=sys.stderr)
        return 2
    pattern = sys.argv[1]
    outdir = sys.argv[2]
    os.makedirs(outdir, exist_ok=True)
    env = UnityPy.load(BUNDLE)
    n = 0
    for obj in env.objects:
        if obj.type.name != "Sprite":
            continue
        d = obj.read()
        name = d.m_Name or ""
        if not fnmatch.fnmatch(name.lower(), pattern.lower()):
            continue
        img = d.image
        path = os.path.join(outdir, name + ".png")
        img.save(path)
        r = d.m_Rect
        print(f"{name}\t{int(r.width)}x{int(r.height)}\t{path}")
        n += 1
    print(f"# exported {n}", file=sys.stderr)
    return 0 if n else 1


if __name__ == "__main__":
    sys.exit(main())

"""导出 ControllerSteam 系列：贴图本身 + 由 Sprite 反查到的底图。

用法：python export_keystrip.py <resources.assets> <输出目录>
"""
import os
import sys

import UnityPy

src = sys.argv[1]
out = sys.argv[2]
os.makedirs(out, exist_ok=True)

env = UnityPy.load(src)
saved = {}


def save_tex(tex_obj, tag):
    try:
        d = tex_obj.read()
    except Exception as e:
        print("读取失败 %s: %s" % (tag, e))
        return
    name = getattr(d, "m_Name", "?")
    if name in saved:
        print("已导出过 %s" % name)
        return
    path = os.path.join(out, "%s.png" % name)
    img = d.image
    if img is None:
        print("贴图 %-32s 解码失败" % name)
        return
    img.save(path)
    saved[name] = path
    print("%-34s %dx%d -> %s" % (tag + " " + name, d.m_Width, d.m_Height, path))


for obj in env.objects:
    if obj.type.name == "Texture2D":
        d = obj.read()
        if "ControllerSteam" in getattr(d, "m_Name", ""):
            save_tex(obj, "Texture2D")
    elif obj.type.name == "Sprite":
        d = obj.read()
        name = getattr(d, "m_Name", "")
        if "ControllerSteam" not in name:
            continue
        try:
            tex = d.m_RD.texture
            if tex is not None:
                save_tex(tex, "Sprite[%s] ->" % name)
            else:
                print("Sprite %s 没有贴图引用" % name)
        except Exception as e:
            print("Sprite %s 反查贴图失败: %s" % (name, e))
print("共导出 %d 张" % len(saved))

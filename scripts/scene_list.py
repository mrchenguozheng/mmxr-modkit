"""读 globalgamemanagers 的 BuildSettings，输出 level 序号 -> 场景名映射。"""
import sys
import UnityPy

env = UnityPy.load(sys.argv[1])
for obj in env.objects:
    if obj.type.name != "BuildSettings":
        continue
    try:
        tree = obj.read_typetree()
    except Exception as e:
        print("typetree failed:", e)
        print("raw len:", len(obj.get_raw_data()))
        sys.exit(1)
    scenes = tree.get("scenes") or []
    print("scenes:", len(scenes))
    for i, s in enumerate(scenes):
        print("%-4d %s" % (i, s))

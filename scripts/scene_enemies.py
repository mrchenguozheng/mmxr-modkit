"""统计每个场景 level 文件里的 EnemySpawner 数量，输出「哪张地图没有敌人」。

用法: python scripts\\scene_enemies.py <DataDir>
"""
import sys, os, re
import UnityPy

DATADIR = sys.argv[1]
GGM = os.path.join(DATADIR, "globalgamemanagers")

names = []
env = UnityPy.load(GGM)
for obj in env.objects:
    if obj.type.name == "BuildSettings":
        tree = obj.read_typetree()
        names = list(tree.get("scenes") or [])

TARGET = "EnemySpawner"


def count_spawners(level_path):
    env = UnityPy.load(level_path)
    scripts = {}
    for obj in env.objects:
        if obj.type.name == "MonoScript":
            try:
                d = obj.read()
                scripts[obj.path_id] = d.m_ClassName
            except Exception:
                pass
    hits = 0
    other = {}
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        try:
            raw = obj.read()
            fid = raw.m_Script.file_id
        except Exception:
            continue
        cls = scripts.get(fid, "?")
        if cls == TARGET:
            hits += 1
        elif cls.startswith("Enemy"):
            other[cls] = other.get(cls, 0) + 1
    return hits, other


rows = []
for i, sc in enumerate(names):
    if not sc.endswith("_enemy.unity"):
        continue
    mapid = re.sub(r".*/", "", sc).replace("_enemy.unity", "")
    p = os.path.join(DATADIR, "level%d" % i)
    if not os.path.exists(p):
        continue
    n, other = count_spawners(p)
    rows.append((mapid, n, other))

print("%-6s %-8s %s" % ("map", "spawners", "other Enemy* scripts"))
for mapid, n, other in rows:
    extra = ", ".join("%s=%d" % (k, v) for k, v in sorted(other.items()))
    print("%-6s %-8d %s" % (mapid, n, extra))

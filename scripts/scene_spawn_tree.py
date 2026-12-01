"""每个地图场景里 enemySpawners 容器的数量与子对象（刷怪点）总数。

用法: python scripts\\scene_spawn_tree.py <DataDir>
坑: UnityPy 的 PPtr 用 .path_id，不是 .file_id，写错会让异常被吞成 0。
"""
import sys, os, re, collections
import UnityPy

DATADIR = sys.argv[1]
env = UnityPy.load(os.path.join(DATADIR, "globalgamemanagers"))
names = []
for obj in env.objects:
    if obj.type.name == "BuildSettings":
        names = list(obj.read_typetree().get("scenes") or [])


def scan(level_path):
    env = UnityPy.load(level_path)
    go = {}
    for obj in env.objects:
        if obj.type.name == "GameObject":
            try:
                go[obj.path_id] = obj.read().m_Name
            except Exception:
                pass
    tr = {}
    for obj in env.objects:
        if obj.type.name != "Transform":
            continue
        d = obj.read()
        tr[obj.path_id] = (d.m_GameObject.path_id, d.m_Father.path_id, [c.path_id for c in d.m_Children])

    out = {}
    for tag in ("enemySpawners", "eventEnemySpawners"):
        conts = [pid for pid, v in tr.items() if v[0] and go.get(v[0]) == tag]
        kids = sum(len(tr[c][2]) for c in conts if c in tr)
        out[tag] = (len(conts), kids)
    return out, len(go)


print("%-6s %-18s %-18s %s" % ("map", "enemySpawners(cont/pts)", "eventSpawners(cont/pts)", "GameObjects"))
for i, sc in enumerate(names):
    if not sc.endswith("_enemy.unity"):
        continue
    mapid = sc.split("/")[-1].replace("_enemy.unity", "")
    p = os.path.join(DATADIR, "level%d" % i)
    if not os.path.exists(p):
        continue
    out, ngo = scan(p)
    print("%-6s %-18s %-18s %d" % (
        mapid,
        "%d / %d" % out["enemySpawners"],
        "%d / %d" % out["eventEnemySpawners"],
        ngo))

"""诊断：看 level26(Z01_enemy) 的对象构成、MonoScript 读取情况、GameObject 名字分布。"""
import sys, collections
import UnityPy

p = sys.argv[1]
env = UnityPy.load(p)

scripts = {}
n_ms = 0
for obj in env.objects:
    if obj.type.name == "MonoScript":
        n_ms += 1
        try:
            d = obj.read()
            scripts[obj.path_id] = "%s/%s" % (d.m_ClassNamespace, d.m_ClassName)
        except Exception as e:
            scripts[obj.path_id] = "ERR:%s" % e

print("MonoScript objects:", n_ms, " readable:", sum(1 for v in scripts.values() if not str(v).startswith("ERR")))

names = collections.Counter()
comp_to_go = {}
for obj in env.objects:
    if obj.type.name == "GameObject":
        try:
            names[obj.read().m_Name] += 1
        except Exception:
            pass
print("GameObjects:", sum(names.values()))
for k, v in names.most_common(15):
    print("   %-40s %d" % (k, v))

print("names containing spawn:", [k for k in names if "spawn" in k.lower()][:10])

# 尝试读 MonoBehaviour
ok = 0
cls_counter = collections.Counter()
for obj in env.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    try:
        d = obj.read()
        fid = d.m_Script.file_id
        cls_counter[scripts.get(fid, "fid=%d?" % fid)] += 1
        ok += 1
    except Exception as e:
        cls_counter["ERR " + type(e).__name__] += 1
print("MonoBehaviour readable:", ok)
for k, v in cls_counter.most_common(20):
    print("   %-45s %d" % (k, v))

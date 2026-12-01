"""探测 level*.assets 场景文件的规模与对象类型，为统计 EnemySpawner 做准备。"""
import sys, collections
import UnityPy

path = sys.argv[1]
env = UnityPy.load(path)
types = collections.Counter()
for obj in env.objects:
    types[obj.type.name] += 1
print("file:", path)
print("objects:", sum(types.values()))
for k, v in types.most_common(12):
    print("  %-24s %d" % (k, v))

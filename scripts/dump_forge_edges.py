import json, re, sys
from collections import defaultdict, deque

sys.stdout.reconfigure(encoding="utf-8")
base = r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\masterdata"
w = json.load(open(base + r"\itemVehicleWeapon.json", encoding="utf-8"))["_list"]
r = json.load(open(base + r"\weaponRecipe.json", encoding="utf-8"))["_list"]

name = {}
for it in w:
    name[it["_itemId"]] = it["_publicNames"][0]

edges = []
for q in r:
    a = q.get("_materialA") or ""
    b = q.get("_weaponId") or ""
    if a.startswith("VWID_") and b.startswith("VWID_"):
        edges.append((a, b, q["_recipeId"], q.get("_numA"), q.get("_money"), q.get("_ironScrap")))

print("VWID->VWID 边数", len(edges))
parents = defaultdict(list)
for a, b, rid, n, m, s in edges:
    parents[b].append(a)

roots = [x for x in name if x.startswith("VWID_") and x not in parents]
# 只看有出边的根
print("根武器数", len(roots))

for a, b, rid, n, m, s in sorted(edges, key=lambda e: e[0]):
    print(f"{a:38s} {name.get(a,'?'):22s} -> {b:38s} {name.get(b,'?'):22s} {rid} numA={n} money={m} scrap={s}")

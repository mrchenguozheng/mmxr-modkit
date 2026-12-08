import json, sys, csv, math
from collections import defaultdict

sys.stdout.reconfigure(encoding="utf-8")
base = r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\masterdata"
weapons = json.load(open(base + r"\itemVehicleWeapon.json", encoding="utf-8"))["_list"]
engines = json.load(open(base + r"\itemVehicleEngine.json", encoding="utf-8"))["_list"]
recipes = json.load(open(base + r"\weaponRecipe.json", encoding="utf-8"))["_list"]

names = {}
for it in weapons:
    names[it["_itemId"]] = it["_publicNames"][0]
for it in engines:
    names[it["_itemId"]] = it["_publicNames"][0]


def kind(x):
    if x.startswith("VWID_"):
        return "武器"
    if x.startswith("ENGINE"):
        return "引擎"
    return "?"


edge = {}
for q in recipes:
    a, b = q.get("_materialA") or "", q.get("_weaponId") or ""
    if a == b or kind(a) != kind(b) or kind(a) == "?":
        continue
    edge[(a, b)] = q

parents = defaultdict(list)
children = defaultdict(list)
for a, b in edge:
    parents[b].append(a)
    children[a].append(b)


def star(k, L):
    """k=0 是没改造过的原件；第 k 段改完给几星。首段 1 星，末段 4 星，中间线性铺。"""
    if k <= 0:
        return 0
    if L <= 4:
        return min(4, k)
    x = 3.0 * (k - 1) / (L - 1)
    v = 1 + int(math.floor(x + 0.5))
    return max(1, min(4, v))


rows = []
allseq = []
for kk in ("武器", "引擎"):
    depth = {}
    clen = {}
    roots = [x for x in names if kind(x) == kk and x not in parents and x in children]
    for r in roots:
        chain, cur = [r], r
        while cur in children:
            cur = children[cur][0]
            chain.append(cur)
        L = len(chain) - 1
        for i, node in enumerate(chain):
            depth[node] = i
            clen[node] = L
        allseq.append((kk, names.get(r, r), L, [star(i, L) for i in range(len(chain))]))

    for (a, b), q in edge.items():
        if kind(a) != kk:
            continue
        L = clen.get(b, 1)
        rows.append(dict(kind=kk, recipe=q["_recipeId"], frm=a, to=b,
                         frmName=names.get(a, "?"), toName=names.get(b, "?"),
                         steps=depth.get(b, 0) - depth.get(a, 0), mid="",
                         numA=q.get("_numA"), money=q.get("_money"), scrap=q.get("_ironScrap"),
                         chainLen=L, k=depth.get(b, 0),
                         starFrom=star(depth.get(a, 0), L), starTo=star(depth.get(b, 0), L)))

print("链长分布：")
from collections import Counter
print(dict(Counter(x[2] for x in allseq)))
print("\n各链星级序列（只列 3 段以上）：")
for kk, nm, L, seq in allseq:
    if L >= 3:
        print("  [%s] %-16s L=%d  %s" % (kk, nm, L, " → ".join(str(x) for x in seq)))

out = r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\forge-steps.csv"
with open(out, "w", newline="", encoding="utf-8-sig") as fh:
    fields = ["kind", "recipe", "frm", "to", "frmName", "toName", "steps", "chainLen", "k", "starFrom", "starTo", "numA", "money", "scrap"]
    wr = csv.DictWriter(fh, fieldnames=fields, extrasaction="ignore")
    wr.writeheader()
    for x in sorted(rows, key=lambda y: (y["kind"], y["frm"], y["k"])):
        wr.writerow(x)
print("\n写出", out, len(rows), "条")

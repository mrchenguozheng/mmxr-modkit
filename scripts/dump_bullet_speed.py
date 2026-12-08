import UnityPy, sys, os, csv, statistics

sys.stdout.reconfigure(encoding="utf-8")
p = r"C:\Program Files (x86)\Steam\steamapps\common\Metal Max Xeno Reborn\Metal Max Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64"
rows = []
for f in sorted(os.listdir(p)):
    low = f.lower()
    if ".prefab.bundle" not in low or "bullet" not in low:
        continue
    try:
        env = UnityPy.load(os.path.join(p, f))
    except Exception:
        continue
    scripts = {}
    for obj in env.objects:
        if obj.type.name == "MonoScript":
            try:
                d = obj.read_typetree()
                scripts[obj.path_id] = d.get("m_ClassName") or d.get("m_Name")
            except Exception:
                pass
    got = None
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        try:
            t = obj.read_typetree()
        except Exception:
            continue
        if "_initialVelocity" not in t:
            continue
        cls = scripts.get(t.get("m_Script", {}).get("m_PathID"), "?")
        got = dict(cls=cls, iv=float(t["_initialVelocity"]), mv=float(t["_maxVelocity"]),
                   tv=float(t.get("_timeVelocity", 0)), ih=float(t.get("_initialHeading", 0)),
                   limit=float(t.get("_lifetimeLimit", 0)))
        break
    if got:
        name = f.replace("defaultlocalgroup_assets_effect_prefab_", "").replace(".prefab.bundle", "")
        got["name"] = name
        rows.append(got)

with open(r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\bullet-speed.csv", "w", newline="", encoding="utf-8-sig") as fh:
    w = csv.writer(fh)
    w.writerow(["prefab", "class", "initialVelocity", "maxVelocity", "timeVelocity", "initialHeading", "lifetimeLimit", "endVelocity"])
    for r in rows:
        w.writerow([r["name"], r["cls"], r["iv"], r["mv"], r["tv"], r["ih"], r["limit"], r["iv"] + r["mv"] - r["ih"]])

def show(title, pred, top=14):
    sel = [r for r in rows if pred(r["name"]) and r["cls"] == "FX_GuidedBulletBehaviour"]
    if not sel:
        return
    endv = sorted(r["iv"] + r["mv"] - r["ih"] for r in sel)
    init = sorted(r["iv"] for r in sel)
    tv = sorted(r["tv"] for r in sel)
    print("\n== %s   %d 个" % (title, len(sel)))
    print("   起始速度 %g~%g 中位 %g | 末速 %g~%g 中位 %g | 加速时长 %g~%g 中位 %g" % (
        init[0], init[-1], statistics.median(init), endv[0], endv[-1], statistics.median(endv),
        tv[0], tv[-1], statistics.median(tv)))
    for r in sorted(sel, key=lambda x: -(x["iv"] + x["mv"] - x["ih"]))[:top]:
        print("    %-52s 起始%-6g 末速%-7g 加速%gs 存活%gs" % (
            r["name"][:52], r["iv"], r["iv"] + r["mv"] - r["ih"], r["tv"], r["limit"]))

show("敌人 ez*", lambda n: "fx_ez" in n)
show("通用 cannon_", lambda n: n.startswith("fx_cannon"), 20)
show("通用 gun_", lambda n: n.startswith("fx_gun"))
show("人 hw_", lambda n: "fx_hw" in n, 8)

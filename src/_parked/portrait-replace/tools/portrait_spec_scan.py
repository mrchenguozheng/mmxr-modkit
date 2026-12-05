import os, re, sys
import UnityPy

AA = r"C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64"
PAT = re.compile(r"(^S_PC|^S_Dog|^BustUp_|^F_PC|_status$|_status_skill$)", re.I)

rows = {}
files = sorted(n for n in os.listdir(AA) if n.endswith(".bundle"))
for i, n in enumerate(files, 1):
    f = os.path.join(AA, n)
    try:
        env = UnityPy.load(f)
    except Exception as e:
        print("ERR", n, e, file=sys.stderr); continue
    for o in env.objects:
        if o.type.name != "Sprite": continue
        try:
            d = o.read()
        except Exception:
            continue
        name = d.m_Name or ""
        if not PAT.search(name): continue
        r = d.m_Rect
        rows.setdefault(name, (int(r.width), int(r.height), n))
    if i % 250 == 0:
        print(f"...{i}/{len(files)} rows={len(rows)}", file=sys.stderr)

out = r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\data\portrait-spec.tsv"
os.makedirs(os.path.dirname(out), exist_ok=True)
with open(out, "w", encoding="utf-8", newline="\n") as fh:
    fh.write("name\twidth\theight\tsource\n")
    for name in sorted(rows):
        w, h, src = rows[name]
        fh.write(f"{name}\t{w}\t{h}\t{src}\n")
print(f"DONE rows={len(rows)} -> {out}", file=sys.stderr)

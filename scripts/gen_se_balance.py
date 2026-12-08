# -*- coding: utf-8 -*-
"""生成 SE 弹仓 / 价格覆盖行（绝对值），输出 out/se-balance.txt。

规则：
  弹仓  非迎击、非工具件的 SE：ceil(原值 * 1.5)，最少 +1
  价格  所有 SE：round(原值 * 0.6)
迎击 SE 的弹仓已经是 0（无限），这里必须跳过，否则会把无限弹改回有限。
"""
import json, os, math, sys, statistics as st

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
rows = json.load(open(os.path.join(ROOT, "out", "masterdata", "itemVehicleWeapon.json"), encoding="utf-8"))["_list"]
se = [r for r in rows if r["_type"] == "SE"]

MAG_RATE = 1.5
PRICE_RATE = 0.6

mag_lines, price_lines = [], []
before_mag, after_mag, before_price, after_price = [], [], [], []

for r in se:
    iid = r["_itemId"]
    shape = r["_rangeShapeType"]
    old_m = r["_magazine"]
    old_p = r["_price"]

    if shape not in ("INTERCEPT", "NOT_WEAPON") and old_m > 0:
        new_m = max(old_m + 1, int(math.ceil(old_m * MAG_RATE)))
        mag_lines.append(f"itemVehicleWeapon|_itemId|{iid}|_magazine|{new_m}")
        before_mag.append(old_m)
        after_mag.append(new_m)

    if old_p > 0:
        new_p = int(round(old_p * PRICE_RATE))
        price_lines.append(f"itemVehicleWeapon|_itemId|{iid}|_price|{new_p}")
        before_price.append(old_p)
        after_price.append(new_p)

out = []
out.append("# ---- 6. SE 弹仓 ×1.5（迎击件已是无限弹，跳过）----")
out.extend(mag_lines)
out.append("")
out.append("# ---- 7. SE 价格 ×0.6 ----")
out.extend(price_lines)
text = "\n".join(out) + "\n"

p = os.path.join(ROOT, "out", "se-balance.txt")
open(p, "w", encoding="utf-8").write(text)

print("弹仓件数", len(mag_lines), " 改前中位", st.median(before_mag), " 改后中位", st.median(after_mag))
print("价格件数", len(price_lines), " 改前中位", st.median(before_price), " 改后中位", st.median(after_price))
print("弹仓总发数", sum(before_mag), "->", sum(after_mag))
print("价格总额", sum(before_price), "->", sum(after_price))
print("写出", p, len(text), "字节")
print()
print("样例 8 行：")
for line in (mag_lines[:4] + price_lines[:4]):
    print(" ", line)

# 带 apply 参数时直接合并进发布用覆盖文件：先删掉旧的 6/7 两段再追加，重跑幂等
if "apply" in sys.argv:
    target = os.path.join(ROOT, "docs", "release", "mmxr_overrides.txt")
    old = open(target, encoding="utf-8").read()
    marker = "# ---- 6. SE 弹仓"
    if marker in old:
        old = old[:old.index(marker)]
    old = old.rstrip("\n") + "\n\n"
    open(target, "w", encoding="utf-8").write(old + text)
    print("已合并进", target, "总行数", len((old + text).splitlines()))


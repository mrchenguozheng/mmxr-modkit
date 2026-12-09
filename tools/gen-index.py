"""生成两份定位索引，答机制问题前先看它们。

  out\\code-index.md   —— 游戏侧类型全名 → 行号（指向 out\\game-code\\Assembly-CSharp.decompiled.cs）
  docs\\patch-map.md    —— 游戏侧被补丁改动的类型/方法 → 补丁类 → 源文件:行

类型清单是从游戏程序集整体提取的，和反编译源码同源，按版权规避只留本地、不入库；
patch-map 是我们自己的补丁清单，只引用方法名，正常入库。

用法：
    python tools\\gen-index.py

全量反编译不存在时会提示重生成命令（见 AGENTS.md「查代码的标准路径」）。
"""
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.path.join(ROOT, "out", "game-code", "Assembly-CSharp.decompiled.cs")
SRC = os.path.join(ROOT, "src")
OUT = os.path.join(ROOT, "docs")

NS_RE = re.compile(r"^\s*namespace\s+([A-Za-z0-9_.]+)")
TYPE_RE = re.compile(
    r"^\s*((?:public|internal|private|protected|abstract|sealed|static|partial|readonly)\s+)*"
    r"(class|struct|enum|interface)\s+([A-Za-z0-9_]+)"
)
PATCH_RE = re.compile(r'\[HarmonyPatch\(typeof\(([A-Za-z0-9_.]+)\),\s*"([A-Za-z0-9_]+)"')
PATCH_T_RE = re.compile(r'\[HarmonyPatch\(typeof\(([A-Za-z0-9_.]+)\)\)\]')
CLASS_RE = re.compile(r"^\s*((?:public|internal|private|static|partial|abstract)\s+)*class\s+([A-Za-z0-9_]+)")
ACC_METHOD_RE = re.compile(r'AccessTools\.Method\(\s*typeof\(([A-Za-z0-9_.]+)\),\s*"([A-Za-z0-9_]+)"')
ACC_METHOD_STR_RE = re.compile(r'AccessTools\.Method\(\s*AccessTools\.TypeByName\("([A-Za-z0-9_.]+)"\),\s*"([A-Za-z0-9_]+)"')
ACC_METHOD_DYN_RE = re.compile(r'AccessTools\.Method\(\s*typeof\(([A-Za-z0-9_.]+)\),\s*([A-Za-z0-9_\[\]]+)')
TYPE_BY_NAME_RE = re.compile(r'AccessTools\.TypeByName\("([A-Za-z0-9_.]+)"\)')
ACC_FIELD_RE = re.compile(r'AccessTools\.Field\(\s*typeof\(([A-Za-z0-9_.]+)\),\s*"([A-Za-z0-9_]+)"')


def gen_code_index():
    if not os.path.exists(GAME):
        return None
    lines = []
    total = 0
    ns = ""
    with open(GAME, encoding="utf-8", errors="ignore") as f:
        for no, line in enumerate(f, 1):
            total = no
            m = NS_RE.match(line)
            if m:
                ns = m.group(1).strip(" ;{")
                lines.append((ns + ".<namespace>", no))
                continue
            m = TYPE_RE.match(line)
            if m:
                name = m.group(3)
                kind = m.group(2)
                fqn = (ns + "." if ns else "") + name
                lines.append((fqn + "  [" + kind + "]", no))
    code_index = os.path.join(ROOT, "out", "code-index.md")
    with open(code_index, "w", encoding="utf-8", newline="\n") as f:
        f.write("# 游戏侧代码索引（本地生成，不入库）\n\n")
        f.write("来源 `out\\game-code\\Assembly-CSharp.decompiled.cs`（%d 行）。" % total)
        f.write("答案机制问题先在这里 grep 类型名，拿到行号再读原文，别再逐类 ilspycmd。\n\n")
        f.write("| 类型全名 | 行号 |\n| --- | --- |\n")
        for fqn, no in lines:
            f.write("| `%s` | %d |\n" % (fqn, no))
    return total, len(lines)


def gen_patch_map():
    rows = []
    for dirpath, _, files in os.walk(SRC):
        for fn in files:
            if not fn.endswith(".cs"):
                continue
            path = os.path.join(dirpath, fn)
            rel = os.path.relpath(path, ROOT).replace("\\", "/")
            plugin = os.path.relpath(path, SRC).split(os.sep)[0]
            if plugin.startswith("_"):
                continue
            with open(path, encoding="utf-8", errors="ignore") as f:
                text = f.readlines()
            class_lines = []
            for i, line in enumerate(text):
                m = CLASS_RE.match(line)
                if m:
                    class_lines.append((i, m.group(2)))

            def owner_line(idx, after):
                # 属性行写在类声明之前 → 往后取；类内的 AccessTools 调用 → 往前取
                cand = None
                for (ci, name) in class_lines:
                    if after and ci >= idx:
                        cand = name
                        break
                    if (not after) and ci <= idx:
                        cand = name
                return cand or ""

            for i, line in enumerate(text):
                hits = []
                after = True
                m = PATCH_RE.search(line)
                if m:
                    hits.append((m.group(1), m.group(2)))
                else:
                    m = PATCH_T_RE.search(line)
                    if m:
                        hits.append((m.group(1), ""))
                if not hits:
                    after = False
                for target, method in hits:
                    rows.append((plugin, target, method, owner_line(i, True), rel, i + 1))
                for pat in (ACC_METHOD_RE, ACC_METHOD_STR_RE):
                    m = pat.search(line)
                    if m:
                        rows.append((plugin, m.group(1), m.group(2), owner_line(i, False), rel, i + 1))
                m = ACC_METHOD_DYN_RE.search(line)
                if m:
                    rows.append((plugin, m.group(1), "(动态)", owner_line(i, False), rel, i + 1))
                m = ACC_FIELD_RE.search(line)
                if m:
                    rows.append((plugin, m.group(1), m.group(2) + " (字段)", owner_line(i, False), rel, i + 1))
                m = TYPE_BY_NAME_RE.search(line)
                if m:
                    rows.append((plugin, m.group(1), "(运行时解析)", owner_line(i, False), rel, i + 1))
    rows.sort(key=lambda r: (r[1], r[2], r[3]))
    with open(os.path.join(OUT, "patch-map.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# 补丁地图（游戏侧改动一览）\n\n")
        f.write("回答「原版是什么行为」之前先看这里：目标在表里就说明插件改过，不能按原版答。\n")
        f.write("由 `python tools\\gen-index.py` 扫描 `src` 下所有 `HarmonyPatch` 与 `AccessTools` 调用生成。\n\n")
        f.write("| 游戏侧目标 | 方法/字段 | 插件 | 补丁类 | 位置 |\n| --- | --- | --- | --- | --- |\n")
        seen = set()
        for plugin, target, method, cls, rel, no in rows:
            key = (target, method, cls, rel, no)
            if key in seen:
                continue
            seen.add(key)
            f.write("| `%s` | `%s` | %s | %s | %s:%d |\n"
                    % (target, method, plugin, cls or "-", rel, no))
    return len(seen)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(os.path.join(ROOT, "out"), exist_ok=True)
    r = gen_code_index()
    if r is None:
        print("缺 out\\game-code\\Assembly-CSharp.decompiled.cs，先跑：")
        print('  ilspycmd "C:\\My\\steamapps\\common\\Metal Max Xeno Reborn\\METAL MAX Xeno Reborn_Data\\Managed\\Assembly-CSharp.dll" > out\\game-code\\Assembly-CSharp.decompiled.cs')
    else:
        print("out\\code-index.md（本地，不入库）：%d 行源码，%d 个类型/命名空间" % r)
    print("docs\\patch-map.md：%d 条补丁目标" % gen_patch_map())

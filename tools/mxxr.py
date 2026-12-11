#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MMXR 工程守卫 / 清单生成 / 日志断言。

唯一事实源是仓库根的 plugins.json。deploy.ps1 / pack.ps1 / verify.ps1 都从它取清单，
发行 README 的 dll 清单块由 gen-docs 生成。不再各处手抄一份。

用法：
    python tools\\mxxr.py guard                      # 编译前守卫，任何一条不过 exit 1
    python tools\\mxxr.py gen-version                # 从 Directory.Build.props 生成 MxVersion.g.cs
    python tools\\mxxr.py gen-docs                   # 按 manifest 重写发行 README 的 dll 块与版本串
    python tools\\mxxr.py check-docs                 # 只比对不写（verify 用）
    python tools\\mxxr.py check-log --log <Player.log> --version 1.21.4 [--dev]
    python tools\\mxxr.py parts --kind core|dev|all  # 投放 dll 名，一行一个
    python tools\\mxxr.py build --kind core|dev      # 编译清单 dir|assembly，一行一个
"""

import argparse
import json
import os
import re
import subprocess
import sys
from pathlib import Path

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "src"
MANIFEST = ROOT / "plugins.json"
PROPS = ROOT / "Directory.Build.props"
# 整包批次号的唯一事实源在 Directory.Build.props 的 <MxxrVersion>，下面两个常量文件由
# gen-version 生成：Shared 里的给 23 个引用 Shared 的插件用，BootSkip 自己一份（它不引用 Shared）。
MXVER_FILES = [
    (SRC / "MMXR.Shared" / "MxVersion.g.cs", "MMXR.Shared", "public"),
    (SRC / "BootSkip" / "MxVersion.g.cs", "MMXR.BootSkip", "internal"),
]
RULES = ROOT / "tools" / "verify-rules.json"
DOCS = [
    ROOT / "docs" / "release" / "README.zh-CN.md",
    ROOT / "docs" / "release" / "README.en.md",
]
# 这几份是给玩家看的门面文档，不写批次号：版本由 tag 与包名（MMXR-Modkit-<版本>.zip）
# 表达，手写数字必然在下一次升版后过期。这里只做反向检查——出现当前
# <MxxrVersion> 的字面值就 FAIL，防止有人再写回去。
NO_VERSION_DOCS = [
    ROOT / "README.md",
    ROOT / "docs" / "release" / "README.zh-CN.md",
    ROOT / "docs" / "release" / "README.en.md",
    ROOT / "CONTRIBUTING.md",
]

BEGIN = "<!-- dll-list:begin 由 plugins.json 生成，勿手改：python tools\\mxxr.py gen-docs -->"
BEGIN_MARK = "<!-- dll-list:begin"
END = "<!-- dll-list:end -->"

# 快捷键表：唯一事实源是源码里的 MxHotkey.Register / RegisterCycle 调用（F1 由 Shared 的
# AssignFree 注册，不在调用点里，作为常量写在这里）。英文发行说明不放表，只指到中文表。
HOTKEY_DOCS = [
    ROOT / "README.md",
    ROOT / "docs" / "release" / "README.zh-CN.md",
]
HK_BEGIN = "<!-- hotkey-table:begin 由 src 的 MxHotkey.Register* 生成，勿手改：python tools\\mxxr.py gen-docs -->"

# ── 运行时版本：唯一事实源 versions.json ─────────────────────────────────────
# BepInEx 与 UnityDoorstop 的数字只写在 versions.json 里。文档里的版本表由 gen-docs 生成，
# 内部说明与第三方声明由 gen-docs 机械替换，CI 与 pack.ps1 直接读这个文件——
# 以前同一个补丁号散在十来处，升一次必然漏一处。
VERSIONS = ROOT / "versions.json"
VERSION_DOCS_ZH = [ROOT / "README.md", ROOT / "docs" / "release" / "README.zh-CN.md"]
VERSION_DOCS_EN = [ROOT / "docs" / "release" / "README.en.md"]
VER_BEGIN_MARK = "<!-- versions:begin"
VER_END = "<!-- versions:end -->"
# 这些文件里的补丁号跟着 versions.json 走（gen-docs 替换，guard G9 校验）
VERSION_SWEEP = [
    ROOT / "README.md",
    ROOT / "docs" / "release" / "README.zh-CN.md",
    ROOT / "docs" / "release" / "README.en.md",
    ROOT / "docs" / "release" / "THIRD-PARTY-NOTICES.txt",
    ROOT / "docs" / "release" / "THIRD-PARTY-NOTICES.plugins-only.txt",
    ROOT / "docs" / "release" / "NEXUS.bbcode.txt",
    ROOT / "docs" / "release" / "NEXUS.md",
    ROOT / "docs" / "bepinex-notes.md",
    ROOT / "docs" / "technical-overview.md",
    ROOT / "docs" / "release-process.md",
    ROOT / "docs" / "roadmap.md",
    ROOT / "AGENTS.md",
    ROOT / "CONTRIBUTING.md",
]
HK_BEGIN_MARK = "<!-- hotkey-table:begin"
HK_END = "<!-- hotkey-table:end -->"


# ── 基础读取 ────────────────────────────────────────────────────────────────
def load_manifest():
    data = json.loads(MANIFEST.read_text(encoding="utf-8"))
    return data["plugins"]


def entries(mf, kind):
    if kind == "all":
        return list(mf)
    return [e for e in mf if e["kind"] == kind]


def csproj_path(e):
    return SRC / e["dir"] / ("%s.csproj" % e["dir"])


def source_text(e):
    """把插件目录下所有 .cs 拼起来（守卫只需文本层面的事实）。"""
    d = SRC / e["dir"]
    if not d.is_dir():
        return ""
    parts = []
    for f in sorted(d.rglob("*.cs")):
        try:
            parts.append(f.read_text(encoding="utf-8", errors="replace"))
        except Exception:
            pass
    return "\n".join(parts)


def refs_shared(e):
    p = csproj_path(e)
    if not p.exists():
        return False
    t = p.read_text(encoding="utf-8", errors="replace")
    return "MMXR.Shared.csproj" in t


def mxid_map():
    """MxId.cs 的 常量名 -> guid，供 BepInPlugin(MxId.X, ...) 解析。"""
    p = SRC / "MMXR.Shared" / "MxId.cs"
    out = {}
    if not p.exists():
        return out
    for m in re.finditer(r'public\s+const\s+string\s+(\w+)\s*=\s*"([^"]+)"', p.read_text(encoding="utf-8")):
        out[m.group(1)] = m.group(2)
    return out


RE_BEP = re.compile(r'\[BepInPlugin\(\s*([^,]+?)\s*,\s*"([^"]+)"\s*,\s*([^)]+?)\s*\)\]')


def bep_decls(e, ids):
    """返回 [(guid, display, version)]，guid 已解析常量，version 去掉引号（可能是 MxVersion.Value）。"""
    out = []
    for m in RE_BEP.finditer(source_text(e)):
        g = m.group(1).strip()
        if g.startswith("MxId."):
            g = ids.get(g[5:], "?%s" % g)
        else:
            g = g.strip('"')
        out.append((g, m.group(2), m.group(3).strip().strip('"')))
    return out


def global_version():
    """整包批次号：Directory.Build.props 的 <MxxrVersion>。"""
    if not PROPS.exists():
        return None
    m = re.search(r"<MxxrVersion[^>]*>([^<]+)</MxxrVersion>",
                  PROPS.read_text(encoding="utf-8", errors="replace"))
    return m.group(1).strip() if m else None


def project_version(e):
    """csproj 显式写了 <Version> 就用它（开发件），否则继承批次号。"""
    p = csproj_path(e)
    if p.exists():
        m = re.search(r"<Version>([^<]+)</Version>",
                      p.read_text(encoding="utf-8", errors="replace"))
        if m:
            return m.group(1).strip()
    return global_version()


def gen_version():
    """按 MxxrVersion 生成 MxVersion.g.cs，返回写过的文件。"""
    v = global_version()
    if not v:
        raise SystemExit("失败：Directory.Build.props 里没有 <MxxrVersion>")
    changed = []
    for path, ns, mod in MXVER_FILES:
        path.parent.mkdir(parents=True, exist_ok=True)
        text = (
            "// <auto-generated>\n"
            "// 由 python tools\\mxxr.py gen-version 从 Directory.Build.props 的 <MxxrVersion> 生成，不要手改。\n"
            "// </auto-generated>\n"
            "namespace %s\n"
            "{\n"
            "    %s static class MxVersion\n"
            "    {\n"
            '        public const string Value = "%s";\n'
            "    }\n"
            "}\n"
        ) % (ns, mod, v)
        old = path.read_text(encoding="utf-8") if path.exists() else None
        if old != text:
            path.write_text(text, encoding="utf-8")
            changed.append(path)
    return changed


# ── 文档清单块 ──────────────────────────────────────────────────────────────
def dll_block(mf):
    """4 列对齐的 dll 清单，按 manifest 顺序（Shared 在前）。"""
    names = [e["deploy"] for e in entries(mf, "core")]
    width = 26
    rows = []
    for i in range(0, len(names), 4):
        chunk = names[i:i + 4]
        rows.append("".join(n.ljust(width) for n in chunk).rstrip())
    return "\n".join(rows)


def doc_region(text):
    i = text.find(BEGIN_MARK)
    j = text.find(END)
    if i < 0 or j < 0 or j < i:
        return None
    body_start = text.find("```", i)
    if body_start < 0 or body_start > j:
        return None
    body_start = text.find("\n", body_start) + 1
    body_end = text.rfind("```", body_start, j)
    if body_end < 0:
        return None
    return body_start, body_end


# ── 快捷键表块 ──────────────────────────────────────────────────────────────
def strip_comments(text):
    """去掉 C# 注释但保留换行，行号不变（注释里提到 MxHotkey.Register 时不误抓）。"""
    out = []
    i = 0
    n = len(text)
    in_str = False
    while i < n:
        c = text[i]
        if in_str:
            out.append(c)
            if c == "\\" and i + 1 < n:
                out.append(text[i + 1])
                i += 2
                continue
            if c == '"':
                in_str = False
            i += 1
            continue
        if c == '"':
            in_str = True
            out.append(c)
            i += 1
            continue
        if c == "/" and i + 1 < n and text[i + 1] == "/":
            while i < n and text[i] != "\n":
                i += 1
            continue
        if c == "/" and i + 1 < n and text[i + 1] == "*":
            i += 2
            while i + 1 < n and not (text[i] == "*" and text[i + 1] == "/"):
                if text[i] == "\n":
                    out.append("\n")
                i += 1
            i += 2
            continue
        out.append(c)
        i += 1
    return "".join(out)


def split_args(s):
    """按顶层逗号切开实参，忽略字符串与括号里的逗号。"""
    parts = []
    cur = []
    depth = 0
    in_str = False
    esc = False
    for c in s:
        if in_str:
            cur.append(c)
            if esc:
                esc = False
            elif c == "\\":
                esc = True
            elif c == '"':
                in_str = False
            continue
        if c == '"':
            in_str = True
            cur.append(c)
            continue
        if c in "([{":
            depth += 1
            cur.append(c)
            continue
        if c in ")]}":
            depth -= 1
            cur.append(c)
            continue
        if c == "," and depth == 0:
            parts.append("".join(cur).strip())
            cur = []
            continue
        cur.append(c)
    tail = "".join(cur).strip()
    if tail:
        parts.append(tail)
    return parts


CALL_RE = re.compile(r"MxHotkey\.(Register|RegisterCycle)\s*\(")


def hotkey_calls(text):
    """返回 [(kind, args, 起始行号)]。"""
    out = []
    for m in CALL_RE.finditer(text):
        i = m.end() - 1
        depth = 0
        in_str = False
        esc = False
        j = i
        while j < len(text):
            c = text[j]
            if in_str:
                if esc:
                    esc = False
                elif c == "\\":
                    esc = True
                elif c == '"':
                    in_str = False
            else:
                if c == '"':
                    in_str = True
                elif c == "(":
                    depth += 1
                elif c == ")":
                    depth -= 1
                    if depth == 0:
                        break
            j += 1
        line = text.count("\n", 0, m.start()) + 1
        out.append((m.group(1), split_args(text[i + 1:j]), line))
    return out


def dev_ranges(text):
    """#if MMXR_DEVTOOLS 的行区间；正式包里这些注册不存在。"""
    ranges = []
    start = None
    depth = 0
    for ln, line in enumerate(text.splitlines(), 1):
        s = line.strip()
        if s.startswith("#if") and "MMXR_DEVTOOLS" in s:
            if depth == 0:
                start = ln
            depth += 1
        elif s.startswith("#endif") and depth > 0:
            depth -= 1
            if depth == 0 and start:
                ranges.append((start, ln))
                start = None
    return ranges


def cs_string(arg):
    m = re.fullmatch(r'"((?:[^"\\]|\\.)*)"', arg.strip())
    return m.group(1) if m else None


# F1 由 MxHotkey.AssignFree(e, KeyCode.F1, false) 注册，不在 Register 调用点里。
F1_ENTRY = {
    "key": "F1",
    "ctrl": False,
    "label": "插件一览（开 / 关；内容多时翻页）",
    "states": [],
    "plugin": "MMXR 插件中心",
    "id": "center.panel",
    "always": True,
}


def collect_hotkeys():
    items = [dict(F1_ENTRY)]
    for d in sorted(SRC.iterdir()):
        if not d.is_dir() or d.name == "_parked":
            continue
        for f in sorted(d.rglob("*.cs")):
            text = strip_comments(f.read_text(encoding="utf-8", errors="replace"))
            devs = dev_ranges(text)
            # RegisterCycle 的档位名常通过常量数组传入，先收本文件的 string[] 定义。
            arrays = {m.group(1): re.findall(r'"((?:[^"\\]|\\.)*)"', m.group(2))
                      for m in re.finditer(r"string\[\]\s+(\w+)\s*=\s*\{([^}]*)\}", text)}
            # 分层权限：没标 SetAlways 的键只在 F1 面板打开时响应（MxHotkeyHost 里判定）。
            always = {m.group(1).strip()
                      for m in re.finditer(r"MxHotkey\.SetAlways\(\s*([^,]+?)\s*,\s*true\s*\)", text)}
            for kind, args, line in hotkey_calls(text):
                if any(a <= line <= b for a, b in devs):
                    continue
                if kind == "RegisterCycle":
                    if len(args) < 5:
                        continue
                    plugin = cs_string(args[0])
                    label = cs_string(args[2])
                    states = re.findall(r'"((?:[^"\\]|\\.)*)"', args[3])
                    if not states and args[3].strip() in arrays:
                        states = arrays[args[3].strip()]
                    keyarg = args[4]
                    ctrlarg = args[5] if len(args) > 5 else "false"
                else:
                    if len(args) < 4:
                        continue
                    plugin = cs_string(args[0])
                    label = cs_string(args[2])
                    states = []
                    keyarg = args[3]
                    ctrlarg = args[4] if len(args) > 4 else "false"
                km = re.search(r"KeyCode\.(\w+)", keyarg)
                if not (plugin and label and km):
                    continue
                items.append({
                    "key": km.group(1),
                    "ctrl": ctrlarg.strip() == "true",
                    "label": label,
                    "states": states,
                    "plugin": plugin,
                    "id": args[1].strip(),
                    "always": args[1].strip() in always,
                })
    return items


def _hk_sort(e):
    m = re.match(r"F(\d+)$", e["key"])
    if m:
        return (0, int(m.group(1)), 1 if e["ctrl"] else 0, e["plugin"])
    return (1, 999, 1 if e["ctrl"] else 0, e["plugin"])


def hotkey_block():
    rows = ["| 键 | 作用 | 插件 |", "| --- | --- | --- |"]
    for e in sorted(collect_hotkeys(), key=_hk_sort):
        name = ("Ctrl+" if e["ctrl"] else "") + e["key"]
        act = e["label"]
        if e["states"]:
            act += "：" + " / ".join(e["states"])
        if not e["always"]:
            act += "（仅 F1 面板打开时）"
        rows.append("| %s | %s | %s |" % (name, act, e["plugin"]))
    return "\n".join(rows)


def hotkey_region(text):
    i = text.find(HK_BEGIN_MARK)
    j = text.find(HK_END)
    if i < 0 or j < 0 or j < i:
        return None
    line_end = text.find("\n", i)
    if line_end < 0 or line_end > j:
        return None
    return line_end + 1, j


def load_versions():
    return json.loads(VERSIONS.read_text(encoding="utf-8"))


def version_block(v, lang="zh"):
    """发行文档里的版本表：唯一事实源是 versions.json，本块由 gen-docs 重写。"""
    series = v["bepinex_series"]
    if lang == "zh":
        rows = [
            ("BepInEx（随包，x64 / Mono）", v["bepinex"]),
            ("UnityDoorstop（随包）", v["doorstop"]),
            ("可用的 BepInEx", "%s.x（%s 起）" % (series, v["bepinex_min"])),
        ]
        head = ("| 项 | 版本 |", "| --- | --- |")
    else:
        rows = [
            ("BepInEx (bundled, x64 / Mono)", v["bepinex"]),
            ("UnityDoorstop (bundled)", v["doorstop"]),
            ("Accepted BepInEx", "%s.x (%s or newer)" % (series, v["bepinex_min"])),
        ]
        head = ("| Item | Version |", "| --- | --- |")
    # 只返回表格本体：begin / end 两行标记留在文里不重写，免得再生成一次就多一行 begin
    lines = [head[0], head[1]]
    lines += ["| %s | %s |" % (a, b) for a, b in rows]
    return "\n".join(lines)


def version_region(text):
    i = text.find(VER_BEGIN_MARK)
    j = text.find(VER_END)
    if i < 0 or j < 0 or j < i:
        return None
    line_end = text.find("\n", i)
    if line_end < 0 or line_end > j:
        return None
    return line_end + 1, j


def sweep_versions(v):
    """把 VERSION_SWEEP 里写死的补丁号换成 versions.json 的值，返回改过的文件。"""
    changed = []
    def cur(m):
        """补丁号统一成当前版；最低可用版本（bepinex_min）是兼容性断言，原样保留。"""
        got = "5.4.23." + m.group(1)
        return got if got == v["bepinex_min"] else v["bepinex"]

    sub = [
        (re.compile(r"5\.4\.23\.(\d+)"), cur),
        (re.compile(r"(UnityDoorstop|Doorstop) \d+\.\d+\.\d+"),
         lambda m: m.group(1) + " " + v["doorstop"]),
    ]
    for p in VERSION_SWEEP:
        if not p.exists():
            continue
        text = p.read_text(encoding="utf-8")
        new = text
        for rx, rep in sub:
            new = rx.sub(rep, new)
        if new != text:
            p.write_text(new, encoding="utf-8")
            changed.append(p)
    return changed


def check_versions():
    """G9：文档里出现的补丁号必须等于 versions.json，CI / pack 不许写死。返回 [问题]。"""
    bad = []
    v = load_versions()
    want = v["bepinex"]
    rx = re.compile(r"5\.4\.23\.(\d+)")
    targets = VERSION_DOCS_ZH + VERSION_DOCS_EN + VERSION_SWEEP
    for p in targets:
        if not p.exists():
            bad.append("%s 不存在" % p.relative_to(ROOT))
            continue
        text = p.read_text(encoding="utf-8")
        reg = version_region(text)
        # 允许出现"当前版本"和"最低可用版本"两个数：后者是兼容性断言，不是抄错的补丁号
        allowed = {want, v["bepinex_min"]}
        for i, line in enumerate(text.splitlines(), 1):
            for m in rx.finditer(line):
                got = "5.4.23." + m.group(1)
                if got not in allowed:
                    bad.append("%s:%d 写的是 %s，versions.json 是 %s" % (p.relative_to(ROOT), i, got, want))
    for p in (ROOT / ".github" / "workflows" / "build.yml", ROOT / "scripts" / "pack.ps1"):
        if not p.exists():
            continue
        if re.search(r"5\.4\.23\.\d+", p.read_text(encoding="utf-8")):
            bad.append("%s 里写死了 BepInEx 补丁号，应读 versions.json" % p.relative_to(ROOT))
    return bad


def check_docs(mf):
    """返回 [(path, 问题)]，空表示一致。"""
    bad = []
    want = dll_block(mf)
    for p in DOCS:
        if not p.exists():
            bad.append((p, "文件不存在"))
            continue
        text = p.read_text(encoding="utf-8")
        reg = doc_region(text)
        if reg is None:
            bad.append((p, "缺 dll 清单标记块（%s / %s）" % (BEGIN, END)))
            continue
        have = text[reg[0]:reg[1]].strip("\n")
        if have.strip() != want.strip():
            bad.append((p, "dll 清单与 plugins.json 不一致"))
    want_hk = hotkey_block()
    for p in HOTKEY_DOCS:
        if not p.exists():
            bad.append((p, "文件不存在"))
            continue
        text = p.read_text(encoding="utf-8")
        reg = hotkey_region(text)
        if reg is None:
            bad.append((p, "缺快捷键表标记块（%s / %s）" % (HK_BEGIN, HK_END)))
            continue
        if text[reg[0]:reg[1]].strip() != want_hk.strip():
            bad.append((p, "快捷键表与源码注册不一致"))
    v = global_version()
    if v:
        for p in NO_VERSION_DOCS:
            if not p.exists():
                continue
            if v in p.read_text(encoding="utf-8"):
                bad.append((p, "写死了当前批次号 %s：版本由 tag 与包名表达，文档里不写" % v))
    return bad


def gen_docs(mf):
    want = dll_block(mf)
    want_hk = hotkey_block()
    changed = []
    for p in DOCS:
        text = p.read_text(encoding="utf-8")
        reg = doc_region(text)
        if reg is None:
            raise SystemExit("失败：%s 里找不到 dll 清单标记块，先手工加上两行标记" % p)
        new = text[:reg[0]] + want + "\n" + text[reg[1]:]
        if new != text:
            p.write_text(new, encoding="utf-8")
            changed.append(p)
    for p in HOTKEY_DOCS:
        text = p.read_text(encoding="utf-8")
        reg = hotkey_region(text)
        if reg is None:
            raise SystemExit("失败：%s 里找不到快捷键表标记块，先手工加上两行标记" % p)
        new = text[:reg[0]] + want_hk + "\n" + text[reg[1]:]
        if new != text:
            p.write_text(new, encoding="utf-8")
            changed.append(p)
    # 运行时版本表：数字全部来自 versions.json
    v = load_versions()
    for p in VERSION_DOCS_ZH + VERSION_DOCS_EN:
        lang = "en" if p in VERSION_DOCS_EN else "zh"
        text = p.read_text(encoding="utf-8")
        reg = version_region(text)
        if reg is None:
            raise SystemExit("失败：%s 里找不到版本表标记块，先手工加上 versions:begin / versions:end" % p)
        new = text[:reg[0]] + version_block(v, lang) + "\n\n" + text[reg[1]:]
        if new != text:
            p.write_text(new, encoding="utf-8")
            changed.append(p)
    changed.extend(sweep_versions(v))
    return changed


# ── 守卫 ────────────────────────────────────────────────────────────────────
def guard():
    fails = []
    oks = []
    mf = load_manifest()
    ids = mxid_map()

    # G1 清单自身的完整性
    seen_dir, seen_dll, seen_guid = {}, {}, {}
    for e in mf:
        for key, bag in (("dir", seen_dir), ("deploy", seen_dll), ("guid", seen_guid)):
            v = e[key]
            if v in bag:
                fails.append("G1 清单重复：%s「%s」同时出现在 %s 和 %s" % (key, v, bag[v], e["dir"]))
            bag[v] = e["dir"]
        if not (SRC / e["dir"]).is_dir():
            fails.append("G1 清单里的目录不存在：src\\%s" % e["dir"])
        if not csproj_path(e).exists():
            fails.append("G1 清单里的工程不存在：src\\%s\\%s.csproj" % (e["dir"], e["dir"]))
        if e["assembly"] != e["dir"] + ".dll":
            fails.append("G1 %s 的 assembly 应等于「目录名+.dll」，实际 %s" % (e["dir"], e["assembly"]))
        if e["kind"] == "dev":
            if not e["deploy"].startswith("DEV_"):
                fails.append("G1 %s 是开发件，投放名必须带 DEV_ 前缀" % e["dir"])
            if not e["display"].startswith("DEV_"):
                fails.append("G1 %s 是开发件，显示名必须带 DEV_ 前缀" % e["dir"])
        elif e["kind"] == "core":
            if e["deploy"].startswith("DEV_"):
                fails.append("G1 %s 是正式件，投放名不许带 DEV_ 前缀" % e["dir"])
            if e["display"].startswith("DEV_"):
                fails.append("G1 %s 是正式件，显示名不许带 DEV_ 前缀" % e["dir"])
    if mf and mf[0]["kind"] != "shared":
        fails.append("G1 清单第一行必须是共享库（编译与投放顺序）")
    if not fails:
        oks.append("G1 清单自洽：%d 项（shared %d / core %d / dev %d），无重复"
                   % (len(mf), len(entries(mf, "shared")), len(entries(mf, "core")), len(entries(mf, "dev"))))

    # G2 代码里的身份与清单一致（guid / 显示名唯一，共享库不得自称插件）
    for e in mf:
        decls = bep_decls(e, ids)
        if e["kind"] == "shared":
            if decls:
                fails.append("G2 %s 是共享库，不该有 [BepInPlugin]（%s）" % (e["dir"], decls[0][1]))
            continue
        if not decls:
            fails.append("G2 %s 源码里找不到 [BepInPlugin]" % e["dir"])
            continue
        if len(decls) > 1:
            fails.append("G2 %s 有 %d 个 [BepInPlugin]，一个程序集只能有一个插件身份" % (e["dir"], len(decls)))
        g, d, v = decls[0]
        if g != e["guid"]:
            fails.append("G2 %s 的 guid 是「%s」，清单写「%s」" % (e["dir"], g, e["guid"]))
        if d != e["display"]:
            fails.append("G2 %s 的显示名是「%s」，清单写「%s」" % (e["dir"], d, e["display"]))
        if v != "MxVersion.Value" and not re.match(r"^\d+\.\d+\.\d+$", v):
            fails.append("G2 %s 的版本串「%s」既不是 MxVersion.Value 也不是 x.y.z" % (e["dir"], v))
    if not any(f.startswith("G2") for f in fails):
        oks.append("G2 代码身份一致：%d 个插件的 guid / 显示名与清单逐字一致"
                   % len([e for e in mf if e["kind"] != "shared"]))

    # G3 src 下每个工程都必须登记（防止新插件漏登记，包和自检都跟着漏）
    registered = {e["dir"] for e in mf}
    for d in sorted(SRC.iterdir()):
        if not d.is_dir() or d.name == "_parked":
            continue
        if not list(d.glob("*.csproj")):
            continue
        if d.name not in registered:
            fails.append("G3 src\\%s 有工程但没在 plugins.json 登记（漏登记 = 发布包漏件）" % d.name)
    if not any(f.startswith("G3") for f in fails):
        oks.append("G3 工程登记完整：src 下 %d 个工程全部在清单里" % len(registered))

    # G4/G5 补丁必须走账本；没有补丁类就不许挂
    exempt = []
    for e in mf:
        if e["kind"] == "shared":
            continue
        t = source_text(e)
        has_patch = "[HarmonyPatch" in t
        calls = ("PatchAll(" in t) or ("PatchWhenReady(" in t)
        if calls and not has_patch:
            fails.append("G5 %s 调了 PatchAll 但目录里没有任何 [HarmonyPatch]（空转，日志会打 ok=0）" % e["dir"])
        if has_patch and "MxPatches." not in t:
            why = e.get("ledger_exempt")
            if why:
                exempt.append("%s（%s）" % (e["dir"], why))
            else:
                fails.append("G4 %s 有 [HarmonyPatch] 却没走 MxPatches 账本（挂载不进账本、失败无重试）" % e["dir"])
    if not any(f[:2] in ("G4", "G5") for f in fails):
        tail = "；豁免：" + "、".join(exempt) if exempt else ""
        oks.append("G4/G5 补丁账本完整：有补丁类的插件全走 MxPatches，无空 PatchAll" + tail)

    # G6 重试与节流只能留在 Shared：插件里出现就是回退到「自己写 Update 轮询」
    for e in mf:
        if e["kind"] == "shared":
            continue
        t = source_text(e)
        for pat, why in (
            ("MxPatches.Retry(", "补丁重试由 Shared 的 Tick 统一驱动，插件不要自己调"),
            ("Stopwatch.", "节流计时统一走 Shared，插件里不要自建"),
            ("_nextRetry", "补丁重试节流已收进 Shared，插件里不该再有 _nextRetry"),
        ):
            if pat in t:
                fails.append("G6 %s 里出现「%s」：%s" % (e["dir"], pat, why))
    if not any(f.startswith("G6") for f in fails):
        oks.append("G6 重试/节流单点：插件里没有自建重试与计时（MxPatches.Retry 为 internal）")

    # G7 批次号单一事实源：Directory.Build.props 的 <MxxrVersion>
    gv = global_version()
    if not gv:
        fails.append("G7 Directory.Build.props 里没有 <MxxrVersion>")
    else:
        bad = []
        # 1) 正式件与 Shared 的 csproj 不许再写 <Version>，否则又长出一个副本
        for e in mf:
            if e["kind"] == "dev":
                continue
            p = csproj_path(e)
            if p.exists() and re.search(r"<Version>", p.read_text(encoding="utf-8", errors="replace")):
                bad.append("%s 的 csproj 又写了 <Version>" % e["dir"])
        # 2) [BepInPlugin] 第三参必须引用 MxVersion.Value
        for e in mf:
            if e["kind"] == "dev":
                continue
            for _g, _d, ver in bep_decls(e, ids):
                if ver != "MxVersion.Value":
                    bad.append("%s 的 [BepInPlugin] 版本是「%s」，应改成 MxVersion.Value" % (e["dir"], ver))
        # 3) 由 gen-version 生成的常量文件必须存在且等于 MxxrVersion
        for path, _ns, _mod in MXVER_FILES:
            if not path.exists():
                bad.append("缺生成文件 %s（跑 python tools\\mxxr.py gen-version）" % path.relative_to(ROOT))
                continue
            m = re.search(r'public const string Value = "([^"]+)"', path.read_text(encoding="utf-8"))
            if not m or m.group(1) != gv:
                bad.append("%s 里的常量不是 %s（跑 gen-version）" % (path.relative_to(ROOT), gv))
        if bad:
            fails.extend("G7 " + b for b in bad)
        else:
            oks.append("G7 批次号单一事实源：MxxrVersion=%s，正式件与 Shared 都继承，[BepInPlugin] 全走 MxVersion.Value" % gv)

    # G8 发行文档的 dll 清单块
    bad = check_docs(mf)
    for p, why in bad:
        fails.append("G8 %s：%s（跑 python tools\\mxxr.py gen-docs）" % (p.relative_to(ROOT), why))
    if not bad:
        oks.append("G8 发行文档清单一致：%d 个 dll 与清单同步" % len(entries(mf, "core")))

    # G9 运行时版本口径：BepInEx / Doorstop 只认 versions.json
    bad = check_versions()
    for b in bad:
        fails.append("G9 " + b + "（跑 python tools\\mxxr.py gen-docs）")
    if not bad:
        v = load_versions()
        oks.append("G9 运行时版本单一事实源：BepInEx %s / Doorstop %s，文档与 CI 一律对齐 versions.json"
                   % (v["bepinex"], v["doorstop"]))

    for s in oks:
        if not any(f.startswith(s[:2]) for f in fails):
            print("守卫 OK：" + s[3:])
    if fails:
        for f in fails:
            print("守卫 FAIL：" + f)
        return 1
    return 0


# ── 开发闭环 ────────────────────────────────────────────────────────────────
DEPLOY_DIR = Path(r"C:\My\steamapps\common\Metal Max Xeno Reborn\BepInEx\plugins")
LOG_PATH = (Path(os.environ.get("USERPROFILE", ""))
            / "AppData" / "LocalLow" / "KADOKAWA GAMES" / "METAL MAX Xeno Reborn" / "Player.log")


def _vtuple(s):
    try:
        return tuple(int(x) for x in s.split("."))
    except Exception:
        return (0,)


def dllver(directory=None, version=None, dev=False):
    """核对投放目录：每个 dll 是否含目标批次号，并列出其它版本残留。返回不通过的 [(dll, 原因)]。
    开发件默认不查（它们各有自己的版本号，只有 deploy.ps1 -Dev 才投）。"""
    d = Path(directory) if directory else DEPLOY_DIR
    v = version or global_version()
    if not d.is_dir():
        print("失败：找不到投放目录 %s" % d)
        return [("目录", "缺失")]
    mf = load_manifest()
    rx = re.compile(r"1\.\d{1,2}\.\d{1,2}")
    rows, bad = [], []
    for e in entries(mf, "all"):
        if e["kind"] == "dev" and not dev:
            continue
        p = d / e["deploy"]
        if not p.exists():
            rows.append((e["deploy"], "缺失", ""))
            bad.append((e["deploy"], "缺失"))
            continue
        raw = p.read_bytes().decode("utf-8", "ignore")
        others = sorted({x for x in rx.findall(raw) if x != v},
                        key=lambda s: _vtuple(s), reverse=True)
        state = "OK" if v and (v in raw) else "未含 %s" % v
        if state != "OK":
            bad.append((e["deploy"], state))
        rows.append((e["deploy"], state, ",".join(others[:3])))
    width = max([len(r[0]) for r in rows] + [3])
    print("%-*s  %-10s  %s" % (width, "dll", "批次号", "其它版本残留"))
    for r in rows:
        print("%-*s  %-10s  %s" % (width, r[0], r[1], r[2]))
    print("共 %d 项，%d 项不通过（目标 %s）" % (len(rows), len(bad), v))
    return bad


def _game_running():
    try:
        cp = subprocess.run(["tasklist"], capture_output=True, text=True, errors="ignore")
        return "METAL MAX Xeno Reborn.exe" in cp.stdout
    except Exception:
        return False


def bump(version, msg, do_commit, do_tag, do_push, no_deploy):
    """一条命令走完升版：改 props -> gen-version -> deploy（内含编译、守卫、投放）-> dll 校验。"""
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        raise SystemExit("失败：版本必须形如 1.21.32")
    cur = global_version()
    if cur and _vtuple(version) <= _vtuple(cur):
        print("注意：%s 不大于当前 %s（仍按命令行执行）" % (version, cur))
    text = PROPS.read_text(encoding="utf-8")
    new = re.sub(r"(<MxxrVersion[^>]*>)[^<]+(</MxxrVersion>)",
                 lambda m: m.group(1) + version + m.group(2), text, count=1)
    if new == text and cur != version:
        raise SystemExit("失败：Directory.Build.props 里找不到 <MxxrVersion>")
    if new != text:
        PROPS.write_text(new, encoding="utf-8")
    print("批次号：%s -> %s" % (cur, version))
    for p in gen_version():
        print("已重写：%s" % p.relative_to(ROOT))
    if no_deploy:
        print("已跳过构建与部署（--no-deploy）")
        return 0
    print("开始构建并部署……")
    if _game_running():
        print("注意：游戏正在运行，dll 被映射，部署会失败。")
        print("  可以先关游戏，或改用：pwsh -File scripts\\deploy-when-closed.ps1 -Version %s" % version)
    r = subprocess.run(["pwsh", "-NoProfile", "-File",
                        str(ROOT / "scripts" / "deploy.ps1"), "-Version", version],
                       cwd=str(ROOT))
    if r.returncode != 0:
        if _game_running():
            raise SystemExit("部署失败：游戏在运行（文件被占用）。关掉游戏后重跑，"
                             "或用 scripts\\deploy-when-closed.ps1 -Version %s 排队。" % version)
        raise SystemExit("部署失败：deploy.ps1 exit %d" % r.returncode)
    if dllver(version=version):
        raise SystemExit("部署后校验未通过，见上表")
    if do_commit or do_tag or do_push:
        sub = msg or ("%s" % version)
        subprocess.run(["git", "add", "-A", "--", ".", ":(exclude)assets"], cwd=str(ROOT))
        subprocess.run(["git", "commit", "-m", sub], cwd=str(ROOT))
        if do_tag:
            subprocess.run(["git", "tag", "v" + version], cwd=str(ROOT))
        if do_push:
            subprocess.run(["git", "push", "origin", "main"], cwd=str(ROOT))
            if do_tag:
                subprocess.run(["git", "push", "origin", "v" + version], cwd=str(ROOT))
    return 0


WHERE_TARGETS = [
    ("游戏代码", ROOT / "out" / "game-code"),
    ("插件源码", SRC),
    ("文档", ROOT / "docs"),
]


def where(kw, limits):
    """一次搜反编译、插件源码、文档，输出 文件:行:内容。"""
    rx = re.compile(kw)
    for (title, base), limit in zip(WHERE_TARGETS, limits):
        print("### " + title)
        if not base.is_dir():
            print("  （缺 %s）" % base.relative_to(ROOT) if base.is_relative_to(ROOT) else "  （缺）")
            continue
        files = [f for f in base.rglob("*") if f.is_file()
                 and f.suffix.lower() in (".cs", ".md", ".txt", ".json", ".ps1", ".py")]
        hits = 0
        for f in sorted(files):
            try:
                text = f.read_text(encoding="utf-8", errors="replace")
            except Exception:
                continue
            for i, line in enumerate(text.splitlines(), 1):
                if rx.search(line):
                    print("  %s:%d  %s" % (f.relative_to(ROOT), i, line.strip()[:160]))
                    hits += 1
                    if hits >= limit:
                        break
            if hits >= limit:
                break
        if hits == 0:
            print("  （无）")


def logtail(count=60, path=None):
    """只看与插件相关的日志行：启动声明、补丁账本、服务、告警与异常。"""
    p = Path(path) if path else LOG_PATH
    if not p.exists():
        print("失败：找不到日志 %s" % p)
        return 1
    lines = p.read_text(encoding="utf-8", errors="replace").splitlines()
    pat = re.compile(r"MMXR|插件|补丁|共享库|服务|Warning|Error|Exception")
    hits = [l for l in lines if pat.search(l)]
    for l in hits[-count:]:
        print(l)
    print("--- 日志 %s：共 %d 行，命中 %d 行，显示最后 %d 条"
          % (p.name, len(lines), len(hits), min(count, len(hits))))
    return 0


# ── 日志断言 ────────────────────────────────────────────────────────────────
def load_rules():
    if not RULES.exists():
        return {"log_allow": [], "log_forbid": []}
    return json.loads(RULES.read_text(encoding="utf-8"))


def check_log(log_path, version, dev):
    fails, warns, info = [], [], []
    mf = load_manifest()
    rules = load_rules()
    allow = [(r["pattern"], r.get("reason", "")) for r in rules.get("log_allow", [])]
    forbid = [(r["pattern"], r.get("reason", ""), r.get("status", "fail")) for r in rules.get("log_forbid", [])]

    p = Path(log_path)
    if not p.exists():
        print("FAIL  找不到日志：%s" % p)
        return 1
    lines = p.read_text(encoding="utf-8", errors="replace").splitlines()
    text = "\n".join(lines)

    # 1) 插件数与已声明行数自洽，且等于清单里「依赖共享库的正式件」数
    m = re.search(r"插件声明 完成：共 (\d+) 个插件，共享库 MMXR\.Shared (\d+\.\d+\.\d+)", text)
    if not m:
        fails.append("日志里没有「插件声明 完成」行")
    else:
        n_log = int(m.group(1))
        declared = sum(1 for l in lines if "插件 已声明：" in l)
        expect = len([e for e in entries(mf, "core") if e["kind"] != "shared" and refs_shared(e)])
        if n_log != declared:
            fails.append("插件数 %d ≠ 日志「插件 已声明：」行数 %d" % (n_log, declared))
        if n_log != expect:
            fails.append("插件数 %d ≠ 清单里依赖共享库的正式件数 %d（有人加了工程没登记，或登记了没写 MxDeps）" % (n_log, expect))
        if m.group(2) != version:
            fails.append("共享库版本 %s ≠ 期望 %s" % (m.group(2), version))
        info.append("插件：%d 个（清单期望 %d）" % (n_log, expect))

    st = re.search(r"共享库 MMXR\.Shared \d+\.\d+\.\d+（构建 ([\w\.\+\-]+)）", text)
    if not st:
        fails.append("构建指纹缺失（dll 是手编的，或 deploy 没传 -p:InformationalVersion）")
    else:
        info.append("构建指纹：%s" % st.group(1))

    dep = re.search(r"依赖检查 完成：声明 (\d+) 条，不满足 (\d+) 条", text)
    if not dep:
        fails.append("日志里没有「依赖检查 完成」行")
    elif int(dep.group(2)) != 0:
        fails.append("依赖不满足 %s 条" % dep.group(2))

    svc = re.search(r"服务检查 完成：登记 (\d+) 项，启用 (\d+) 项，跳过 (\d+) 项", text)
    if not svc:
        fails.append("日志里没有「服务检查 完成」行")
    else:
        info.append("服务：登记 %s，启用 %s，跳过 %s" % (svc.group(1), svc.group(2), svc.group(3)))
        if int(svc.group(2)) < 1:
            fails.append("一个服务都没启用（消费者没登记？）")

    bl = re.search(r"补丁账本 启动期 (\d+) 条", text)
    if not bl:
        fails.append("日志里没有「补丁账本 启动期」行（补丁没挂？）")
    elif int(bl.group(1)) < 1:
        fails.append("启动期一个补丁都没挂上")
    else:
        info.append("启动期补丁：%s 条" % bl.group(1))

    for pat in ("服务 越权取数", "服务 丢弃快照", "服务 登记冲突"):
        if pat in text:
            fails.append("服务断言触发：%s" % pat)

    # 2) 不该出现的东西：告警/错误一律当失败，除非在 verify-rules.json 里写明理由
    def allowed(line):
        for pat, _ in allow:
            if re.search(pat, line):
                return True
        return False

    noise = []
    for l in lines:
        if re.search(r"\[(Warning|Error)\s*:", l) or re.search(r"\b(Warning|Error)\s*:", l) or "Exception" in l:
            if not allowed(l):
                noise.append(l.strip())
    if noise:
        for l in noise[:6]:
            fails.append("未豁免的告警/异常：%s" % l[:160])
        if len(noise) > 6:
            fails.append("…… 另有 %d 条未豁免告警" % (len(noise) - 6))

    # 3) 显式禁区
    for pat, why, status in forbid:
        hit = [l.strip() for l in lines if re.search(pat, l)]
        if hit:
            msg = "禁区命中「%s」：%s（%s）" % (pat, hit[0][:120], why)
            (fails if status == "fail" else warns).append(msg)

    # 4) 该有却没有的（只告警，不拦）
    for r in rules.get("log_warn_if_missing", []):
        if not re.search(r["pattern"], text):
            warns.append("缺少预期行「%s」：%s" % (r["pattern"], r.get("reason", "")))

    for i in info:
        print("      " + i)
    for w in warns:
        print("WARN  " + w)
    for f in fails:
        print("FAIL  " + f)
    if fails:
        print("失败：%d 条" % len(fails))
        return 1
    print("日志断言全过%s" % ("（%d 条警告）" % len(warns) if warns else ""))
    return 0


# ── 入口 ────────────────────────────────────────────────────────────────────
def main():
    ap = argparse.ArgumentParser(prog="mxxr.py")
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("guard")
    sub.add_parser("gen-version")
    sub.add_parser("gen-docs")
    sub.add_parser("check-docs")
    sp = sub.add_parser("check-log")
    sp.add_argument("--log", required=True)
    sp.add_argument("--version", required=True)
    sp.add_argument("--dev", action="store_true")
    for name in ("parts", "build"):
        s = sub.add_parser(name)
        s.add_argument("--kind", default="core", choices=["core", "dev", "all", "shared"])
    sp = sub.add_parser("bump")
    sp.add_argument("--version", required=True)
    sp.add_argument("--msg", default="")
    sp.add_argument("--commit", action="store_true")
    sp.add_argument("--tag", action="store_true")
    sp.add_argument("--push", action="store_true")
    sp.add_argument("--no-deploy", action="store_true")
    sp = sub.add_parser("dllver")
    sp.add_argument("--dir", default=None)
    sp.add_argument("--version", default=None)
    sp.add_argument("--dev", action="store_true")
    sp = sub.add_parser("where")
    sp.add_argument("Q")
    sp.add_argument("--max-game", type=int, default=25)
    sp.add_argument("--max-src", type=int, default=25)
    sp.add_argument("--max-doc", type=int, default=15)
    sp = sub.add_parser("logtail")
    sp.add_argument("--lines", type=int, default=60)
    sp.add_argument("--log", default=None)
    a = ap.parse_args()

    if a.cmd == "guard":
        return guard()
    if a.cmd == "gen-version":
        changed = gen_version()
        for p in changed:
            print("已重写：%s" % p.relative_to(ROOT))
        if not changed:
            print("无需改动：MxVersion.g.cs 已经是 %s" % global_version())
        return 0
    if a.cmd == "gen-docs":
        mf = load_manifest()
        changed = gen_docs(mf)
        for p in changed:
            print("已重写：%s" % p.relative_to(ROOT))
        if not changed:
            print("无需改动：发行文档清单已是最新")
        return 0
    if a.cmd == "check-docs":
        bad = check_docs(load_manifest())
        for p, why in bad:
            print("FAIL  %s：%s" % (p.relative_to(ROOT), why))
        if bad:
            return 1
        print("OK    发行文档清单与 plugins.json 一致")
        return 0
    if a.cmd == "check-log":
        return check_log(a.log, a.version, a.dev)
    if a.cmd == "parts":
        mf = load_manifest()
        for e in entries(mf, a.kind):
            print(e["deploy"])
        return 0
    if a.cmd == "build":
        mf = load_manifest()
        for e in entries(mf, a.kind):
            print("%s|%s" % (e["dir"], e["assembly"]))
        return 0
    if a.cmd == "bump":
        return bump(a.version, a.msg, a.commit, a.tag, a.push, a.no_deploy)
    if a.cmd == "dllver":
        return 1 if dllver(a.dir, a.version, a.dev) else 0
    if a.cmd == "where":
        where(a.Q, (a.max_game, a.max_src, a.max_doc))
        return 0
    if a.cmd == "logtail":
        return logtail(a.lines, a.log)
    return 2


if __name__ == "__main__":
    sys.exit(main())

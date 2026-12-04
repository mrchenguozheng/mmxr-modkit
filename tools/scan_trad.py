# -*- coding: utf-8 -*-
"""扫描源码里残留的繁体字。
对 C# 字符串字面量做 t2s 转换，有差异即报；--comments 时连注释一起报。
"""
import re, sys, os
from opencc import OpenCC

CC = OpenCC('t2s')
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'src')
SKIP = ('\\obj\\', '\\bin\\', '\\_parked\\')

STR_RE = re.compile(r'"((?:[^"\\\n]|\\.)*)"')


def walk():
    for base, dirs, files in os.walk(SRC):
        if any(s in base + '\\' for s in SKIP):
            continue
        for fn in files:
            if fn.endswith('.cs'):
                yield os.path.join(base, fn)


def diff_chars(s):
    conv = CC.convert(s)
    if conv == s:
        return ''
    out = []
    for a, b in zip(s, conv):
        if a != b:
            out.append('%s→%s' % (a, b))
    return ' '.join(out)


def main():
    with_comments = '--comments' in sys.argv
    hits = 0
    for path in sorted(walk()):
        rel = os.path.relpath(path, ROOT)
        with open(path, encoding='utf-8-sig') as f:
            lines = f.readlines()
        for i, line in enumerate(lines, 1):
            if with_comments:
                body = re.sub(r'//.*$', '', line)
            else:
                body = line
                st = body.strip()
                if st.startswith('//'):
                    continue
            for m in STR_RE.finditer(body):
                txt = m.group(1)
                d = diff_chars(txt)
                if d:
                    hits += 1
                    print('%s:%d  [%s]  %s' % (rel, i, d, txt))
    print('--- 命中 %d 处' % hits)


if __name__ == '__main__':
    main()

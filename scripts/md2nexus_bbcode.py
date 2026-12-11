# -*- coding: utf-8 -*-
r"""把 NEXUS 文案的 Markdown 正文转成 Nexus 描述框认的 BBCode。

用法：python scripts\md2nexus_bbcode.py <in.md>
标题→[size]/[b]，加粗→[b]，链接→[url]，行内代码去反引号。
列表不输出 [list]/[*]：Nexus 的 [list] 开始标签不算换行，会把首条粘到上一段句尾。
这里改成「• 」开头、彼此空行分段，靠空行分段最稳。
界面里的中文方括号（[开] / [鼠标视角]）一律换成全角 ［开］，否则会被当成未知标签吃掉。
"""
import re
import sys

KNOWN = {'list', 'b', 'i', 'u', 'url', 'img', 'size', 'color', 'font',
         'center', 'quote', 'code', 'spoiler', 'email', 'youtube'}


def _fix_brackets(s: str) -> str:
    def repl(m):
        inner = m.group(1)
        tag = inner.split('=')[0].split(':')[0].lstrip('/').lower()
        if tag in KNOWN:
            return m.group(0)
        return '［' + inner + '］'
    return re.sub(r'\[([^\[\]\n]{1,40})\]', repl, s)


def inline(s: str) -> str:
    s = s.replace('\\*', '*').replace('\\_', '_')
    s = s.replace('\\[', '\x00').replace('\\]', '\x01')
    s = re.sub(r'`([^`]+)`', r'\1', s)                    # 行内代码去反引号
    s = re.sub(r'\*\*(.+?)\*\*', r'[b]\1[/b]', s)          # 加粗
    s = re.sub(r'\[([^\]]+)\]\((https?://[^)]+)\)', r'[url=\2]\1[/url]', s)
    s = s.replace('\x00', '［').replace('\x01', '］')
    s = _fix_brackets(s)
    return re.sub(r'［([^［］\n]{1,40})\]', r'［\1］', s)


def convert(md: str) -> str:
    out, buf, in_list = [], [], False

    def flush_list():
        nonlocal in_list
        if in_list:
            out.append('[/list]')
            in_list = False

    for raw in md.splitlines():
        line = raw.rstrip()
        s = line.strip()

        if not s:
            flush_list()
            if out and out[-1] != '':
                out.append('')
            continue

        if s == '***' or s == '---':
            flush_list()
            out.append('[b]― ― ―[/b]')
            out.append('')
            continue

        m = re.match(r'^(#{1,6})\s+(.*)$', s)
        if m:
            flush_list()
            level = len(m.group(1))
            size = 6 if level == 1 else 4 if level == 2 else 3
            out.append('[size=%d][b]%s[/b][/size]' % (size, inline(m.group(2))))
            out.append('')
            continue

        m = re.match(r'^[*\-]\s+(.*)$', s)
        if m:
            if not in_list:
                out.append('[list]')
                in_list = True
            out.append('[*]' + inline(m.group(1)))
            continue

        m = re.match(r'^\*\*(.+)\*\*$', s)
        if m:
            flush_list()
            out.append('[size=3][b]%s[/b][/size]' % inline(m.group(1)))
            out.append('')
            continue

        m = re.match(r'^(\d+)\.\s+(.*)$', s)
        if m:
            flush_list()
            out.append('%s. %s' % (m.group(1), inline(m.group(2))))
            out.append('')
            continue

        flush_list()
        out.append(inline(s))
        out.append('')

    flush_list()
    text = '\n'.join(out)
    # 源文件每条之间有空行 → 会切成一堆单条 [list]，合并相邻列表
    text = re.sub(r'\[/list\]\n\n\[list\]\n', '', text)
    text = re.sub(r'\n{3,}', '\n\n', text)
    return text.strip() + '\n'


if __name__ == '__main__':
    with open(sys.argv[1], encoding='utf-8') as f:
        sys.stdout.write(convert(f.read()))
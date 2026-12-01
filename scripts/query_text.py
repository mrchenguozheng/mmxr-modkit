"""在导出的 messageText 表里按关键词查文本。

用法: py scripts/query_text.py [关键词正则] [--type MSGTYPE] [--limit N]
文本槽位顺序：0 日文 / 1 英文 / 2 繁体中文 / 3 韩文
"""
import json
import os
import re
import sys
import argparse

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(BASE, 'out', 'masterdata', 'messageText.json')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('pattern', nargs='?', default=None)
    ap.add_argument('--type', default=None)
    ap.add_argument('--limit', type=int, default=60)
    ap.add_argument('--id', default=None)
    args = ap.parse_args()

    with open(SRC, 'r', encoding='utf-8') as f:
        data = json.load(f)
    rows = data.get('_list', [])

    rx = re.compile(args.pattern, re.I) if args.pattern else None
    hit = 0
    for r in rows:
        if args.id and r.get('_msgId') != args.id:
            continue
        if args.type and r.get('_msgType') != args.type:
            continue
        texts = r.get('_texts') or []
        blob = ' '.join(str(t) for t in texts)
        if rx and not rx.search(blob):
            continue
        print('%s\t%s\t%s' % (r.get('_msgId'), r.get('_msgType'), ' | '.join(str(t) for t in texts)))
        hit += 1
        if hit >= args.limit:
            break
    print('--- %d hit(s), rows total %d ---' % (hit, len(rows)))


if __name__ == '__main__':
    main()

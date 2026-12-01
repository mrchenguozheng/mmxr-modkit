"""扫描 out/masterdata 下的表导出文件，生成结构清单文档。

两类结构都要处理：
  1) 行数组型：{"_list": [ {...}, ... ]}
  2) 字典型：{"<Interface>k__BackingField": {key: {...}}} 等
"""
import json
import os
import sys
import collections

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(BASE, 'out', 'masterdata')
DOC = os.path.join(BASE, 'docs', 'masterdata-schema.md')


def find_rows(data):
    if isinstance(data, list):
        return data
    if isinstance(data, dict):
        # 行数组型表一定把行放在 _list；其它 list 字段只是配置项（如 _useSkillAiPatterns）
        if isinstance(data.get('_list'), list):
            return data['_list']
        for k, v in data.items():
            if isinstance(v, list) and v and isinstance(v[0], dict):
                return v
    return []


def find_dicts(data):
    out = {}
    if isinstance(data, dict):
        for k, v in data.items():
            if isinstance(v, dict) and len(v) > 0:
                out[k] = v
    return out


def type_name(v):
    if isinstance(v, bool):
        return 'bool'
    if isinstance(v, int):
        return 'int'
    if isinstance(v, float):
        return 'float'
    if isinstance(v, str):
        return 'str'
    if isinstance(v, list):
        if not v:
            return 'list'
        return 'list[%s]' % type_name(v[0])
    if isinstance(v, dict):
        return 'dict'
    if v is None:
        return 'null'
    return type(v).__name__


def sample(v, limit=40):
    if isinstance(v, list):
        return '[%d] ' % len(v) + '|'.join(str(x) for x in v[:4])
    s = str(v)
    return s if len(s) <= limit else s[:limit] + '…'


def main():
    if not os.path.isdir(SRC):
        print('missing: ' + SRC)
        return 1

    tables = []
    for fn in sorted(os.listdir(SRC)):
        if not fn.endswith('.json'):
            continue
        path = os.path.join(SRC, fn)
        with open(path, 'r', encoding='utf-8') as f:
            data = json.load(f)

        rows = find_rows(data)
        dicts = find_dicts(data)

        field_count = collections.Counter()
        field_type = {}
        for r in rows:
            if not isinstance(r, dict):
                continue
            for k, v in r.items():
                field_count[k] += 1
                field_type.setdefault(k, collections.Counter())[type_name(v)] += 1

        dict_info = {}
        for dk, dv in dicts.items():
            inner_count = collections.Counter()
            inner_type = {}
            for _, rv in dv.items():
                if isinstance(rv, dict):
                    for k, v in rv.items():
                        inner_count[k] += 1
                        inner_type.setdefault(k, collections.Counter())[type_name(v)] += 1
            dict_info[dk] = {
                'n': len(dv),
                'fields': inner_count,
                'types': inner_type,
                'sample_key': next(iter(dv.keys())),
                'sample_val': next(iter(dv.values())),
            }

        tables.append({
            'name': fn[:-5],
            'rows': rows,
            'n': len(rows),
            'fields': field_count,
            'types': field_type,
            'dicts': dict_info,
            'size': os.path.getsize(path),
        })

    tables.sort(key=lambda t: -(t['n'] or sum(d['n'] for d in t['dicts'].values())))

    def line_count(t):
        if t['n']:
            return t['n']
        return sum(d['n'] for d in t['dicts'].values())

    def fld_count(t):
        if t['n']:
            return len(t['fields'])
        if t['dicts']:
            return max(len(d['fields']) for d in t['dicts'].values())
        return 0

    lines = ['# MasterData 表结构清单', '',
             '由 `scripts/analyze_masterdata.py` 从 `out/masterdata/*.json` 自动生成。',
             '行数组型表结构为 `{"_list": [...]}`，行字段以 `_` 开头；少数表是以 id 为键的字典。',
             '文本字段普遍是 4 元素数组：`[日文, 英文, 繁体中文, 韩文]`。', '',
             '## 总览', '',
             '| 表 | 条目数 | 字段数 | 结构 | 大小 |', '|---|---|---|---|---|']
    for t in tables:
        struct = '行数组' if t['n'] else ('字典' if t['dicts'] else '—')
        lines.append('| %s | %d | %d | %s | %.1f KB |' % (t['name'], line_count(t), fld_count(t), struct, t['size'] / 1024))

    lines += ['', '## 各表字段', '']
    for t in tables:
        if not t['fields'] and not t['dicts']:
            lines.append('### %s（无数据）' % t['name'])
            lines.append('')
            continue

        lines.append('### %s' % t['name'])
        lines.append('')
        if t['n']:
            lines.append('%d 行。' % t['n'])
            lines.append('')
            lines.append('| 字段 | 类型 | 出现 | 示例 |')
            lines.append('|---|---|---|---|')
            sample_row = t['rows'][0] if isinstance(t['rows'][0], dict) else {}
            for f, cnt in sorted(t['fields'].items(), key=lambda x: -x[1]):
                ty = '/'.join(sorted(t['types'][f].keys()))
                lines.append('| `%s` | %s | %d/%d | %s |' % (
                    f, ty, cnt, t['n'],
                    sample(sample_row.get(f), 36).replace('|', '/').replace('\n', ' ')))
            lines.append('')

        for dk, di in t['dicts'].items():
            lines.append('字典字段 `%s`：%d 条目，示例键 `%s`。' % (dk, di['n'], di['sample_key']))
            lines.append('')
            lines.append('| 内层字段 | 类型 | 出现 | 示例 |')
            lines.append('|---|---|---|---|')
            sv = di['sample_val'] if isinstance(di['sample_val'], dict) else {}
            for f, cnt in sorted(di['fields'].items(), key=lambda x: -x[1]):
                ty = '/'.join(sorted(di['types'][f].keys()))
                lines.append('| `%s` | %s | %d/%d | %s |' % (
                    f, ty, cnt, di['n'],
                    sample(sv.get(f), 36).replace('|', '/').replace('\n', ' ')))
            lines.append('')

    os.makedirs(os.path.dirname(DOC), exist_ok=True)
    with open(DOC, 'w', encoding='utf-8') as f:
        f.write('\n'.join(lines))

    total = sum(line_count(t) for t in tables)
    print('tables=%d entries=%d -> %s' % (len(tables), total, DOC))
    for t in tables[:14]:
        print('  %-24s %6d entries %2d fields %s' % (t['name'], line_count(t), fld_count(t),
                                                     'rows' if t['n'] else 'dict'))
    return 0


if __name__ == '__main__':
    sys.exit(main())

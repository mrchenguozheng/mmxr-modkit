"""存档内层一致性检查：并行数组必须等长，否则游戏读档时越界抛异常。

用法：
    py verify_save.py assets/saves/save_data0.inner.json
    py verify_save.py assets/saves          # 目录下所有 *.inner.json
"""

import glob
import json
import os
import sys

# 成对数组：(key 字段, 另一个字段, 用途)
PAIRS = [
    ("_messageVariables_key", "_messageVariables_val", "消息变量"),
    ("_map_obj_key", "_map_obj_val", "地图物件"),
    ("_spawnerDestroyed_key", "_spawnerDestroyed_val", "已毁生成器"),
    ("_questFlags_key", "_questFlags_val", "任务旗标"),
    ("_destroyCount_key", "_destroyCount_val", "破坏计数"),
]


def check(path: str) -> bool:
    with open(path, encoding="utf-8") as f:
        text = f.read()
    try:
        data = json.loads(text)
    except Exception as e:
        print(f"{os.path.basename(path)}: JSON 解析失败 {e}")
        return False

    ok = True

    # flags 是特例：游戏先试旧格式（key 对 val），不成立再试新格式（key 对 int_val），
    # 至少有一对等长才算健康。新格式存档的 _flags_val 恒为空，不是错误。
    if "_flags_key" in data:
        k = len(data["_flags_key"] or [])
        new_ok = len(data.get("_flags_int_val") or []) == k
        old_ok = len(data.get("_flags_val") or []) == k
        if not (new_ok or old_ok):
            ok = False
            print(f"  ✗ flags: key={k} int_val={len(data.get('_flags_int_val') or [])}"
                  f" val={len(data.get('_flags_val') or [])}，两对都不成立")
        else:
            print(f"  ✓ flags: {k} 条（{'新格式' if new_ok else '旧格式'}）")

    for a, b, name in PAIRS:
        if a not in data or b not in data:
            continue
        la, lb = len(data[a] or []), len(data[b] or [])
        if la != lb:
            ok = False
            print(f"  ✗ {name}: {a}={la} {b}={lb}")
        else:
            print(f"  ✓ {name}: {la}")

    # 旧格式 flags_val 里含小数点的值会被游戏换算，抽查一下类型
    for v in (data.get("_flags_val") or [])[:3]:
        if isinstance(v, (int, float)):
            print(f"  ! _flags_val 里有非字符串值: {v!r}")

    print(f"{os.path.basename(path)}: {'通过' if ok else '不一致'}")
    return ok


def main(argv=None) -> int:
    argv = argv or sys.argv[1:]
    if not argv:
        argv = ["assets/saves"]
    targets = []
    for p in argv:
        if os.path.isdir(p):
            targets += sorted(glob.glob(os.path.join(p, "*.inner.json")))
        else:
            targets.append(p)

    all_ok = True
    for t in targets:
        if not os.path.exists(t):
            print(f"{t}: 不存在")
            all_ok = False
            continue
        if not check(t):
            all_ok = False
    return 0 if all_ok else 1


if __name__ == "__main__":
    sys.exit(main())

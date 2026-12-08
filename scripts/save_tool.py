"""METAL MAX Xeno Reborn 存档工具：解包 / 封包。

用法：
    py save_tool.py unpack --slot 0
    py save_tool.py unpack --all
    py save_tool.py pack --tag save_data0

实测容器链路：
    save_dataN (gzip)
      -> 3 字节头 E3 FD 07 + b"[ENCRYPTED]" + Base64(AES-128-CBC, 无填充)
      -> 外壳 JSON {"m_SaveDataHeader": ..., "m_SaveDataClass": ...} + b"[END]"
      -> m_SaveDataClass = Base64(gzip(UTF-16LE JSON))，即真正的存档 JSON
"""

import argparse
import base64
import gzip
import os
import sys

from Crypto.Cipher import AES

KEY = b"P7muUfeBOrjSqSA5"
IV = b"ECEVrxP1Onld8Tsw"
# 文件内容 = gzip( [7bit 字符串字节长度][b"[ENCRYPTED]"][Base64(AES-128-CBC 密文)] )
# 开头那几个字节不是文件魔数，而是 .NET BinaryWriter.Write(string)/ReadString()
# 用的 7bit 长度前缀（CommonSaveLoad.WriteFile 正是 binaryWriter.Write(json)）。
# 它必须等于其后面字符串的字节数，长度变了就必须重算，否则 ReadString() 读不完整。
MARK = b"[ENCRYPTED]"
END = b"[END]"

SAVE_DIR = os.path.expanduser(r"~\AppData\LocalLow\KADOKAWA GAMES\METAL MAX Xeno Reborn")
WORK_DIR = r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\assets\saves"

OUTER_KEY = '"m_SaveDataClass":"'


def aes_cbc() -> AES:
    return AES.new(KEY, AES.MODE_CBC, IV)


def unpack(path: str, tag: str, work_dir: str) -> dict:
    raw = gzip.decompress(open(path, "rb").read())
    idx = raw.find(MARK)
    if idx < 0:
        raise ValueError(f"{tag} 未找到 {MARK!r} 标记")

    cipher = base64.b64decode(raw[idx + len(MARK):].strip())
    outer = aes_cbc().decrypt(cipher).decode("utf-8")

    outer_path = os.path.join(work_dir, f"{tag}.outer.json")
    with open(outer_path, "w", encoding="utf-8", newline="") as f:
        f.write(outer)

    body = outer[: outer.rindex("}") + 1]
    import json
    shell = json.loads(body)
    inner_raw = gzip.decompress(base64.b64decode(shell["m_SaveDataClass"]))
    inner = inner_raw.decode("utf-16-le")

    inner_path = os.path.join(work_dir, f"{tag}.inner.json")
    with open(inner_path, "w", encoding="utf-8", newline="") as f:
        f.write(inner)

    return {
        "tag": tag,
        "outer_chars": len(outer),
        "inner_bytes": len(inner_raw),
        "inner_chars": len(inner),
        "header": shell.get("m_SaveDataHeader", ""),
    }


def b64_len(n: int) -> int:
    return 4 * ((n + 2) // 3)


def write7(n: int) -> bytes:
    """与 .NET BinaryWriter.Write7BitEncodedInt 完全一致。"""
    out = []
    while n >= 0x80:
        out.append((n & 0x7F) | 0x80)
        n >>= 7
    out.append(n)
    return bytes(out)


def gzip_with_extra(comp: bytes, extra: bytes) -> bytes:
    """在已压缩 gzip 流头部插入 FEXTRA 字段，解压内容不变，只让字节数可控。"""
    xlen = len(extra).to_bytes(2, "little")
    return comp[:3] + bytes([comp[3] | 0x04]) + comp[4:10] + xlen + extra + comp[10:]


def pack(tag: str, work_dir: str) -> str:
    inner_path = os.path.join(work_dir, f"{tag}.inner.json")
    outer_path = os.path.join(work_dir, f"{tag}.outer.json")
    for p in (inner_path, outer_path):
        if not os.path.exists(p):
            raise FileNotFoundError(p)

    with open(inner_path, encoding="utf-8") as f:
        inner_text = f.read()
    inner_bytes = inner_text.encode("utf-16-le")

    with open(outer_path, encoding="utf-8", newline="") as f:
        outer = f.read()

    start = outer.find(OUTER_KEY)
    if start < 0:
        raise ValueError("外壳中未找到 m_SaveDataClass")
    value_start = start + len(OUTER_KEY)
    value_end = outer.index('"', value_start)
    before = outer[:value_start]
    after = outer[value_end:]
    if END.decode() not in after:
        after = after.rstrip() + END.decode()

    # 注意：必须按 UTF-8 字节数对齐，外壳 header 里有中文
    fixed = len(before.encode("utf-8")) + len(after.encode("utf-8"))

    # AES-CBC 无填充，要求外壳总字节数是 16 的倍数；
    # 通过压缩级别（必要时再加 gzip FEXTRA 字段）把总长凑齐，而不是往 JSON 里塞字节。
    chosen = None
    for level in (9, 8, 7, 6, 5, 4, 3, 2, 1):
        comp = gzip.compress(inner_bytes, compresslevel=level, mtime=0)
        if (fixed + b64_len(len(comp))) % 16 == 0:
            chosen = comp
            break
    if chosen is None:
        base = gzip.compress(inner_bytes, compresslevel=9, mtime=0)
        for extra in range(0, 128):
            comp = gzip_with_extra(base, b"\x00" * extra)
            if (fixed + b64_len(len(comp))) % 16 == 0:
                chosen = comp
                break
    if chosen is None:
        raise RuntimeError("无法把外壳长度凑到 16 字节对齐")

    outer_new = before + base64.b64encode(chosen).decode("ascii") + after
    plain = outer_new.encode("utf-8")
    if len(plain) % 16:
        raise RuntimeError(f"外壳长度 {len(plain)} 未对齐，逻辑有误")

    cipher = base64.b64encode(aes_cbc().encrypt(plain))
    body = MARK + cipher
    payload = write7(len(body)) + body

    out_path = os.path.join(work_dir, f"{tag}.new")
    with open(out_path, "wb") as f:
        f.write(gzip.compress(payload, 9, mtime=0))
    return out_path


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="MMXR save unpack/pack")
    ap.add_argument("mode", choices=("unpack", "pack"))
    ap.add_argument("--slot", type=int, default=0)
    ap.add_argument("--all", action="store_true")
    ap.add_argument("--tag", default="save_data0")
    ap.add_argument("--save-dir", default=SAVE_DIR)
    ap.add_argument("--work-dir", default=WORK_DIR)
    args = ap.parse_args(argv)

    os.makedirs(args.work_dir, exist_ok=True)

    if args.mode == "unpack":
        slots = (
            sorted(f for f in os.listdir(args.save_dir) if f.startswith("save_data"))
            if args.all
            else [f"save_data{args.slot}"]
        )
        for tag in slots:
            path = os.path.join(args.save_dir, tag)
            if not os.path.exists(path):
                print(f"{tag}: 不存在，跳过")
                continue
            info = unpack(path, tag, args.work_dir)
            print(
                "{tag}: 外壳 {outer_chars} 字符 / 内层 {inner_bytes} 字节 {inner_chars} 字符".format(**info)
            )
            print("  header:", info["header"])
    else:
        print("写出", pack(args.tag, args.work_dir))

    return 0


if __name__ == "__main__":
    sys.exit(main())

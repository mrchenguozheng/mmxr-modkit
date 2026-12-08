"""容器级校验：按游戏的读取链完整走一遍，确认写出的文件能被读回来。

链路（与 CommonSaveLoad.ReadFile / SaveManager.SetReadFile 一致）：
    gzip
      -> BinaryReader.ReadString()（7bit 长度前缀 + UTF-8）
      -> Crypt.Decrypt（[ENCRYPTED] + base64 -> AES-128-CBC，PaddingMode.Zeros）
      -> 裁掉 [END] 之后的所有字节（含零填充）
      -> JsonSaveData{ m_SaveDataHeader, m_SaveDataClass }
      -> m_SaveDataClass: base64 -> gzip -> UTF-16LE -> 存档 JSON

用法：
    py verify_container.py assets/saves/save_data3.new
"""

import base64
import gzip
import json
import re
import sys

from Crypto.Cipher import AES

KEY = b"P7muUfeBOrjSqSA5"
IV = b"ECEVrxP1Onld8Tsw"
MARK = b"[ENCRYPTED]"


def aes() -> AES:
    return AES.new(KEY, AES.MODE_CBC, IV)


def read7(data: bytes):
    n = 0
    shift = 0
    i = 0
    while True:
        b = data[i]
        i += 1
        n |= (b & 0x7F) << shift
        if not (b & 0x80):
            break
        shift += 7
    return n, i


def verify(path: str) -> bool:
    raw = open(path, "rb").read()
    try:
        payload = gzip.decompress(raw)
    except Exception as e:
        print(f"✗ gzip 解压失败: {e}")
        return False

    n, i = read7(payload)
    body = payload[i:]
    if n != len(body):
        print(f"✗ 7bit 长度 {n} 与实际 {len(body)} 不符")
        return False
    print(f"✓ 7bit 长度 {n}")

    if not body.startswith(MARK):
        print("✗ 缺少 [ENCRYPTED]")
        return False
    cipher = base64.b64decode(body[len(MARK):])
    if len(cipher) % 16:
        print(f"✗ 密文长度 {len(cipher)} 不是 16 的倍数")
        return False
    print(f"✓ 密文 {len(cipher)} 字节")

    try:
        plain = aes().decrypt(cipher).decode("utf-8")
    except Exception as e:
        print(f"✗ AES 解密/UTF-8 解码失败: {e}")
        return False

    if "[END]" not in plain:
        print("✗ 明文里没有 [END] 终止符")
        return False
    plain = re.sub(r"\[END\].*$", "", plain, flags=re.S)
    try:
        shell = json.loads(plain)
    except Exception as e:
        print(f"✗ 外层 JSON 解析失败: {e}")
        return False
    print("✓ 外层 JSON 解析通过")

    header = shell.get("m_SaveDataHeader") or ""
    cls = shell.get("m_SaveDataClass") or ""
    if not cls:
        print("✗ m_SaveDataClass 为空")
        return False

    try:
        inner_raw = gzip.decompress(base64.b64decode(cls))
        inner = inner_raw.decode("utf-16-le")
        data = json.loads(inner)
    except Exception as e:
        print(f"✗ 内层解压/JSON 解析失败: {e}")
        return False

    print(f"✓ 内层 {len(inner_raw)} 字节 / {len(data)} 个顶层字段")
    if header:
        try:
            json.loads(header)
            print("✓ m_SaveDataHeader 可解析")
        except Exception as e:
            print(f"✗ m_SaveDataHeader 解析失败: {e}")
            return False
    return True


def main() -> int:
    if len(sys.argv) < 2:
        print("用法: py verify_container.py <file.new>")
        return 2
    ok = all(verify(p) for p in sys.argv[1:])
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())

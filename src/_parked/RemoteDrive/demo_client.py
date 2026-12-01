"""RemoteDrive 客户端示例：连 127.0.0.1:47777，发一行、收一行。

用法：
    python remote_drive_demo.py ping
    python remote_drive_demo.py status
    python remote_drive_demo.py goto CHASSIS_PLT_010 480 900 14
    python remote_drive_demo.py manual all 0.8 0.4 3000
    python remote_drive_demo.py follow all
"""

import json
import socket
import sys

HOST = "127.0.0.1"
PORT = 47777


def send(payload: dict, host: str = HOST, port: int = PORT) -> dict:
    line = json.dumps(payload, ensure_ascii=False, separators=(",", ":")) + "\n"
    with socket.create_connection((host, port), timeout=3) as s:
        s.sendall(line.encode("utf-8"))
        data = s.makefile("r", encoding="utf-8").readline()
    return json.loads(data) if data else {}


def main(argv):
    if not argv:
        print(__doc__)
        return 1
    cmd = argv[0]
    if cmd == "ping":
        req = {"cmd": "ping"}
    elif cmd == "status":
        req = {"cmd": "status"}
    elif cmd == "goto":
        car, x, z = argv[1], float(argv[2]), float(argv[3])
        speed = float(argv[4]) if len(argv) > 4 else 12.0
        req = {"cmd": "goto", "car": car, "x": x, "z": z, "speed": speed}
    elif cmd == "manual":
        car, throttle, steer = argv[1], float(argv[2]), float(argv[3])
        ms = float(argv[4]) if len(argv) > 4 else 500.0
        req = {"cmd": "manual", "car": car, "throttle": throttle, "steer": steer, "ms": ms}
    elif cmd in ("stop", "follow"):
        req = {"cmd": cmd, "car": argv[1] if len(argv) > 1 else "all"}
    else:
        print(__doc__)
        return 1

    print(send(req))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

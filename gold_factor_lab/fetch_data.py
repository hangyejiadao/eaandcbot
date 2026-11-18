# -*- coding: utf-8 -*-
"""
fetch_data.py — 抓取黄金及关联品种历史数据（每个任务独立子进程 + 超时，避免 MT5 Python 阻塞）。

用法:
    python fetch_data.py            # 抓取全部
    python fetch_data.py --check    # 只打印任务清单
"""
import argparse
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
DATA_DIR = os.path.join(HERE, "data")
os.makedirs(DATA_DIR, exist_ok=True)

# (symbol, timeframe, start)  start 必须 >= 该品种数据起点，否则 MT5 Python 可能阻塞
JOBS = [
    ("XAUUSDm", "D1", "2014-01-01"),
    ("XAUUSDm", "H4", "2018-01-01"),
    ("XAUUSDm", "H1", "2021-01-01"),
    ("DXYm",    "D1", "2019-03-01"),
    ("DXYm",    "H4", "2019-03-01"),
    ("US500m",  "D1", "2019-01-01"),
    ("US30m",   "D1", "2019-01-01"),
    ("JP225m",  "D1", "2019-01-01"),
    ("HK50m",   "D1", "2019-01-01"),
    ("BTCUSDm", "D1", "2019-01-01"),
    ("BTCUSDm", "H4", "2019-01-01"),
]

TIMEOUT = 75  # 秒


def python_exe():
    return sys.executable


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    args = ap.parse_args()

    if args.check:
        for s, tf, st in JOBS:
            print(f"{s:10s} {tf:3s} from {st}")
        return

    ok, fail = 0, 0
    for symbol, tf, start in JOBS:
        out = os.path.join(DATA_DIR, f"{symbol}_{tf}.csv")
        cmd = [python_exe(), os.path.join(HERE, "fetch_one.py"), symbol, tf, start, out]
        try:
            p = subprocess.run(cmd, capture_output=True, text=True, timeout=TIMEOUT, encoding="utf-8", errors="replace")
            msg = (p.stdout or "").strip().splitlines()
            line = msg[-1] if msg else (p.stderr or "").strip().splitlines()[-1:] or [""]
            print(f"[{symbol} {tf}] rc={p.returncode} {line}", flush=True)
            if p.returncode == 0:
                ok += 1
            else:
                fail += 1
        except subprocess.TimeoutExpired:
            print(f"[{symbol} {tf}] TIMEOUT >{TIMEOUT}s，跳过", flush=True)
            fail += 1

    print(f"\n完成: 成功 {ok}，失败/超时 {fail}", flush=True)


if __name__ == "__main__":
    main()

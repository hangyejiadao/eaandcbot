"""按年分段拉取历史数据，合并去重后存 CSV。

系列：XAUUSD H4/D1、EURUSD H4/D1（美元代理，Market Watch 已选）、DXY D1（试拉）。
令牌由 mcp_client 从环境变量读取。
"""
import sys
import time

import pandas as pd

sys.path.insert(0, "src")
from mcp_client import McpClient, McpError

client = McpClient()

SERIES = [
    ("XAUUSD", "H4"),
    ("XAUUSD", "D1"),
    ("EURUSD", "H4"),
    ("EURUSD", "D1"),
    ("DXY", "D1"),
]

START_YEAR = 2004
END_YEAR = 2026  # 拉到 2027-01-01 之前（不含），覆盖当前未收盘周期，分析时再剔除末根


def pull(symbol, period):
    frames = []
    for year in range(START_YEAR, END_YEAR + 1):
        dfrom = f"{year}-01-01T00:00:00Z"
        dto = f"{year + 1}-01-01T00:00:00Z"
        try:
            r = client.call_tool("get_chart_history", {
                "symbol": symbol, "period": period,
                "datetime_from": dfrom, "datetime_to": dto,
                "limit": 100000,
            })
        except McpError as e:
            print(f"  {symbol} {period} {year}: ERROR {e}")
            return None
        hist = r.get("history", []) if isinstance(r, dict) else []
        if hist:
            frames.append(pd.DataFrame(hist))
            print(f"  {symbol} {period} {year}: {len(hist)} bars")
        time.sleep(0.2)
    if not frames:
        return None
    df = pd.concat(frames, ignore_index=True)
    df["time"] = pd.to_datetime(df["time"])
    df = df.drop_duplicates(subset="time").sort_values("time").reset_index(drop=True)
    return df


for symbol, period in SERIES:
    print(f"== pulling {symbol} {period} ==")
    df = pull(symbol, period)
    if df is None or df.empty:
        print(f"  -> NO DATA for {symbol} {period}")
        continue
    path = f"data/{symbol}_{period}.csv"
    df.to_csv(path, index=False)
    print(f"  -> saved {path}: {len(df)} bars, {df['time'].iloc[0]} .. {df['time'].iloc[-1]}, "
          f"median spread={df['spread'].median()}")

# -*- coding: utf-8 -*-
"""
pull_intraday.py — 按年分段拉取 XAUUSD 日内周期历史数据（M1/M5/M15/M30/H1），
合并去重后存 CSV。复用现有 factor-mining 的 MCP 客户端。

用法: python src/pull_intraday.py
令牌: 从环境变量 MT5_MCP_TOKEN 读取。
"""
import sys
import os
import time
import pandas as pd

# 复用现有 MCP 客户端
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                                "factor-mining", "src"))
from mcp_client import McpClient, McpError

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_DIR = os.path.join(BASE_DIR, "data")
os.makedirs(DATA_DIR, exist_ok=True)

# 要拉的品种和周期
SERIES = [
    ("XAUUSD", "M1"),
    ("XAUUSD", "M5"),
    ("XAUUSD", "M15"),
    ("XAUUSD", "M30"),
    ("XAUUSD", "H1"),
]

# M1/M5 数据量太大，只拉近几年；M15/M30/H1 可以拉更长
PERIOD_YEARS = {
    "M1": 2,   # M1 只拉最近2年（每根1分钟，一年约37万根）
    "M5": 4,   # M5 拉最近4年
    "M15": 8,  # M15 拉最近8年
    "M30": 10, # M30 拉最近10年
    "H1": 15,  # H1 拉最近15年
}

client = McpClient()


def pull(symbol: str, period: str):
    """按年分段拉取指定品种和周期的历史数据。"""
    years_back = PERIOD_YEARS.get(period, 5)
    start_year = 2026 - years_back + 1

    frames = []
    for year in range(start_year, 2027):
        dfrom = f"{year}-01-01T00:00:00Z"
        dto = f"{year + 1}-01-01T00:00:00Z"
        try:
            r = client.call_tool("get_chart_history", {
                "symbol": symbol,
                "period": period,
                "datetime_from": dfrom,
                "datetime_to": dto,
                "limit": 500000,
            })
        except McpError as e:
            print(f"  {symbol} {period} {year}: ERROR {e}")
            continue

        hist = r.get("history", []) if isinstance(r, dict) else []
        if hist:
            frames.append(pd.DataFrame(hist))
            print(f"  {symbol} {period} {year}: {len(hist)} bars")
        time.sleep(0.3)

    if not frames:
        print(f"  -> NO DATA for {symbol} {period}")
        return None

    df = pd.concat(frames, ignore_index=True)
    df["time"] = pd.to_datetime(df["time"])
    df = df.drop_duplicates(subset="time").sort_values("time").reset_index(drop=True)
    return df


def main():
    for symbol, period in SERIES:
        print(f"\n== pulling {symbol} {period} ({PERIOD_YEARS[period]} years) ==")
        df = pull(symbol, period)
        if df is None or df.empty:
            print(f"  -> NO DATA for {symbol} {period}")
            continue

        path = os.path.join(DATA_DIR, f"{symbol}_{period}.csv")
        df.to_csv(path, index=False)
        n_bars = len(df)
        t0 = df["time"].iloc[0]
        t1 = df["time"].iloc[-1]
        med_spread = df["spread"].median() if "spread" in df.columns else "N/A"
        print(f"  -> saved {path}: {n_bars} bars, {t0} .. {t1}, median spread={med_spread}")


if __name__ == "__main__":
    main()

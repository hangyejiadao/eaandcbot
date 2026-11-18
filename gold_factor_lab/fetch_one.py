# -*- coding: utf-8 -*-
"""
fetch_one.py — 单品种单周期抓取（由 fetch_data.py 以子进程+超时方式调用）。
用法: python fetch_one.py SYMBOL TF START OUT
TF: D1/H4/H1
"""
import sys
import datetime as dt

import pandas as pd
import MetaTrader5 as mt5

TF_MAP = {
    "D1": mt5.TIMEFRAME_D1,
    "H4": mt5.TIMEFRAME_H4,
    "H1": mt5.TIMEFRAME_H1,
}


def main():
    symbol, tf_name, start_s, out = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
    tf = TF_MAP[tf_name]
    start = dt.datetime.strptime(start_s, "%Y-%m-%d")
    end = dt.datetime.now() + dt.timedelta(days=1)

    if not mt5.initialize():
        print(f"INIT_FAIL {mt5.last_error()}", flush=True)
        sys.exit(2)

    # 若品种未在 Market Watch 中，尝试选中（失败不致命）
    info = mt5.symbol_info(symbol)
    if info is not None and not info.visible:
        mt5.symbol_select(symbol, True)

    rates = mt5.copy_rates_range(symbol, tf, start, end)
    mt5.shutdown()

    if rates is None or len(rates) == 0:
        print(f"NO_DATA {symbol} {tf_name} {mt5.last_error()}", flush=True)
        sys.exit(3)

    df = pd.DataFrame(rates)
    df["time"] = pd.to_datetime(df["time"], unit="s")
    df = df[["time", "open", "high", "low", "close", "tick_volume", "spread"]]
    df = df.rename(columns={"tick_volume": "volume"})
    df.to_csv(out, index=False, encoding="utf-8-sig")
    print(f"OK {symbol} {tf_name} {len(df)} {df['time'].min()} {df['time'].max()}", flush=True)


if __name__ == "__main__":
    main()

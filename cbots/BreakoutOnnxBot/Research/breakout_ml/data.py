"""OHLC 数据加载、质量审计与合成行情生成器。

真实行情来源：通过 cTrader Desktop MCP 下载的 UTC OHLC CSV（见 ctrader_mcp.py）。
合成数据仅用于端到端验证管线正确性；基于合成数据训练的模型只是管线产物，
永远不能作为生产模型。
"""

from __future__ import annotations

import numpy as np
import pandas as pd

# 标准 OHLC 列名，加载与审计共用
OHLC_COLUMNS = ["open", "high", "low", "close"]
# 兼容的时间列命名（含 cTrader MCP 下载器输出的 TimeUtc）
TIME_COLUMN_NAMES = {"time", "datetime", "date", "timestamp", "timeutc"}


def load_ohlc_csv(path: str) -> pd.DataFrame:
    """加载 UTC 时区的 OHLC CSV，清洗后按时间索引返回。

    参数：
        path: CSV 文件路径。

    返回：
        pd.DataFrame: 以 UTC 时间戳为索引，列为 open/high/low/close（+可选 volume）。

    异常：
        ValueError: 找不到时间列或缺少 OHLC 列时抛出。

    注意：
        时间列去重（保留首条）并升序排序，保证索引唯一、单调，
        这是后续时序切分与泄漏审计的前提。
    """
    df = pd.read_csv(path)
    df.columns = [str(c).lower() for c in df.columns]  # 列名统一小写，兼容 TimeUtc/Open 等写法
    time_col = next((c for c in df.columns if c in TIME_COLUMN_NAMES), None)
    if time_col is None:
        raise ValueError(f"No time column found in {path}; columns: {list(df.columns)}")
    df[time_col] = pd.to_datetime(df[time_col], utc=True)  # 统一转为 UTC
    df = df.rename(columns={time_col: "time"})
    missing = [c for c in OHLC_COLUMNS if c not in df.columns]
    if missing:
        raise ValueError(f"Missing OHLC columns: {missing}")
    keep = ["time", *OHLC_COLUMNS] + (["volume"] if "volume" in df.columns else [])
    df = df[keep].drop_duplicates(subset="time", keep="first").sort_values("time")
    df = df.reset_index(drop=True).set_index("time")
    for c in OHLC_COLUMNS:
        df[c] = df[c].astype(float)
    return df


def audit_ohlc(df: pd.DataFrame) -> dict:
    """结构化质量审计：统计缺失/非法值，返回报告字典。

    参数：
        df: 以时间为索引的 OHLC 数据框。

    返回：
        dict: 条数、时间跨度、单调性、NaN/非正值/高低倒挂/零区间统计。

    异常：
        ValueError: 数据为空或索引不单调（致命问题，直接中止管线）。
    """
    report = {
        "bars": int(len(df)),
        "span_start": str(df.index.min()),
        "span_end": str(df.index.max()),
        "time_sorted_monotonic": bool(df.index.is_monotonic_increasing),
    }
    if len(df) == 0:
        raise ValueError("Empty dataset.")
    if not report["time_sorted_monotonic"]:
        raise ValueError("Index is not monotonically increasing after sort; aborting.")
    report["nans"] = int(df[OHLC_COLUMNS].isna().sum().sum())
    report["nonpositive"] = int((df[OHLC_COLUMNS] <= 0).sum().sum())
    report["high_lt_low"] = int((df["high"] < df["low"]).sum())
    report["zero_range_bars"] = int((df["high"] - df["low"] < 1e-12).sum())
    return report


def clean_ohlc(df: pd.DataFrame) -> pd.DataFrame:
    """剔除结构非法K线（NaN / 非正值 / 高低倒挂），返回清理后的副本。

    参数：
        df: 以时间为索引的 OHLC 数据框。

    返回：
        pd.DataFrame: 仅含合法K线的数据框（不修改入参）。
    """
    bad = (
        df[OHLC_COLUMNS].isna().any(axis=1)
        | (df[OHLC_COLUMNS] <= 0).any(axis=1)
        | (df["high"] < df["low"])
    )
    return df[~bad]


def generate_synthetic_ohlc(
    n_bars: int = 15000, seed: int = 42, start_utc: str = "2020-01-06 00:00"
) -> pd.DataFrame:
    """生成区间切换式的合成小时K线（周一至周五），用于管线验证。

    参数：
        n_bars: 目标K线根数。
        seed: 随机种子（保证可重复）。
        start_utc: 起点时间（UTC）。

    返回：
        pd.DataFrame: 以时间为索引的 OHLC 数据框。

    说明：
        趋势段（带漂移的随机游走）与震荡段（围绕锚点的均值回归）交替出现，
        并随机注入突破通道后回落的假突破毛刺，
        保证数据中同时存在真突破与假突破，标注才有类别区分度。
    """
    rng = np.random.default_rng(seed)
    start = pd.Timestamp(start_utc, tz="UTC")
    rows: list[tuple] = []
    price = 100.0
    t = start
    # 初始状态：震荡段，锚点即当前价格
    regime = "range"
    anchor = price
    band = 0.008
    drift = 0.0
    vol = 0.001
    pending_fake = 0  # 假突破后的强制回拉剩余根数

    while len(rows) < n_bars:
        if t.weekday() >= 5:  # 跳过周末，模拟外汇交易时段
            t += pd.Timedelta(hours=1)
            continue
        if not rows or rng.random() < 0.008:  # 低概率切换市场状态
            regime = rng.choice(["up", "down", "range"], p=[0.33, 0.33, 0.34])
            if regime == "range":
                anchor, band = price, rng.uniform(0.004, 0.010)
                vol = rng.uniform(0.0006, 0.0016)
            else:
                drift = rng.uniform(0.0003, 0.0012) * (1 if regime == "up" else -1)
                vol = rng.uniform(0.0012, 0.0030)

        if regime == "range":
            # 均值回归：向锚点回拉 + 噪声；接近通道边缘时可能注入假突破
            pull = (anchor - price) * rng.uniform(0.03, 0.10)
            ret = pull + rng.normal(0.0, vol)
            if pending_fake > 0:
                ret += -np.sign(price - anchor) * rng.uniform(0.002, 0.005)
                pending_fake -= 1
            elif abs(price - anchor) > band * 0.6 and rng.random() < 0.015:
                ret = np.sign(price - anchor) * rng.uniform(band * 1.1, band * 2.0)
                pending_fake = int(rng.integers(2, 6))
        else:
            ret = drift + rng.normal(0.0, vol)

        o = price
        c = price * (1.0 + ret)
        # 上下影线：在实体外随机延伸，模拟真实K线结构
        wick_up = abs(rng.normal(0.0, vol * 0.7))
        wick_dn = abs(rng.normal(0.0, vol * 0.7))
        h = max(o, c) + wick_up
        l = min(o, c) - wick_dn
        rows.append((t, o, h, l, c))
        price = c
        t += pd.Timedelta(hours=1)

    df = pd.DataFrame(rows, columns=["time", *OHLC_COLUMNS])
    df[OHLC_COLUMNS] = df[OHLC_COLUMNS].round(6)
    return df.set_index("time")

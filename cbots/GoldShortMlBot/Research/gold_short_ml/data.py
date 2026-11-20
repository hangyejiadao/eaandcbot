"""M5 CSV 读取与质量审计。

输入必须是 UTC 已收盘 K 线；本模块不填补缺口、不重写价格，避免把未来信息或
人工插值引入训练集。
"""
from __future__ import annotations

from pathlib import Path
import numpy as np
import pandas as pd

REQUIRED_COLUMNS = ["time", "open", "high", "low", "close", "volume"]

def load_m5_csv(path: str | Path) -> pd.DataFrame:
    """读取并规范化 M5 OHLCV。

    Args:
        path: CSV 路径；时间列名为 time，必须可解析为 UTC。

    Returns:
        按 time 升序、去重且数值列为 float64 的 DataFrame。

    Raises:
        ValueError: 缺列、重复时间、非有限值或 OHLC 不变量失败。
    """
    frame = pd.read_csv(path)
    missing = [name for name in REQUIRED_COLUMNS if name not in frame.columns]
    if missing:
        raise ValueError(f"CSV 缺少列: {missing}")
    frame = frame[REQUIRED_COLUMNS].copy()
    frame["time"] = pd.to_datetime(frame["time"], utc=True, errors="raise")
    for name in REQUIRED_COLUMNS[1:]:
        frame[name] = pd.to_numeric(frame[name], errors="raise").astype(float)
    frame = frame.sort_values("time").reset_index(drop=True)
    audit_m5(frame)
    return frame

def audit_m5(frame: pd.DataFrame) -> None:
    """执行不会静默修复的结构审计。

    Args:
        frame: 已完成列名和类型规范化的行情。

    Returns:
        None。

    Raises:
        ValueError: 数据为空、时间重复、价格/成交量非法或 OHLC 关系错误。
    """
    if frame.empty:
        raise ValueError("行情为空")
    if frame["time"].duplicated().any():
        raise ValueError("存在重复时间戳")
    numeric = frame[REQUIRED_COLUMNS[1:]].to_numpy(float)
    if not np.isfinite(numeric).all():
        raise ValueError("存在 NaN 或无穷值")
    if (frame[["open", "high", "low", "close"]] <= 0).any().any() or (frame["volume"] < 0).any():
        raise ValueError("价格必须为正且 volume 不得为负")
    if ((frame["high"] < frame[["open", "close", "low"]].max(axis=1)) |
        (frame["low"] > frame[["open", "close", "high"]].min(axis=1))).any():
        raise ValueError("OHLC 高低价关系非法")

def generate_synthetic_m5(bars: int = 12000, seed: int = 42) -> pd.DataFrame:
    """生成只用于管线冒烟测试的合成 M5 行情。

    Args:
        bars: K 线数量，至少 3000。
        seed: 随机种子，保证重复性。

    Returns:
        符合输入合同的合成 DataFrame；不可用于策略有效性结论。

    Raises:
        ValueError: bars 小于 3000。
    """
    if bars < 3000:
        raise ValueError("合成数据至少需要 3000 根")
    rng = np.random.default_rng(seed)
    returns = rng.normal(0.0, 0.00045, bars) + np.sin(np.arange(bars) / 300.0) * 0.00005
    close = 1900.0 * np.exp(np.cumsum(returns))
    open_ = np.r_[close[0], close[:-1]]
    width = np.maximum(close * rng.uniform(0.00015, 0.0008, bars), 0.1)
    high = np.maximum(open_, close) + width * rng.uniform(0.2, 1.0, bars)
    low = np.minimum(open_, close) - width * rng.uniform(0.2, 1.0, bars)
    volume = rng.lognormal(7.0, 0.45, bars)
    return pd.DataFrame({
        "time": pd.date_range("2020-01-01", periods=bars, freq="5min", tz="UTC"),
        "open": open_, "high": high, "low": low, "close": close, "volume": volume,
    })

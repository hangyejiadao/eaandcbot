"""首触达标签、数据集构建和严格时序切分。"""
from __future__ import annotations

import numpy as np
import pandas as pd

from . import config as cfg


def add_first_touch_labels(frame: pd.DataFrame) -> pd.DataFrame:
    """按未来 10 根内先触达 ±1.5 ATR 障碍生成上涨/下跌标签。

    Args:
        frame: compute_features 输出，必须含 close、high、low、atr14。

    Returns:
        新 DataFrame，新增 label；上障碍先触达为 1，下障碍先触达为 0，
        同根双触达、窗口内均未触达或未来数据不足均为 NaN。

    Notes:
        同根同时触达无法从 OHLC 判断先后，按设计方案剔除而不是主观排序。
    """
    out = frame.copy()
    labels = np.full(len(out), np.nan)
    high = out["high"].to_numpy(float)
    low = out["low"].to_numpy(float)
    close = out["close"].to_numpy(float)
    atr = out["atr14"].to_numpy(float)
    for i in range(len(out) - cfg.FORWARD_BARS):
        if not np.isfinite(atr[i]) or atr[i] <= 0:
            continue
        upper = close[i] + cfg.BARRIER_ATR * atr[i]
        lower = close[i] - cfg.BARRIER_ATR * atr[i]
        for j in range(i + 1, i + cfg.FORWARD_BARS + 1):
            hit_up = high[j] >= upper
            hit_down = low[j] <= lower
            if hit_up and hit_down:
                break
            if hit_up:
                labels[i] = 1.0
                break
            if hit_down:
                labels[i] = 0.0
                break
    out["label"] = labels
    return out


def build_dataset(frame: pd.DataFrame) -> pd.DataFrame:
    """剔除未预热、无标签和非有限特征行，形成冻结训练表。

    Args:
        frame: 已添加 label 的特征表。

    Returns:
        含 time、source_index、label 和全部冻结特征的时序数据集。

    Raises:
        ValueError: 清洗后样本过少或只剩单一类别。
    """
    work = frame.copy()
    work["source_index"] = np.arange(len(work))
    columns = ["time", "source_index", "label", *cfg.FEATURE_ORDER]
    dataset = work[columns].dropna().copy()
    finite = np.isfinite(dataset[cfg.FEATURE_ORDER].to_numpy(float)).all(axis=1)
    dataset = dataset.loc[finite].reset_index(drop=True)
    if len(dataset) < 500:
        raise ValueError(f"有效样本仅 {len(dataset)}，至少需要 500")
    if dataset["label"].nunique() < 2:
        raise ValueError("数据集只有一个类别，不能训练二分类模型")
    return dataset


def time_ordered_split(dataset: pd.DataFrame) -> dict[str, pd.DataFrame]:
    """按 60/20/20 时序切分，并在边界前清除标签前视窗口。

    Args:
        dataset: build_dataset 输出，必须按时间递增。

    Returns:
        train、valid、test 三段；不打乱，训练和验证末端各 purge 10 个样本。

    Raises:
        ValueError: 任一分段为空或缺少两个类别。
    """
    n = len(dataset)
    train_end = int(n * cfg.TRAIN_RATIO)
    valid_end = int(n * (cfg.TRAIN_RATIO + cfg.VALID_RATIO))
    purge = cfg.FORWARD_BARS
    splits = {
        "train": dataset.iloc[:max(0, train_end - purge)].copy(),
        "valid": dataset.iloc[train_end:max(train_end, valid_end - purge)].copy(),
        "test": dataset.iloc[valid_end:].copy(),
    }
    for name, part in splits.items():
        if part.empty or part["label"].nunique() < 2:
            raise ValueError(f"{name} 分段为空或缺少两个类别")
    return splits

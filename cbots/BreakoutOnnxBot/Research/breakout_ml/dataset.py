"""数据集构建、严格时序切分与泄漏审计（设计文档 §8）。

切分严格按事件时间先后（禁止任何随机打乱）。泄漏审计对抽样事件做
「数据截断到事件K线 -> 从头重算特征 -> 重放事件判定」的比对，
任何未来函数都会在此暴露为特征值不一致。
"""

from __future__ import annotations

import numpy as np
import pandas as pd

from . import config as cfg


def build_dataset(feats: pd.DataFrame, events: pd.DataFrame) -> pd.DataFrame:
    """把事件行的滚动特征与事件级特征合并为训练数据集。

    参数：
        feats: features.py 输出的逐根特征框（时间索引）。
        events: labels.py 输出的带标签事件表（含 event_time 列）。

    返回：
        pd.DataFrame: 每行一个突破事件，列 = FEATURE_ORDER + label/event_time/
        direction_raw，按事件时间升序（保证后续时序切分天然有序）。

    注意：
        事件级特征（labels.py 产出，如 breakout_atr_margin/direction）从事件行取，
        其余特征从事件K线的滚动特征行取；两类特征都不含未来数据。
    """
    if events.empty:
        return pd.DataFrame()
    rows: list[dict] = []
    for _, ev in events.iterrows():
        t = ev["event_time"]
        bar_row = feats.loc[t]  # 事件K线收盘时点的滚动特征快照
        row: dict = {}
        for name in cfg.FEATURE_ORDER:
            if name in ev.index:
                row[name] = float(ev[name])  # 事件级特征（labels.py 计算）
            else:
                row[name] = float(bar_row[name])  # 逐根滚动特征（features.py 计算）
        row["label"] = int(ev["label"])
        row["event_time"] = t
        row["direction_raw"] = int(ev["direction"])
        rows.append(row)
    ds = pd.DataFrame(rows).sort_values("event_time").reset_index(drop=True)
    return ds


def time_ordered_split(ds: pd.DataFrame) -> dict[str, pd.DataFrame]:
    """按事件时间先后做 70/15/15 时序切分（设计文档 §8）。

    参数：
        ds: build_dataset 输出（已按时间升序）。

    返回：
        dict: {"train": ..., "valid": ..., "test": ...} 三个子集，
        行序保持时间顺序，绝不打乱。
    """
    n = len(ds)
    train_end = int(n * cfg.TRAIN_RATIO)
    valid_end = train_end + int(n * cfg.VALID_RATIO)
    return {
        "train": ds.iloc[:train_end].reset_index(drop=True),
        "valid": ds.iloc[train_end:valid_end].reset_index(drop=True),
        "test": ds.iloc[valid_end:].reset_index(drop=True),
    }


def leakage_audit(
    df: pd.DataFrame, ds: pd.DataFrame, n_samples: int = 100, seed: int = 12345
) -> dict:
    """未来函数实测检查：截断重算抽样事件并与数据集逐特征比对。

    参数：
        df: OHLC 数据框（时间索引）。
        ds: build_dataset 输出。
        n_samples: 抽样事件数（上限）。
        seed: 抽样随机种子（保证可重复）。

    返回：
        dict: {"sampled", "checked_events", "feature_mismatches", "leakage_ok"}。
        leakage_ok 为 True 要求至少检查到一个事件且全部特征一致。

    原理：
        把数据截断到事件K线为止，从头重算滚动特征并重放事件判定；
        若管线任何环节读了未来数据，重算值与数据集值必然不同。
    """
    from .features import compute_rolling_features
    from .labels import _evaluate_bar

    if ds.empty:
        return {"sampled": 0, "checked_events": 0, "feature_mismatches": [], "leakage_ok": False}
    sample = ds.sample(n=min(n_samples, len(ds)), random_state=seed)
    mismatches: list[tuple] = []
    checked = 0
    for _, row in sample.iterrows():
        t = row["event_time"]
        pos = df.index.get_loc(t)
        if pos < cfg.BREAKOUT_LOOKBACK:
            continue
        sub = df.iloc[: pos + 1]  # 数据截断到事件K线（含）
        feats_t = compute_rolling_features(sub)
        ev = _evaluate_bar(sub, feats_t, len(sub) - 1)  # 重放该K线的事件判定
        if ev is None:
            continue
        checked += 1
        bar_row = feats_t.iloc[-1]
        for name in cfg.FEATURE_ORDER:
            # 事件级特征取事件字典，其余取滚动特征行
            expect = ev[name] if name in ev else bar_row[name]
            got = row[name]
            if pd.isna(expect) and pd.isna(got):
                continue
            if not np.isclose(float(expect), float(got), rtol=1e-6, atol=1e-9):
                mismatches.append((str(t), name, float(got), float(expect)))
    return {
        "sampled": int(len(sample)),
        "checked_events": checked,
        "feature_mismatches": mismatches,
        "leakage_ok": bool(checked > 0 and len(mismatches) == 0),
    }

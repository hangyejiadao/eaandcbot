"""LightGBM 训练、训练集标准化和时序评估。"""
from __future__ import annotations

import json
from pathlib import Path

import lightgbm as lgb
import numpy as np
from sklearn.metrics import brier_score_loss, precision_score, recall_score, roc_auc_score

from . import config as cfg


def fit_scaler(train) -> dict:
    """只使用训练段拟合固定 scaler，防止验证/测试统计泄漏。

    Args:
        train: 含冻结特征列的训练 DataFrame。

    Returns:
        可直接写入 scaler.json 的字典；常量列按 mean=0、std=1 中性化。
    """
    stats = {}
    for name in cfg.FEATURE_ORDER:
        values = train[name].to_numpy(float)
        mean = float(np.mean(values))
        std = float(np.std(values, ddof=0))
        if not np.isfinite(mean) or not np.isfinite(std) or std < 1e-12:
            mean, std = 0.0, 1.0
        stats[name] = {"mean": mean, "std": std}
    return {"feature_order": list(cfg.FEATURE_ORDER), "stats": stats}


def standardize(frame, scaler: dict) -> np.ndarray:
    """按冻结顺序应用训练段 scaler。

    Args:
        frame: 含全部特征列的数据段。
        scaler: fit_scaler 返回值。

    Returns:
        float32 二维张量，形状为 [样本数, 28]。
    """
    result = np.empty((len(frame), cfg.N_FEATURES), dtype=np.float32)
    for index, name in enumerate(cfg.FEATURE_ORDER):
        stat = scaler["stats"][name]
        result[:, index] = (frame[name].to_numpy(float) - stat["mean"]) / stat["std"]
    return result


def _metrics(y_true: np.ndarray, probability: np.ndarray, threshold: float = 0.62) -> dict:
    """计算分类与阈值信号指标。

    Args:
        y_true: 0/1 标签。
        probability: 上涨概率。
        threshold: 强信号阈值。

    Returns:
        AUC、Brier、精确率、召回率和信号占比。
    """
    prediction = (probability >= threshold).astype(int)
    return {
        "n": int(len(y_true)),
        "positive_rate": float(np.mean(y_true)),
        "auc": float(roc_auc_score(y_true, probability)),
        "brier": float(brier_score_loss(y_true, probability)),
        "precision_at_062": float(precision_score(y_true, prediction, zero_division=0)),
        "recall_at_062": float(recall_score(y_true, prediction, zero_division=0)),
        "signal_rate_at_062": float(np.mean(prediction)),
    }


def train_model(splits: dict, out_dir: str | Path, seed: int = 42) -> dict:
    """训练受约束的 LightGBM，并输出模型、scaler 和评估指标。

    Args:
        splits: time_ordered_split 返回的 train/valid/test。
        out_dir: 产物目录。
        seed: 随机种子。

    Returns:
        包含 model、scaler、metrics 和标准化测试张量的字典。

    Raises:
        RuntimeError: 模型训练后没有有效迭代轮数。
    """
    out_dir = Path(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    scaler = fit_scaler(splits["train"])
    (out_dir / "scaler.json").write_text(json.dumps(scaler, ensure_ascii=False, indent=2), encoding="utf-8")
    x_train = standardize(splits["train"], scaler)
    x_valid = standardize(splits["valid"], scaler)
    x_test = standardize(splits["test"], scaler)
    y_train = splits["train"]["label"].to_numpy(int)
    y_valid = splits["valid"]["label"].to_numpy(int)
    y_test = splits["test"]["label"].to_numpy(int)
    positives = max(1, int(np.sum(y_train == 1)))
    negatives = max(1, int(np.sum(y_train == 0)))

    model = lgb.LGBMClassifier(
        objective="binary", learning_rate=0.03, num_leaves=31, max_depth=6,
        min_child_samples=150, colsample_bytree=0.8, subsample=0.8,
        subsample_freq=1, reg_alpha=0.3, reg_lambda=0.7, n_estimators=1200,
        scale_pos_weight=negatives / positives, random_state=seed, n_jobs=-1,
        verbosity=-1,
    )
    model.fit(
        x_train, y_train, eval_set=[(x_valid, y_valid)], eval_metric="auc",
        callbacks=[lgb.early_stopping(50, verbose=False)],
    )
    if not model.booster_.best_iteration:
        raise RuntimeError("LightGBM 未产生有效最佳迭代")
    model.booster_.save_model(str(out_dir / "model.txt"))
    probability = {
        "train": model.predict_proba(x_train)[:, 1],
        "valid": model.predict_proba(x_valid)[:, 1],
        "test": model.predict_proba(x_test)[:, 1],
    }
    metrics = {
        "best_iteration": int(model.booster_.best_iteration),
        "feature_count": cfg.N_FEATURES,
        "train": _metrics(y_train, probability["train"]),
        "valid": _metrics(y_valid, probability["valid"]),
        "test": _metrics(y_test, probability["test"]),
        "importance": [
            {"feature": name, "gain": float(gain)}
            for name, gain in sorted(
                zip(cfg.FEATURE_ORDER, model.booster_.feature_importance(importance_type="gain")),
                key=lambda item: -item[1],
            )
        ],
    }
    (out_dir / "metrics.json").write_text(json.dumps(metrics, ensure_ascii=False, indent=2), encoding="utf-8")
    return {"model": model, "scaler": scaler, "metrics": metrics, "x_test": x_test, "y_test": y_test}

"""LightGBM 训练、评估与标准化参数持久化（设计文档 §9）。

scaler 只在训练集上拟合，推理端原样复用。常量特征（std≈0）按 mean=0/std=1
中性化处理：既不改变输入张量的形状契约，也不会产生除零（设计文档 §9：
常量特征中性化，不从契约中剔除）。
"""

from __future__ import annotations

import json
from pathlib import Path

import lightgbm as lgb
import numpy as np
import pandas as pd
from sklearn.metrics import (
    brier_score_loss,
    precision_score,
    recall_score,
    roc_auc_score,
)

from . import config as cfg

# 开仓概率阈值（设计文档 §5.3），用于评估与漂移监控口径
PROB_THRESHOLD = 0.65


def fit_scaler(train_ds: pd.DataFrame) -> dict:
    """仅用训练集拟合每个特征的均值与标准差。

    参数：
        train_ds: 训练集（含全部 FEATURE_ORDER 列）。

    返回：
        dict: {"feature_order": [...], "stats": {特征名: {"mean", "std"}}}，
        与 cBot 端 scaler.json 格式一致。

    注意：
        使用总体标准差（ddof=0），与后续 C# 端实现保持一致的口径；
        常量特征（std 过小）写 mean=0/std=1，保持 22 维契约形状不变。
    """
    stats = {}
    for name in cfg.FEATURE_ORDER:
        x = train_ds[name].astype(float)
        mean, std = float(x.mean()), float(x.std(ddof=0))
        if not np.isfinite(mean) or not np.isfinite(std) or std < 1e-12:
            mean, std = 0.0, 1.0  # 常量特征中性化
        stats[name] = {"mean": mean, "std": std}
    return {"feature_order": list(cfg.FEATURE_ORDER), "stats": stats}


def standardize(ds: pd.DataFrame, scaler: dict) -> np.ndarray:
    """用冻结的 scaler 标准化样本，输出 float32 张量（ONNX 输入契约）。

    参数：
        ds: 数据集（含全部 FEATURE_ORDER 列）。
        scaler: fit_scaler 的输出。

    返回：
        np.ndarray: float32，形状 [样本数, N_FEATURES]，列序 = FEATURE_ORDER。
    """
    out = np.empty((len(ds), cfg.N_FEATURES), dtype=np.float32)
    for j, name in enumerate(cfg.FEATURE_ORDER):
        s = scaler["stats"][name]
        out[:, j] = (ds[name].astype(float) - s["mean"]) / s["std"]
    return out


def _metrics(y: np.ndarray, prob: np.ndarray) -> dict:
    """按概率阈值 0.65 计算二分类评估指标。

    参数：
        y: 真实标签（0/1）。
        prob: 模型输出的有效突破概率。

    返回：
        dict: 样本数、类别数、AUC、Brier、阈值处精确率/召回率、信号占比。
        AUC 在两个类别都缺失时为 None（单类别数据无法计算）。
    """
    pred = (prob >= PROB_THRESHOLD).astype(int)
    n_pos = int(np.sum(y == 1))
    n_neg = int(np.sum(y == 0))
    return {
        "n": int(len(y)),
        "pos": n_pos,
        "neg": n_neg,
        "auc": float(roc_auc_score(y, prob)) if n_pos > 0 and n_neg > 0 else None,
        "brier": float(brier_score_loss(y, prob)),
        "precision_at_threshold": float(precision_score(y, pred, zero_division=0)),
        "recall_at_threshold": float(recall_score(y, pred, zero_division=0)),
        "signal_rate": float(np.mean(pred)),
    }


def _calibration_bins(y: np.ndarray, prob: np.ndarray, n_bins: int = 10) -> list[dict]:
    """概率校准检查：按预测概率分位数分箱，对比箱内实际正样本率。

    参数：
        y: 真实标签（0/1）。
        prob: 预测概率。
        n_bins: 分箱数（默认 10）。

    返回：
        list[dict]: 每个非空箱的 {bin, n, mean_pred, actual_rate}；
        用于发现「预测概率虚高/虚低」的校准偏差。
    """
    edges = np.quantile(prob, np.linspace(0, 1, n_bins + 1))
    edges[0] -= 1e-12
    edges[-1] += 1e-12
    bins = []
    for i in range(n_bins):
        m = (prob >= edges[i]) & (prob < edges[i + 1])
        if not m.any():
            continue
        bins.append(
            {
                "bin": i,
                "n": int(m.sum()),
                "mean_pred": float(prob[m].mean()),
                "actual_rate": float(y[m].mean()),
            }
        )
    return bins


def train_and_evaluate(
    splits: dict[str, pd.DataFrame], run_dir: str | Path, seed: int = 42
) -> dict:
    """训练 LightGBM（时序验证集早停）并评估测试集。

    参数：
        splits: time_ordered_split 输出的 train/valid/test。
        run_dir: 产物目录（写 model.txt 与 metrics.json）。
        seed: 随机种子。

    返回：
        dict: {"model": sklearn 风格 LGBMClassifier, "metrics": {...},
        "importance": [...]}。

    训练要点（设计文档 §9）：
        类别不平衡用 scale_pos_weight（不过采样）；early stopping 只看
        时序验证集 AUC；树深度/叶子数受控防过拟合。
    """
    run_dir = Path(run_dir)
    train, valid, test = splits["train"], splits["valid"], splits["test"]
    scaler = fit_scaler(train)
    X_train = standardize(train, scaler)
    X_valid = standardize(valid, scaler)
    X_test = standardize(test, scaler)
    y_train = train["label"].to_numpy()
    y_valid = valid["label"].to_numpy()
    y_test = test["label"].to_numpy()

    n_pos = int(np.sum(y_train == 1))
    n_neg = int(np.sum(y_train == 0))
    scale_pos_weight = n_neg / n_pos if n_pos > 0 else 1.0

    model = lgb.LGBMClassifier(
        objective="binary",
        metric="auc",
        learning_rate=0.05,
        num_leaves=31,
        max_depth=6,
        min_child_samples=100,
        subsample=0.8,
        subsample_freq=1,
        colsample_bytree=0.8,
        reg_lambda=1.0,
        n_estimators=800,
        scale_pos_weight=scale_pos_weight,
        random_state=seed,
        n_jobs=-1,
        verbosity=-1,
    )
    model.fit(
        X_train,
        y_train,
        eval_X=X_valid,
        eval_y=y_valid,
        eval_metric="auc",
        callbacks=[lgb.early_stopping(50, verbose=False)],
    )

    prob_train = model.predict_proba(X_train)[:, 1]
    prob_valid = model.predict_proba(X_valid)[:, 1]
    prob_test = model.predict_proba(X_test)[:, 1]

    importance = [
        {"feature": name, "gain": float(g)}
        for name, g in sorted(
            zip(cfg.FEATURE_ORDER, model.booster_.feature_importance(importance_type="gain")),
            key=lambda kv: -kv[1],
        )
    ]

    metrics = {
        "best_iteration": int(model.booster_.best_iteration or 0),
        "n_features": cfg.N_FEATURES,
        "scale_pos_weight": float(scale_pos_weight),
        "train": _metrics(y_train, prob_train),
        "valid": _metrics(y_valid, prob_valid),
        "test": _metrics(y_test, prob_test),
        "calibration_test": _calibration_bins(y_test, prob_test),
        "importance_top10": importance[:10],
    }

    model.booster_.save_model(str(run_dir / "model.txt"))
    (run_dir / "metrics.json").write_text(json.dumps(metrics, indent=2), encoding="utf-8")
    return {"model": model, "metrics": metrics, "importance": importance}

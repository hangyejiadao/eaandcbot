#!/usr/bin/env python3
"""Train, gate, and export the frozen Pinbar R6 LightGBM models."""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import platform
from dataclasses import asdict, dataclass
from pathlib import Path

import lightgbm as lgb
import numpy as np
import onnx
import onnxruntime as ort
import onnxmltools
import pandas as pd
import sklearn
from onnxmltools.convert.common.data_types import FloatTensorType


RESEARCH_VERSION = "pinbar-research-r6"
MODEL_VERSION = "pinbar-directional-lightgbm-net-r-r6-v1"
FEATURE_VERSION = "pinbar-features-r5-v3"
LABEL_VERSION = "pinbar-labels-v1-net-r"
RANDOM_SEED = 1729
FEATURE_NAMES = [
    "body_atr", "lower_shadow_ratio", "upper_shadow_ratio", "is_bull_pin", "is_bear_pin", "atr14",
    "adx14", "rsi14", "plus_di_14", "minus_di_14", "ma20_slope_atr", "close_ma20_distance_atr",
    "dominant_shadow_atr", "opposite_shadow_atr", "directional_di_spread", "directional_ma20_slope",
    "directional_ma20_distance", "adx_directional_slope", "hour_sin", "hour_cos", "day_of_week_sin",
    "day_of_week_cos", "directional_rsi", "trend_alignment", "shadow_quality", "adx_normalized",
]
PARAMETERS = {
    "objective": "regression_l2",
    "boosting_type": "gbdt",
    "learning_rate": 0.03,
    "num_leaves": 7,
    "max_depth": 3,
    "min_data_in_leaf": 30,
    "lambda_l2": 1.0,
    "max_bin": 63,
    "feature_fraction": 1.0,
    "bagging_fraction": 1.0,
    "bagging_freq": 0,
    "num_threads": 1,
    "seed": RANDOM_SEED,
    "feature_fraction_seed": RANDOM_SEED,
    "bagging_seed": RANDOM_SEED,
    "data_random_seed": RANDOM_SEED,
    "deterministic": True,
    "force_col_wise": True,
    "verbosity": -1,
}
NUM_BOOST_ROUND = 200


@dataclass(frozen=True)
class TradingStats:
    trades: int
    bullish: int
    bearish: int
    net_r: float
    expectancy: float
    profit_factor: float | None
    max_drawdown: float
    longest_losing_streak: int
    net_r_without_top_five: float


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("development_csv", type=Path)
    parser.add_argument("development_2024_csv", type=Path)
    parser.add_argument("model_directory", type=Path)
    parser.add_argument("onnx_directory", type=Path)
    return parser.parse_args()


def load_development(first: Path, second: Path) -> pd.DataFrame:
    frame = pd.concat([pd.read_csv(first), pd.read_csv(second)], ignore_index=True)
    frame["signal_time_utc"] = pd.to_datetime(frame["signal_time_utc"], utc=True)
    frame["event_end_time_utc"] = pd.to_datetime(frame["event_end_time_utc"], utc=True)
    years = frame["signal_time_utc"].dt.year
    if frame.empty or years.min() != 2016 or years.max() != 2024 or sorted(years.unique()) != list(range(2016, 2025)):
        raise ValueError("R6 development data must cover every year from 2016 through 2024")
    if (frame["event_end_time_utc"].dt.year > 2024).any():
        raise ValueError("R6 development labels must be complete before 2025")
    if frame["signal_id"].duplicated().any():
        raise ValueError("R6 development data contains duplicate signal ids")
    if not frame["direction"].isin(["Bullish", "Bearish"]).all():
        raise ValueError("R6 development data contains an unsupported direction")
    return add_r5_features(frame.sort_values("signal_time_utc").reset_index(drop=True))


def add_r5_features(frame: pd.DataFrame) -> pd.DataFrame:
    result = frame.copy()
    sign = np.where(result["direction"].eq("Bullish"), 1.0, -1.0)
    bullish = result["direction"].eq("Bullish")
    result["dominant_shadow_atr"] = result["body_atr"] * np.where(
        bullish, result["lower_shadow_ratio"], result["upper_shadow_ratio"]
    )
    result["opposite_shadow_atr"] = result["body_atr"] * np.where(
        bullish, result["upper_shadow_ratio"], result["lower_shadow_ratio"]
    )
    result["directional_di_spread"] = sign * (result["plus_di_14"] - result["minus_di_14"]) / 100.0
    result["directional_ma20_slope"] = sign * result["ma20_slope_atr"]
    result["directional_ma20_distance"] = sign * result["close_ma20_distance_atr"]
    result["adx_directional_slope"] = result["adx14"] / 100.0 * result["directional_ma20_slope"]
    hour = (
        result["signal_time_utc"].dt.hour
        + result["signal_time_utc"].dt.minute / 60.0
        + result["signal_time_utc"].dt.second / 3600.0
    )
    day_of_week = (result["signal_time_utc"].dt.dayofweek + 1) % 7
    result["hour_sin"] = np.sin(2.0 * np.pi * hour / 24.0)
    result["hour_cos"] = np.cos(2.0 * np.pi * hour / 24.0)
    result["day_of_week_sin"] = np.sin(2.0 * np.pi * day_of_week / 7.0)
    result["day_of_week_cos"] = np.cos(2.0 * np.pi * day_of_week / 7.0)
    result["directional_rsi"] = sign * (result["rsi14"] - 50.0) / 50.0
    result["trend_alignment"] = result["directional_di_spread"] + result["directional_ma20_slope"]
    result["shadow_quality"] = (
        result["dominant_shadow_atr"] - result["opposite_shadow_atr"] - result["body_atr"]
    )
    result["adx_normalized"] = result["adx14"] / 100.0
    values = result[FEATURE_NAMES].to_numpy(dtype=np.float64)
    if not np.isfinite(values).all():
        raise ValueError("R6 feature calculation produced non-finite values")
    return result


def train(frame: pd.DataFrame) -> lgb.Booster:
    dataset = lgb.Dataset(
        frame[FEATURE_NAMES].to_numpy(dtype=np.float32),
        label=frame["net_r"].to_numpy(dtype=np.float32),
        feature_name=FEATURE_NAMES,
        free_raw_data=False,
    )
    return lgb.train(PARAMETERS, dataset, num_boost_round=NUM_BOOST_ROUND)


def trade_stats(frame: pd.DataFrame) -> TradingStats:
    ordered = frame.sort_values("signal_time_utc")
    values = ordered["net_r"].to_numpy(dtype=np.float64)
    gross_profit = values[values > 0].sum()
    gross_loss = -values[values < 0].sum()
    equity = 0.0
    peak = 0.0
    max_drawdown = 0.0
    current_losses = 0
    longest_losses = 0
    for value in values:
        equity += float(value)
        peak = max(peak, equity)
        max_drawdown = max(max_drawdown, peak - equity)
        if value < 0:
            current_losses += 1
            longest_losses = max(longest_losses, current_losses)
        else:
            current_losses = 0
    without_top_five = np.sort(values)[::-1][min(5, len(values)):].sum() if len(values) else 0.0
    return TradingStats(
        trades=len(values),
        bullish=int(ordered["direction"].eq("Bullish").sum()),
        bearish=int(ordered["direction"].eq("Bearish").sum()),
        net_r=float(values.sum()),
        expectancy=float(values.mean()) if len(values) else 0.0,
        profit_factor=None if gross_loss == 0 else float(gross_profit / gross_loss),
        max_drawdown=float(max_drawdown),
        longest_losing_streak=longest_losses,
        net_r_without_top_five=float(without_top_five),
    )


def regression_metrics(frame: pd.DataFrame) -> dict:
    target = frame["net_r"].to_numpy(dtype=np.float64)
    score = frame["score"].to_numpy(dtype=np.float64)
    correlation = float(np.corrcoef(target, score)[0, 1]) if np.std(target) > 0 and np.std(score) > 0 else 0.0
    return {
        "samples": len(frame),
        "mean_target": float(target.mean()),
        "mean_score": float(score.mean()),
        "mean_absolute_error": float(np.mean(np.abs(score - target))),
        "root_mean_squared_error": float(np.sqrt(np.mean(np.square(score - target)))),
        "pearson_correlation": correlation,
    }


def select_threshold(frame: pd.DataFrame, direction: str, diagnostic_prefix: str = "R6") -> tuple[float, dict]:
    candidates = []
    for threshold in np.round(np.arange(-0.20, 0.501, 0.01), 2):
        selected = frame[frame["score"] >= threshold]
        stats = trade_stats(selected)
        stats_2023 = trade_stats(selected[selected["signal_time_utc"].dt.year == 2023])
        stats_2024 = trade_stats(selected[selected["signal_time_utc"].dt.year == 2024])
        candidates.append((float(threshold), stats, stats_2023, stats_2024))
    eligible = [
        item for item in candidates
        if item[1].trades >= 60
        and item[2].trades >= 15
        and item[3].trades >= 15
        and item[1].net_r_without_top_five > 0
    ]
    if not eligible:
        diagnostics = sorted(
            [item for item in candidates if item[1].trades >= 60 and item[2].trades >= 15 and item[3].trades >= 15],
            key=lambda item: (item[1].expectancy, item[0]),
            reverse=True,
        )[:5]
        for threshold, stats, stats_2023, stats_2024 in diagnostics:
            print(
                f"{diagnostic_prefix}_THRESHOLD_DIAGNOSTIC "
                f"direction={direction} threshold={threshold:.2f} trades={stats.trades} "
                f"trades2023={stats_2023.trades} trades2024={stats_2024.trades} "
                f"expectancy={stats.expectancy:.6f} netWithoutTopFive={stats.net_r_without_top_five:.6f}"
            )
        raise ValueError(f"{diagnostic_prefix} has no eligible frozen threshold for {direction}")
    threshold, stats, stats_2023, stats_2024 = max(eligible, key=lambda item: (item[1].expectancy, item[0]))
    return threshold, {
        "threshold": threshold,
        "selected_stats": asdict(stats),
        "selected_2023_stats": asdict(stats_2023),
        "selected_2024_stats": asdict(stats_2024),
    }


def expanding_oof(frame: pd.DataFrame) -> tuple[pd.DataFrame, dict]:
    outputs = []
    reports = {}
    for direction in ("Bullish", "Bearish"):
        direction_frame = frame[frame["direction"] == direction]
        direction_outputs = []
        folds = []
        for year in range(2019, 2025):
            start = pd.Timestamp(f"{year}-01-01T00:00:00Z")
            end = pd.Timestamp(f"{year + 1}-01-01T00:00:00Z")
            training = direction_frame[
                (direction_frame["signal_time_utc"] < start)
                & (direction_frame["event_end_time_utc"] < start - pd.Timedelta(hours=12))
            ]
            validation = direction_frame[
                (direction_frame["signal_time_utc"] >= start)
                & (direction_frame["signal_time_utc"] < end)
            ].copy()
            if len(training) < 60 or validation.empty:
                raise ValueError(f"R6 OOF fold is empty: {direction} {year}")
            model = train(training)
            validation["score"] = model.predict(validation[FEATURE_NAMES].to_numpy(dtype=np.float32))
            direction_outputs.append(validation)
            folds.append({
                "validation_year": year,
                "train": len(training),
                "validation": len(validation),
                "metrics": regression_metrics(validation),
            })
        direction_oof = pd.concat(direction_outputs, ignore_index=True)
        reports[direction] = {"folds": folds, "metrics": regression_metrics(direction_oof)}
        outputs.append(direction_oof)
    return pd.concat(outputs, ignore_index=True).sort_values("signal_time_utc"), reports


def rename_output(model: onnx.ModelProto, output_name: str) -> None:
    old_name = model.graph.output[0].name
    for node in model.graph.node:
        for index, name in enumerate(node.output):
            if name == old_name:
                node.output[index] = output_name
    model.graph.output[0].name = output_name


def export_onnx(model: lgb.Booster, output_path: Path) -> None:
    onnx_model = onnxmltools.convert_lightgbm(
        model,
        initial_types=[("features", FloatTensorType([None, len(FEATURE_NAMES)]))],
        target_opset=13,
    )
    rename_output(onnx_model, "score")
    onnx.checker.check_model(onnx_model)
    onnx.save_model(onnx_model, output_path)


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify_golden(model: lgb.Booster, onnx_path: Path, frame: pd.DataFrame) -> list[dict]:
    session = ort.InferenceSession(str(onnx_path), providers=["CPUExecutionProvider"])
    golden = frame.sort_values("signal_time_utc").head(2)
    features = golden[FEATURE_NAMES].to_numpy(dtype=np.float32)
    native = np.asarray(model.predict(features), dtype=np.float64).reshape(-1)
    converted = np.asarray(session.run(["score"], {"features": features})[0], dtype=np.float64).reshape(-1)
    maximum_error = float(np.max(np.abs(native - converted)))
    if maximum_error > 1e-5:
        raise ValueError(f"ONNX parity failed: {maximum_error}")
    return [
        {
            "signal_id": row.signal_id,
            "features": [float(value) for value in features[index]],
            "expected_score": float(native[index]),
            "onnx_score": float(converted[index]),
            "absolute_error": float(abs(native[index] - converted[index])),
        }
        for index, row in enumerate(golden.itertuples(index=False))
    ]


def main() -> int:
    args = parse_args()
    frame = load_development(args.development_csv, args.development_2024_csv)
    oof, direction_reports = expanding_oof(frame)
    selection_period = oof[oof["signal_time_utc"].dt.year >= 2022]
    thresholds = {}
    selection_reports = {}
    for direction in ("Bullish", "Bearish"):
        threshold, report = select_threshold(selection_period[selection_period["direction"] == direction], direction)
        thresholds[direction] = threshold
        selection_reports[direction] = report

    models = {direction: train(frame[frame["direction"] == direction]) for direction in ("Bullish", "Bearish")}
    args.model_directory.mkdir(parents=True, exist_ok=True)
    args.onnx_directory.mkdir(parents=True, exist_ok=True)
    model_files = {}
    onnx_files = {}
    golden_samples = {}
    for direction in ("Bullish", "Bearish"):
        lower = direction.lower()
        native_path = args.model_directory / f"pinbar-{lower}-lightgbm-r6-v1.txt"
        onnx_path = args.onnx_directory / f"pinbar-{lower}-lightgbm-r6-v1.onnx"
        models[direction].save_model(native_path, num_iteration=NUM_BOOST_ROUND)
        export_onnx(models[direction], onnx_path)
        golden_samples[direction] = verify_golden(
            models[direction],
            onnx_path,
            frame[(frame["direction"] == direction) & (frame["signal_time_utc"].dt.year == 2024)],
        )
        model_files[direction] = {"file_name": native_path.name, "sha256": sha256(native_path)}
        onnx_files[direction] = {"file_name": onnx_path.name, "sha256": sha256(onnx_path)}

    selected_oof = selection_period[
        selection_period.apply(lambda row: row["score"] >= thresholds[row["direction"]], axis=1)
    ]
    dependencies = {
        "python": platform.python_version(),
        "numpy": np.__version__,
        "pandas": pd.__version__,
        "lightgbm": lgb.__version__,
        "onnx": onnx.__version__,
        "onnxruntime": ort.__version__,
        "onnxmltools": onnxmltools.__version__,
        "scikit_learn": sklearn.__version__,
    }
    artifact = {
        "research_version": RESEARCH_VERSION,
        "model_version": MODEL_VERSION,
        "feature_version": FEATURE_VERSION,
        "label_version": LABEL_VERSION,
        "development": {
            "period": "2016-2024",
            "samples": len(frame),
            "by_year": {str(key): int(value) for key, value in frame.groupby(frame["signal_time_utc"].dt.year).size().items()},
            "by_direction": {str(key): int(value) for key, value in frame.groupby("direction").size().items()},
        },
        "configuration": {**PARAMETERS, "num_boost_round": NUM_BOOST_ROUND},
        "dependencies": dependencies,
        "oof": {
            "period": "2019-2024 expanding window",
            "purge": "event_end before fold start",
            "embargo_hours": 12,
            "combined_metrics": regression_metrics(oof),
            "by_direction": direction_reports,
        },
        "threshold_selection": {
            "period": "2022-2024 OOF",
            "grid": "-0.20..0.50 step 0.01",
            "selection": selection_reports,
            "combined_selected_stats": asdict(trade_stats(selected_oof)),
            "annual_selected_stats": {
                str(year): asdict(trade_stats(group))
                for year, group in selected_oof.groupby(selected_oof["signal_time_utc"].dt.year)
            },
        },
        "native_models": model_files,
        "onnx_models": onnx_files,
        "onnx_contract": {
            "opset": 13,
            "input_name": "features",
            "input_shape": [None, len(FEATURE_NAMES)],
            "output_name": "score",
            "output_shape": [None, 1],
            "data_type": "float32",
        },
        "feature_names": FEATURE_NAMES,
        "golden_samples": golden_samples,
        "final_2025_accessed": False,
    }
    artifact_path = args.model_directory / "pinbar-directional-lightgbm-r6-v1.json"
    artifact_path.write_text(json.dumps(artifact, indent=2, sort_keys=True) + "\n", encoding="utf-8", newline="\n")
    metadata = {
        "contract_version": "pinbar-onnx-contract-r6-v1",
        "research_version": RESEARCH_VERSION,
        "model_version": MODEL_VERSION,
        "feature_version": FEATURE_VERSION,
        "feature_names": FEATURE_NAMES,
        "thresholds": thresholds,
        "models": onnx_files,
        "golden_samples": golden_samples,
        "input": artifact["onnx_contract"],
        "dependencies": dependencies,
        "final_2025_accessed": False,
    }
    metadata_path = args.onnx_directory / "pinbar-directional-lightgbm-r6-v1.metadata.json"
    metadata_path.write_text(json.dumps(metadata, indent=2, sort_keys=True) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps({
        "artifact": str(artifact_path),
        "metadata": str(metadata_path),
        "thresholds": thresholds,
        "selected_stats": asdict(trade_stats(selected_oof)),
    }, sort_keys=True))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

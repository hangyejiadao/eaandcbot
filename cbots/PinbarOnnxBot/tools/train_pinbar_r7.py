#!/usr/bin/env python3
"""Train, gate, and export the frozen bearish-only Pinbar R7 model."""

from __future__ import annotations

import hashlib
import json
import platform
from dataclasses import asdict
from pathlib import Path

import lightgbm as lgb
import numpy as np
import onnx
import onnxruntime as ort
import onnxmltools
import pandas as pd
import sklearn

import train_pinbar_r6 as shared


RESEARCH_VERSION = "pinbar-research-r7"
MODEL_VERSION = "pinbar-bearish-lightgbm-r7-v1"


def bearish_oof(frame: pd.DataFrame) -> tuple[pd.DataFrame, list[dict]]:
    direction_frame = frame[frame["direction"] == "Bearish"]
    outputs = []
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
            raise ValueError(f"R7 OOF fold is empty: Bearish {year}")
        model = shared.train(training)
        validation["score"] = model.predict(validation[shared.FEATURE_NAMES].to_numpy(dtype=np.float32))
        outputs.append(validation)
        folds.append({
            "validation_year": year,
            "train": len(training),
            "validation": len(validation),
            "metrics": shared.regression_metrics(validation),
        })
    return pd.concat(outputs, ignore_index=True).sort_values("signal_time_utc"), folds


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main() -> int:
    args = shared.parse_args()
    frame = shared.load_development(args.development_csv, args.development_2024_csv)
    bearish = frame[frame["direction"] == "Bearish"]
    oof, folds = bearish_oof(frame)
    selection_period = oof[oof["signal_time_utc"].dt.year >= 2022]
    threshold, threshold_report = shared.select_threshold(selection_period, "Bearish", "R7")

    model = shared.train(bearish)
    args.model_directory.mkdir(parents=True, exist_ok=True)
    args.onnx_directory.mkdir(parents=True, exist_ok=True)
    native_path = args.model_directory / "pinbar-bearish-lightgbm-r7-v1.txt"
    onnx_path = args.onnx_directory / "pinbar-bearish-lightgbm-r7-v1.onnx"
    model.save_model(native_path, num_iteration=shared.NUM_BOOST_ROUND)
    shared.export_onnx(model, onnx_path)
    golden_samples = shared.verify_golden(
        model,
        onnx_path,
        bearish[bearish["signal_time_utc"].dt.year == 2024],
    )

    selected_oof = selection_period[selection_period["score"] >= threshold]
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
    native_model = {"file_name": native_path.name, "sha256": sha256(native_path)}
    onnx_model = {"file_name": onnx_path.name, "sha256": sha256(onnx_path)}
    artifact = {
        "research_version": RESEARCH_VERSION,
        "model_version": MODEL_VERSION,
        "direction": "Bearish",
        "feature_version": shared.FEATURE_VERSION,
        "label_version": shared.LABEL_VERSION,
        "development": {
            "period": "2016-2024",
            "samples": len(bearish),
            "by_year": {
                str(key): int(value)
                for key, value in bearish.groupby(bearish["signal_time_utc"].dt.year).size().items()
            },
        },
        "configuration": {**shared.PARAMETERS, "num_boost_round": shared.NUM_BOOST_ROUND},
        "dependencies": dependencies,
        "oof": {
            "period": "2019-2024 expanding window",
            "purge": "event_end before fold start",
            "embargo_hours": 12,
            "folds": folds,
            "metrics": shared.regression_metrics(oof),
        },
        "threshold_selection": {
            "period": "2022-2024 OOF",
            "grid": "-0.20..0.50 step 0.01",
            **threshold_report,
            "annual_selected_stats": {
                str(year): asdict(shared.trade_stats(group))
                for year, group in selected_oof.groupby(selected_oof["signal_time_utc"].dt.year)
            },
        },
        "native_model": native_model,
        "onnx_model": onnx_model,
        "onnx_contract": {
            "opset": 13,
            "input_name": "features",
            "input_shape": [None, len(shared.FEATURE_NAMES)],
            "output_name": "score",
            "output_shape": [None, 1],
            "data_type": "float32",
        },
        "feature_names": shared.FEATURE_NAMES,
        "golden_samples": golden_samples,
        "final_2025_accessed": False,
    }
    artifact_path = args.model_directory / "pinbar-bearish-lightgbm-r7-v1.json"
    artifact_path.write_text(json.dumps(artifact, indent=2, sort_keys=True) + "\n", encoding="utf-8", newline="\n")
    metadata = {
        "contract_version": "pinbar-onnx-contract-r7-v1",
        "research_version": RESEARCH_VERSION,
        "model_version": MODEL_VERSION,
        "direction": "Bearish",
        "feature_version": shared.FEATURE_VERSION,
        "feature_names": shared.FEATURE_NAMES,
        "threshold": threshold,
        "model": onnx_model,
        "golden_samples": golden_samples,
        "input": artifact["onnx_contract"],
        "dependencies": dependencies,
        "final_2025_accessed": False,
    }
    metadata_path = args.onnx_directory / "pinbar-bearish-lightgbm-r7-v1.metadata.json"
    metadata_path.write_text(json.dumps(metadata, indent=2, sort_keys=True) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps({
        "artifact": str(artifact_path),
        "metadata": str(metadata_path),
        "threshold": threshold,
        "selected_stats": asdict(shared.trade_stats(selected_oof)),
    }, sort_keys=True))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

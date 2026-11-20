"""Tests for the deterministic two-input LSTM research model."""

import json
from datetime import datetime, timedelta, timezone
from pathlib import Path

import torch

from candlestick_ml.models.lstm import (
    EngulfingLSTM,
    LSTMTrainingConfig,
    load_lstm_dataset,
    save_lstm_artifacts,
    train_lstm_model,
)


def test_lstm_loader_and_network_preserve_frozen_shapes(tmp_path: Path) -> None:
    """The loader and forward pass must preserve 60x20 sequences and 34 static features."""

    dataset = _write_dataset(tmp_path / "dataset.jsonl")
    data = load_lstm_dataset(dataset)
    config = LSTMTrainingConfig(hidden_size=4, num_layers=1, dense_size=4, dropout=0.0)
    model = EngulfingLSTM(config)

    logits, quality = model(
        torch.from_numpy(data.train_sequence[:3]),
        torch.from_numpy(data.train_event[:3]),
    )

    assert data.train_sequence.shape == (24, 60, 20)
    assert data.validation_sequence.shape == (12, 60, 20)
    assert logits.shape == (3, 3)
    assert quality.shape == (3,)
    assert not model.lstm.bidirectional


def test_small_lstm_training_saves_best_state_and_metadata(tmp_path: Path) -> None:
    """A small deterministic run must restore a best epoch and persist its fingerprint."""

    dataset = _write_dataset(tmp_path / "dataset.jsonl")
    config = LSTMTrainingConfig(
        hidden_size=4,
        num_layers=1,
        dropout=0.0,
        dense_size=4,
        batch_size=8,
        max_epochs=2,
        early_stopping_patience=1,
    )

    result = train_lstm_model(dataset, config)
    save_lstm_artifacts(result, tmp_path / "artifacts")

    metadata = json.loads((tmp_path / "artifacts" / "metadata.json").read_text(encoding="utf-8"))
    assert 1 <= result.best_epoch <= 2
    assert len(result.state_sha256) == 64
    assert metadata["state_sha256"] == result.state_sha256
    assert metadata["config"]["hidden_size"] == 4
    assert metadata["threshold_grid_count"] == 570
    assert metadata["final_test_accessed"] is False
    assert (tmp_path / "artifacts" / "model.pt").is_file()


def _write_dataset(path: Path) -> Path:
    """Write separable chronological train/validation samples for fast unit tests."""

    rows = []
    start = datetime(2023, 1, 1, tzinfo=timezone.utc)
    for index in range(36):
        split = "train" if index < 24 else "validation"
        label = index % 3
        base = float(label - 1)
        signal_time = start + timedelta(days=index)
        label_end_time = signal_time + timedelta(hours=12)
        rows.append(
            {
                "status": "complete",
                "split": split,
                "signal_id": f"signal-{index:03d}",
                "signal_time_utc": signal_time.isoformat().replace("+00:00", "Z"),
                "label_end_time_utc": label_end_time.isoformat().replace("+00:00", "Z"),
                "event_features": [base + feature * 0.001 for feature in range(34)],
                "sequence_features": [
                    [base + step * 0.001 + feature * 0.0001 for feature in range(20)]
                    for step in range(60)
                ],
                "label": {
                    "direction_label_value": label,
                    "best_net_r": 1.0 if label != 1 else -0.25,
                    "short_net_r": 1.0 if label == 0 else -1.0,
                    "long_net_r": 1.0 if label == 2 else -1.0,
                },
            }
        )
    path.write_text("".join(json.dumps(row) + "\n" for row in rows), encoding="utf-8")
    return path

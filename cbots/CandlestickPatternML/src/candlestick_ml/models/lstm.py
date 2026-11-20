"""Deterministic offline LSTM research model for frozen engulfing samples."""

from __future__ import annotations

import hashlib
import json
import random
from copy import deepcopy
from dataclasses import asdict, dataclass
from pathlib import Path

import numpy as np
import torch
from torch import nn
from torch.utils.data import DataLoader, TensorDataset

from candlestick_ml.models.calibration import (
    ThresholdPolicyMetrics,
    best_coverage_policy,
    best_trade_gate_policy,
    evaluate_quality_threshold_grid,
    load_validation_trade_records,
    select_temperature,
)
from candlestick_ml.models.metrics import ClassificationMetrics, calculate_classification_metrics


@dataclass(frozen=True, slots=True)
class LSTMTrainingConfig:
    """Frozen architecture and optimization settings for one research run."""

    sequence_feature_count: int = 20
    event_feature_count: int = 34
    hidden_size: int = 64
    num_layers: int = 2
    dropout: float = 0.20
    dense_size: int = 32
    batch_size: int = 64
    learning_rate: float = 0.001
    weight_decay: float = 0.0001
    max_epochs: int = 50
    early_stopping_patience: int = 8
    gradient_clip_norm: float = 1.0
    quality_loss_weight: float = 0.5
    random_seed: int = 42


@dataclass(frozen=True, slots=True)
class LSTMDataBundle:
    """Train/validation tensors and train-only standardization parameters."""

    train_sequence: np.ndarray
    train_event: np.ndarray
    train_labels: np.ndarray
    train_quality: np.ndarray
    validation_sequence: np.ndarray
    validation_event: np.ndarray
    validation_labels: np.ndarray
    validation_quality: np.ndarray
    sequence_mean: np.ndarray
    sequence_scale: np.ndarray
    event_mean: np.ndarray
    event_scale: np.ndarray


@dataclass(frozen=True, slots=True)
class EpochLoss:
    """One deterministic train/validation loss observation."""

    epoch: int
    train_loss: float
    validation_loss: float


@dataclass(frozen=True, slots=True)
class LSTMTrainingResult:
    """Best restored model plus validation and threshold evidence."""

    model: EngulfingLSTM
    config: LSTMTrainingConfig
    data: LSTMDataBundle
    history: tuple[EpochLoss, ...]
    best_epoch: int
    raw_metrics: ClassificationMetrics
    calibrated_temperature: float
    calibrated_metrics: ClassificationMetrics
    validation_quality_mae: float
    validation_quality_correlation: float
    selected_policy: ThresholdPolicyMetrics | None
    best_coverage_policy: ThresholdPolicyMetrics
    threshold_grid_count: int
    coverage_policy_count: int
    passing_policy_count: int
    state_sha256: str


class EngulfingLSTM(nn.Module):
    """Unidirectional sequence encoder with direction and quality heads."""

    def __init__(self, config: LSTMTrainingConfig) -> None:
        """Build the frozen two-input research architecture."""

        super().__init__()
        lstm_dropout = config.dropout if config.num_layers > 1 else 0.0
        self.lstm = nn.LSTM(
            input_size=config.sequence_feature_count,
            hidden_size=config.hidden_size,
            num_layers=config.num_layers,
            batch_first=True,
            dropout=lstm_dropout,
            bidirectional=False,
        )
        self.layer_norm = nn.LayerNorm(config.hidden_size)
        self.shared = nn.Sequential(
            nn.Linear(config.hidden_size + config.event_feature_count, config.dense_size),
            nn.ReLU(),
            nn.Dropout(config.dropout),
        )
        self.direction_head = nn.Linear(config.dense_size, 3)
        self.quality_head = nn.Linear(config.dense_size, 1)

    def forward(self, sequence: torch.Tensor, event: torch.Tensor) -> tuple[torch.Tensor, torch.Tensor]:
        """Return unnormalized direction logits and one expected best-net-R score."""

        encoded, _ = self.lstm(sequence)
        final_hidden = self.layer_norm(encoded[:, -1, :])
        shared = self.shared(torch.cat((final_hidden, event), dim=1))
        return self.direction_head(shared), self.quality_head(shared).squeeze(1)


def load_lstm_dataset(path: Path) -> LSTMDataBundle:
    """Load frozen 60x20 sequences and fit all scaling on training rows only."""

    train = _empty_split()
    validation = _empty_split()
    with path.open("r", encoding="utf-8") as stream:
        for line in stream:
            payload = json.loads(line)
            if payload.get("status") != "complete":
                continue
            split_name = payload.get("split")
            if split_name not in ("train", "validation"):
                raise ValueError(f"Unexpected complete split: {split_name}")
            target = train if split_name == "train" else validation
            sequence = payload["sequence_features"]
            event = payload["event_features"]
            if len(sequence) != 60 or any(len(step) != 20 for step in sequence):
                raise ValueError("LSTM sequence shape must be 60 x 20")
            if len(event) != 34:
                raise ValueError("LSTM event feature shape must be 34")
            target["sequence"].append(sequence)
            target["event"].append(event)
            target["labels"].append(int(payload["label"]["direction_label_value"]))
            target["quality"].append(float(payload["label"]["best_net_r"]))
    train_sequence = np.asarray(train["sequence"], dtype=np.float32)
    validation_sequence = np.asarray(validation["sequence"], dtype=np.float32)
    train_event = np.asarray(train["event"], dtype=np.float32)
    validation_event = np.asarray(validation["event"], dtype=np.float32)
    if train_sequence.shape[1:] != (60, 20) or validation_sequence.shape[1:] != (60, 20):
        raise ValueError("LSTM dataset does not contain both frozen splits")
    sequence_mean = train_sequence.reshape(-1, 20).mean(axis=0, dtype=np.float64).astype(np.float32)
    sequence_scale = train_sequence.reshape(-1, 20).std(axis=0, dtype=np.float64).astype(np.float32)
    event_mean = train_event.mean(axis=0, dtype=np.float64).astype(np.float32)
    event_scale = train_event.std(axis=0, dtype=np.float64).astype(np.float32)
    sequence_scale = np.where(sequence_scale < 1e-8, 1.0, sequence_scale).astype(np.float32)
    event_scale = np.where(event_scale < 1e-8, 1.0, event_scale).astype(np.float32)
    return LSTMDataBundle(
        train_sequence=(train_sequence - sequence_mean) / sequence_scale,
        train_event=(train_event - event_mean) / event_scale,
        train_labels=np.asarray(train["labels"], dtype=np.int64),
        train_quality=np.asarray(train["quality"], dtype=np.float32),
        validation_sequence=(validation_sequence - sequence_mean) / sequence_scale,
        validation_event=(validation_event - event_mean) / event_scale,
        validation_labels=np.asarray(validation["labels"], dtype=np.int64),
        validation_quality=np.asarray(validation["quality"], dtype=np.float32),
        sequence_mean=sequence_mean,
        sequence_scale=sequence_scale,
        event_mean=event_mean,
        event_scale=event_scale,
    )


def train_lstm_model(
    dataset_path: Path,
    config: LSTMTrainingConfig | None = None,
) -> LSTMTrainingResult:
    """Train, early-stop, restore, calibrate, and threshold one LSTM research run."""

    settings = config or LSTMTrainingConfig()
    _set_deterministic(settings.random_seed)
    data = load_lstm_dataset(dataset_path)
    model = EngulfingLSTM(settings)
    class_counts = np.bincount(data.train_labels, minlength=3).astype(np.float64)
    if np.any(class_counts == 0):
        raise ValueError("Every direction class must exist in the training split")
    class_weights = len(data.train_labels) / (3.0 * class_counts)
    direction_loss = nn.CrossEntropyLoss(weight=torch.tensor(class_weights, dtype=torch.float32))
    quality_loss = nn.HuberLoss()
    optimizer = torch.optim.AdamW(
        model.parameters(),
        lr=settings.learning_rate,
        weight_decay=settings.weight_decay,
    )
    train_dataset = TensorDataset(
        torch.from_numpy(data.train_sequence),
        torch.from_numpy(data.train_event),
        torch.from_numpy(data.train_labels),
        torch.from_numpy(data.train_quality),
    )
    generator = torch.Generator().manual_seed(settings.random_seed)
    train_loader = DataLoader(
        train_dataset,
        batch_size=settings.batch_size,
        shuffle=True,
        generator=generator,
        num_workers=0,
    )
    history: list[EpochLoss] = []
    best_state: dict[str, torch.Tensor] | None = None
    best_epoch = 0
    best_validation_loss = float("inf")
    stale_epochs = 0
    for epoch in range(1, settings.max_epochs + 1):
        model.train()
        train_total = 0.0
        train_count = 0
        for sequence, event, labels, quality in train_loader:
            optimizer.zero_grad(set_to_none=True)
            logits, predicted_quality = model(sequence, event)
            loss = direction_loss(logits, labels) + settings.quality_loss_weight * quality_loss(
                predicted_quality,
                quality,
            )
            loss.backward()
            nn.utils.clip_grad_norm_(model.parameters(), settings.gradient_clip_norm)
            optimizer.step()
            train_total += float(loss.detach()) * len(labels)
            train_count += len(labels)
        validation_loss = _evaluate_loss(model, data, direction_loss, quality_loss, settings)
        history.append(EpochLoss(epoch, train_total / train_count, validation_loss))
        if validation_loss < best_validation_loss - 1e-8:
            best_validation_loss = validation_loss
            best_epoch = epoch
            best_state = deepcopy(model.state_dict())
            stale_epochs = 0
        else:
            stale_epochs += 1
            if stale_epochs >= settings.early_stopping_patience:
                break
    if best_state is None:
        raise RuntimeError("LSTM training did not produce a best state")
    model.load_state_dict(best_state)
    probabilities, quality_predictions = _predict(model, data.validation_sequence, data.validation_event)
    raw_metrics = calculate_classification_metrics(data.validation_labels, probabilities)
    calibrated = select_temperature(data.validation_labels, probabilities)
    records = load_validation_trade_records(dataset_path)
    threshold_results = evaluate_quality_threshold_grid(records, calibrated.probabilities, quality_predictions)
    selected = best_trade_gate_policy(threshold_results)
    return LSTMTrainingResult(
        model=model,
        config=settings,
        data=data,
        history=tuple(history),
        best_epoch=best_epoch,
        raw_metrics=raw_metrics,
        calibrated_temperature=calibrated.temperature,
        calibrated_metrics=calibrated.metrics,
        validation_quality_mae=float(np.mean(np.abs(quality_predictions - data.validation_quality))),
        validation_quality_correlation=_pearson_correlation(quality_predictions, data.validation_quality),
        selected_policy=selected,
        best_coverage_policy=best_coverage_policy(threshold_results),
        threshold_grid_count=len(threshold_results),
        coverage_policy_count=sum(
            result.trade_count >= 120 and result.short_count >= 40 and result.long_count >= 40
            for result in threshold_results
        ),
        passing_policy_count=sum(result.passes_trade_gate for result in threshold_results),
        state_sha256=_state_sha256(model.state_dict()),
    )


def save_lstm_artifacts(result: LSTMTrainingResult, output_directory: Path) -> None:
    """Persist best weights and deterministic metadata for the offline research run."""

    output_directory.mkdir(parents=True, exist_ok=True)
    torch.save(result.model.state_dict(), output_directory / "model.pt")
    metadata = {
        "model_version": "engulfing-lstm-v1",
        "feature_schema_version": "engulfing-feature-schema-v1",
        "label_schema_version": "engulfing-label-schema-v1",
        "class_order": ["short", "flat", "long"],
        "quality_target": "best_net_r",
        "config": asdict(result.config),
        "train_count": len(result.data.train_labels),
        "validation_count": len(result.data.validation_labels),
        "best_epoch": result.best_epoch,
        "epochs_run": len(result.history),
        "state_sha256": result.state_sha256,
        "sequence_mean": result.data.sequence_mean.tolist(),
        "sequence_scale": result.data.sequence_scale.tolist(),
        "event_mean": result.data.event_mean.tolist(),
        "event_scale": result.data.event_scale.tolist(),
        "history": [asdict(item) for item in result.history],
        "raw_metrics": asdict(result.raw_metrics),
        "calibrated_temperature": result.calibrated_temperature,
        "calibrated_metrics": asdict(result.calibrated_metrics),
        "validation_quality_mae": result.validation_quality_mae,
        "validation_quality_correlation": result.validation_quality_correlation,
        "threshold_grid_count": result.threshold_grid_count,
        "coverage_policy_count": result.coverage_policy_count,
        "passing_policy_count": result.passing_policy_count,
        "selected_policy": asdict(result.selected_policy) if result.selected_policy else None,
        "best_coverage_policy": asdict(result.best_coverage_policy),
        "final_test_accessed": False,
    }
    (output_directory / "metadata.json").write_text(
        json.dumps(metadata, indent=2, sort_keys=True, allow_nan=False),
        encoding="utf-8",
    )


def _evaluate_loss(
    model: EngulfingLSTM,
    data: LSTMDataBundle,
    direction_loss: nn.CrossEntropyLoss,
    quality_loss: nn.HuberLoss,
    config: LSTMTrainingConfig,
) -> float:
    """Calculate complete validation loss without gradient state."""

    model.eval()
    with torch.no_grad():
        logits, predicted_quality = model(
            torch.from_numpy(data.validation_sequence),
            torch.from_numpy(data.validation_event),
        )
        loss = direction_loss(logits, torch.from_numpy(data.validation_labels)) + config.quality_loss_weight * quality_loss(
            predicted_quality,
            torch.from_numpy(data.validation_quality),
        )
    return float(loss)


def _predict(
    model: EngulfingLSTM,
    sequence: np.ndarray,
    event: np.ndarray,
) -> tuple[np.ndarray, np.ndarray]:
    """Run deterministic CPU inference and return probabilities plus quality scores."""

    model.eval()
    with torch.no_grad():
        logits, quality = model(torch.from_numpy(sequence), torch.from_numpy(event))
        probabilities = torch.softmax(logits, dim=1)
    probability_values = probabilities.numpy().astype(np.float64)
    probability_values /= probability_values.sum(axis=1, keepdims=True)
    return probability_values, quality.numpy().astype(np.float64)


def _set_deterministic(seed: int) -> None:
    """Freeze Python, NumPy, PyTorch, threads, and deterministic algorithm settings."""

    random.seed(seed)
    np.random.seed(seed)
    torch.manual_seed(seed)
    torch.set_num_threads(1)
    torch.use_deterministic_algorithms(True)


def _pearson_correlation(left: np.ndarray, right: np.ndarray) -> float:
    """Return a finite quality ranking diagnostic for two aligned vectors."""

    if left.shape != right.shape or left.ndim != 1:
        raise ValueError("Correlation vectors must be aligned and one-dimensional")
    if float(np.std(left)) < 1e-12 or float(np.std(right)) < 1e-12:
        return 0.0
    return float(np.corrcoef(left, right)[0, 1])


def _state_sha256(state: dict[str, torch.Tensor]) -> str:
    """Hash ordered tensor names, dtypes, shapes, and raw CPU bytes."""

    digest = hashlib.sha256()
    for name in sorted(state):
        tensor = state[name].detach().cpu().contiguous()
        digest.update(name.encode("utf-8"))
        digest.update(str(tensor.dtype).encode("ascii"))
        digest.update(str(tuple(tensor.shape)).encode("ascii"))
        digest.update(tensor.numpy().tobytes())
    return digest.hexdigest()


def _empty_split() -> dict[str, list]:
    """Create one mutable JSON loading accumulator."""

    return {"sequence": [], "event": [], "labels": [], "quality": []}

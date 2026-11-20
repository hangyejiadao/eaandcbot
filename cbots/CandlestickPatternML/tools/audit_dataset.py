"""Audit dataset dimensions, values, identities, time splits, and leakage boundaries."""

from __future__ import annotations

import argparse
import json
from dataclasses import asdict
from pathlib import Path

from candlestick_ml.dataset.audit import audit_dataset_jsonl
from candlestick_ml.features.schema import load_feature_schema
from candlestick_ml.labels.schema import load_label_schema


def main() -> None:
    """Run the frozen audit against one generated JSONL file."""

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dataset_jsonl", type=Path)
    parser.add_argument("--feature-schema", type=Path, default=Path("schemas/feature-schema-v1.json"))
    parser.add_argument("--label-schema", type=Path, default=Path("schemas/label-schema-v1.json"))
    arguments = parser.parse_args()
    result = audit_dataset_jsonl(
        arguments.dataset_jsonl,
        load_feature_schema(arguments.feature_schema),
        load_label_schema(arguments.label_schema),
    )
    print(json.dumps(asdict(result), indent=2, sort_keys=True))


if __name__ == "__main__":
    main()

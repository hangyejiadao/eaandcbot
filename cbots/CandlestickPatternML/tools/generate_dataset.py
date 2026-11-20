"""Generate deterministic engulfing event/LSTM samples from Reference OHLC v2."""

from __future__ import annotations

import argparse
import json
from pathlib import Path

from candlestick_ml.data.history import load_reference_history
from candlestick_ml.dataset.generator import EngulfingDatasetGenerator, write_dataset_jsonl


def main() -> None:
    """Generate JSONL model samples and print a compact reproducibility summary."""

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input_csv", type=Path)
    parser.add_argument("output_jsonl", type=Path)
    arguments = parser.parse_args()
    result = EngulfingDatasetGenerator().generate(load_reference_history(arguments.input_csv))
    sha256 = write_dataset_jsonl(result, arguments.output_jsonl)
    summary = {
        "candidate_count": result.candidate_count,
        "sample_count": len(result.samples),
        "excluded_record_count": len(result.excluded_candidates),
        "record_count": len(result.samples) + len(result.excluded_candidates),
        "exclusion_counts": result.exclusion_counts,
        "class_counts_by_split": result.class_counts_by_split,
        "dataset_sha256": sha256,
        "output_bytes": arguments.output_jsonl.stat().st_size,
    }
    print(json.dumps(summary, indent=2, sort_keys=True))


if __name__ == "__main__":
    main()

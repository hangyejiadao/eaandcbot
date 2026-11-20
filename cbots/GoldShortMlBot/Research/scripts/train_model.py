"""黄金 M5 训练入口：CSV 或合成冒烟数据 -> 特征 -> 标签 -> LightGBM -> ONNX。"""
from __future__ import annotations

import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from gold_short_ml.data import generate_synthetic_m5, load_m5_csv  # noqa: E402
from gold_short_ml.dataset import add_first_touch_labels, build_dataset, time_ordered_split  # noqa: E402
from gold_short_ml.export_onnx import export_model, verify_onnx  # noqa: E402
from gold_short_ml.features import compute_features  # noqa: E402
from gold_short_ml.train import train_model  # noqa: E402


def build_parser() -> argparse.ArgumentParser:
    """构造命令行参数解析器。

    Args:
        无。

    Returns:
        支持 CSV 与 synthetic 两种数据源的 ArgumentParser。
    """
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--csv", type=str, help="M5 CSV：time,open,high,low,close,volume")
    parser.add_argument("--synthetic", action="store_true", help="仅用合成数据验证管线")
    parser.add_argument("--bars", type=int, default=12000, help="合成数据根数")
    parser.add_argument("--seed", type=int, default=42, help="随机种子")
    parser.add_argument("--out", type=str, help="指定输出目录")
    return parser


def main() -> int:
    """执行完整离线训练并打印测试指标与 ONNX 一致性结果。

    Args:
        无；参数来自命令行。

    Returns:
        成功返回 0；参数冲突由 argparse 终止。
    """
    args = build_parser().parse_args()
    if bool(args.csv) == bool(args.synthetic):
        raise SystemExit("必须且只能指定 --csv 或 --synthetic")
    data = load_m5_csv(args.csv) if args.csv else generate_synthetic_m5(args.bars, args.seed)
    run_id = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    out_dir = Path(args.out) if args.out else ROOT / "runs" / run_id
    out_dir.mkdir(parents=True, exist_ok=True)
    data.to_csv(out_dir / "ohlcv.csv", index=False)

    featured = compute_features(data)
    labeled = add_first_touch_labels(featured)
    dataset = build_dataset(labeled)
    dataset.to_csv(out_dir / "dataset.csv", index=False)
    splits = time_ordered_split(dataset)
    trained = train_model(splits, out_dir, args.seed)
    onnx_path = out_dir / "model.onnx"
    export_model(trained["model"], onnx_path)
    parity = verify_onnx(trained["model"], onnx_path, trained["x_test"])
    (out_dir / "onnx_parity.json").write_text(json.dumps(parity, ensure_ascii=False, indent=2), encoding="utf-8")
    summary = {
        "run_dir": str(out_dir),
        "samples": {name: len(part) for name, part in splits.items()},
        "test": trained["metrics"]["test"],
        "onnx": parity,
        "warning": "合成数据仅证明管线可运行，不证明策略可交易" if args.synthetic else "测试集仍需满足项目 README 门禁",
    }
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

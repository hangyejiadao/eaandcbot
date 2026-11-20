"""调试脚本：检查导出的 ONNX 图结构与 ORT 输出列序是否与 sklearn 一致。"""

from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
import pandas as pd

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

import onnx  # noqa: E402
import onnxruntime as ort  # noqa: E402
import lightgbm as lgb  # noqa: E402

from breakout_ml import config as cfg  # noqa: E402
from breakout_ml.train import fit_scaler, standardize  # noqa: E402


def main() -> int:
    """打印 ONNX 节点结构与节点列表，并逐列比对 ORT 输出与 sklearn 概率。"""
    run_dir = (
        Path(sys.argv[1])
        if len(sys.argv) > 1
        else sorted(ROOT.glob("runs/*/model.onnx"))[-1].parent
    )
    onnx_path = run_dir / "model.onnx"
    print("run:", run_dir)

    m = onnx.load(str(onnx_path))
    print("\n--- graph outputs ---")
    for o in m.graph.output:
        print(" ", o.name, [d.dim_value for d in o.type.tensor_type.shape.dim])
    print("--- graph nodes ---")
    for n in m.graph.node:
        print(f"  {n.op_type}({list(n.input)}) -> {list(n.output)}")

    # 载入数据与模型，重建 sklearn 概率基准（sigmoid(raw) = P(label=1)）
    ds = pd.read_csv(run_dir / "dataset.csv", parse_dates=["event_time"])
    scaler = json.loads((run_dir / "scaler.json").read_text(encoding="utf-8"))
    X = standardize(ds.tail(200), scaler)

    booster = lgb.Booster(model_file=str(run_dir / "model.txt"))
    raw = booster.predict(X, raw_score=True)
    p1 = 1.0 / (1.0 + np.exp(-raw))

    sess = ort.InferenceSession(str(onnx_path), providers=["CPUExecutionProvider"])
    in_name = sess.get_inputs()[0].name
    outs = sess.get_outputs()
    print("\n--- ORT inputs/outputs ---")
    print(" inputs:", [(i.name, i.shape) for i in sess.get_inputs()])
    print(" outputs:", [(o.name, o.shape, o.type) for o in outs])
    got = sess.run([o.name for o in outs], {in_name: X.astype(np.float32)})
    for name, arr in zip([o.name for o in outs], got):
        if isinstance(arr, np.ndarray) and arr.ndim == 2 and arr.shape[1] == 2:
            print(f"\ncompare vs sklearn P(1)   col0: max|a-p1|   = {np.max(np.abs(arr[:, 0] - p1)):.6f}")
            print(f"compare vs sklearn P(1)   col1: max|a-p1|   = {np.max(np.abs(arr[:, 1] - p1)):.6f}")
            print(f"compare vs sklearn 1-P(1) col0: max|a-(1-p1)| = {np.max(np.abs(arr[:, 0] - (1 - p1))):.6f}")
            print(f"compare vs sklearn 1-P(1) col1: max|a-(1-p1)| = {np.max(np.abs(arr[:, 1] - (1 - p1))):.6f}")
        else:
            print(f"\n{name}: type={type(arr)} sample={str(arr)[:200]}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

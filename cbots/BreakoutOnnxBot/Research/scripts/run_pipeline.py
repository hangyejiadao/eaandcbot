"""端到端训练管线：cTrader 真实数据（默认）或合成数据 -> 特征 -> 标注 -> 训练 -> ONNX。

默认从本机 cTrader Desktop MCP 拉取历史K线（--source ctrader，周期默认 h1）；
cTrader 不可用时可用 --source synthetic 验证管线本身。

产物写入 Research/runs/<run_id>/：ohlc.csv、dataset.csv、model.txt、
metrics.json、scaler.json、model.onnx、report.md（及 cTrader 模式的 mcp_metadata.json）。
"""

from __future__ import annotations

import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]  # Research/
sys.path.insert(0, str(ROOT))

from breakout_ml import config as cfg  # noqa: E402
from breakout_ml.ctrader_mcp import DEFAULT_MCP_URL, download_history  # noqa: E402
from breakout_ml.data import (  # noqa: E402
    audit_ohlc,
    clean_ohlc,
    generate_synthetic_ohlc,
    load_ohlc_csv,
)
from breakout_ml.dataset import build_dataset, leakage_audit, time_ordered_split  # noqa: E402
from breakout_ml.export_onnx import convert_and_save, verify_roundtrip  # noqa: E402
from breakout_ml.features import compute_rolling_features  # noqa: E402
from breakout_ml.labels import detect_breakout_events, label_events  # noqa: E402
from breakout_ml.report import write_report  # noqa: E402
from breakout_ml.train import fit_scaler, standardize, train_and_evaluate  # noqa: E402


def _parse_utc_arg(s: str | None) -> datetime | None:
    """解析命令行时间参数为 UTC datetime。

    参数：
        s: 'YYYY-MM-DD' 或完整 ISO 字符串（可带 Z）；None 表示未提供。

    返回：
        datetime | None: 带 UTC 时区的时间；解析失败抛 ValueError。
    """
    if s is None:
        return None
    if s.endswith("Z"):
        s = s[:-1] + "+00:00"
    dt = datetime.fromisoformat(s)
    if dt.tzinfo is None:
        dt = dt.replace(tzinfo=timezone.utc)  # 纯日期按 UTC 解释
    return dt.astimezone(timezone.utc)


def main() -> int:
    """解析参数并按数据源分派，然后执行特征->标注->切分->训练->ONNX 全流程。"""
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument(
        "--source",
        choices=["ctrader", "synthetic"],
        default="ctrader",
        help="数据源：ctrader=本机 cTrader Desktop MCP（默认）；synthetic=合成数据回退",
    )
    # cTrader 数据源参数
    ap.add_argument("--symbol", type=str, default="GOLD", help="cTrader 品种名（如 GOLD/EURUSD）")
    ap.add_argument("--timeframe", type=str, default="h1", help="K线周期（默认 h1）")
    ap.add_argument(
        "--from",
        dest="from_utc",
        type=str,
        default="2018-01-01",
        help="下载起点（UTC，含；默认 2018-01-01）",
    )
    ap.add_argument(
        "--to",
        dest="to_utc",
        type=str,
        default=None,
        help="下载终点（UTC，不含；默认当前整点小时，只含已收盘K线）",
    )
    ap.add_argument("--mcp-url", type=str, default=None, help="MCP 端点（默认 127.0.0.1:9876）")
    ap.add_argument("--spread-pips", type=float, default=90.0, help="点差假设列（默认 90）")
    # 合成数据源参数
    ap.add_argument("--bars", type=int, default=15000, help="合成数据条数")
    ap.add_argument("--seed", type=int, default=42, help="随机种子")
    # 数据集与训练
    ap.add_argument("--population", choices=["all", "trend_filtered"], default="all")
    ap.add_argument("--audit-samples", type=int, default=50, help="泄漏审计抽样事件数")
    ap.add_argument("--out", type=str, default=None, help="指定 run 输出目录")
    args = ap.parse_args()

    # 1. 数据获取（cTrader 或合成）
    if args.source == "ctrader":
        from_utc = _parse_utc_arg(args.from_utc)
        to_utc = _parse_utc_arg(args.to_utc)
        if to_utc is None:
            now = datetime.now(timezone.utc)
            to_utc = now.replace(minute=0, second=0, microsecond=0)  # 只取已收盘整点K线
        if from_utc >= to_utc:
            print("ERROR: --from 必须早于 --to")
            return 1
        tag = f"{args.symbol}_{args.timeframe.upper()}"
        run_id = (
            f"{datetime.now(timezone.utc):%Y%m%dT%H%M%SZ}_{tag}"
            f"_{from_utc:%Y%m%d}_{to_utc:%Y%m%d}_seed{args.seed}_{args.population}"
        )
    else:
        tag = f"synthetic_{args.bars}"
        run_id = f"{datetime.now(timezone.utc):%Y%m%dT%H%M%SZ}_{tag}_seed{args.seed}_{args.population}"

    run_dir = Path(args.out) if args.out else ROOT / "runs" / run_id
    run_dir.mkdir(parents=True, exist_ok=True)
    print(f"run dir: {run_dir}")

    if args.source == "ctrader":
        print(
            f"[1/8] 从 cTrader MCP 下载 {args.symbol} {args.timeframe} "
            f"{from_utc:%Y-%m-%d} .. {to_utc:%Y-%m-%d} ..."
        )
        raw_csv = (
            ROOT
            / "datasets"
            / f"{args.symbol}_{args.timeframe.upper()}_{from_utc:%Y%m%d}_{to_utc:%Y%m%d}.csv"
        )
        meta_csv = raw_csv.with_suffix(raw_csv.suffix + ".json")
        if raw_csv.exists():
            # 缓存命中：跳过重新下载（同一品种/区间），元数据从相邻 json 读取
            print(f"复用已下载数据：{raw_csv}")
            mcp_meta = json.loads(meta_csv.read_text(encoding="utf-8")) if meta_csv.exists() else {}
        else:
            mcp_meta = download_history(
                args.symbol,
                args.timeframe,
                from_utc,
                to_utc,
                raw_csv,
                mcp_url=args.mcp_url or DEFAULT_MCP_URL,
                spread_pips=args.spread_pips,
            )
            meta_csv.write_text(json.dumps(mcp_meta, indent=2), encoding="utf-8")
        (run_dir / "mcp_metadata.json").write_text(
            json.dumps(mcp_meta, indent=2), encoding="utf-8"
        )
        # 缓存命中时元数据可能缺失，用 get 容错打印，避免 KeyError
        print(
            f"数据就绪：{mcp_meta.get('bar_count', '?')} 根，"
            f"{mcp_meta.get('first_bar_utc', '?')} .. {mcp_meta.get('last_bar_utc', '?')}"
        )
        df = load_ohlc_csv(raw_csv)
        audit = audit_ohlc(df)
        df = clean_ohlc(df)
    else:
        print(f"[1/8] 生成合成数据 {args.bars} 根（管线验证用）...")
        df = generate_synthetic_ohlc(n_bars=args.bars, seed=args.seed)
        audit = audit_ohlc(df)
        df = clean_ohlc(df)
    df.to_csv(run_dir / "ohlc.csv")

    print("[2/8] 计算滚动特征 ...")
    feats = compute_rolling_features(df)

    print("[3/8] 检测突破事件并标注 ...")
    events = detect_breakout_events(df, feats)
    events = label_events(df, events)
    if events.empty:
        print("ERROR: 没有可标注的突破事件；请检查数据范围或换种子")
        return 1
    n_trend = int(events["passes_trend_filter"].sum())
    if args.population == "trend_filtered":
        events = events[events["passes_trend_filter"]].reset_index(drop=True)

    print("[4/8] 构建数据集 + 时序切分 ...")
    ds = build_dataset(feats, events)
    ds.to_csv(run_dir / "dataset.csv", index=False)
    splits = time_ordered_split(ds)
    split_info = {
        name: {
            "n": int(len(s)),
            "first_event_time": str(s["event_time"].iloc[0]) if len(s) else None,
            "last_event_time": str(s["event_time"].iloc[-1]) if len(s) else None,
            "pos_rate": float(s["label"].mean()) if len(s) else None,
        }
        for name, s in splits.items()
    }

    print("[5/8] 泄漏审计（截断重算比对）...")
    audit_res = leakage_audit(df, ds, n_samples=args.audit_samples)

    print("[6/8] 训练 LightGBM ...")
    scaler = fit_scaler(splits["train"])
    (run_dir / "scaler.json").write_text(json.dumps(scaler, indent=2), encoding="utf-8")
    train_res = train_and_evaluate(splits, run_dir, seed=args.seed)
    X_test = standardize(splits["test"], scaler)

    print("[7/8] 导出 ONNX + 一致性验证 ...")
    onnx_path = run_dir / "model.onnx"
    convert_and_save(train_res["model"], cfg.N_FEATURES, onnx_path)
    verify = verify_roundtrip(onnx_path, train_res["model"], X_test)

    print("[8/8] 写报告 ...")
    m = train_res["metrics"]
    sections = [
        ("Frozen contract", json.dumps(
            {
                "breakout_lookback": cfg.BREAKOUT_LOOKBACK,
                "breakout_mode": cfg.BREAKOUT_MODE,
                "min_breakout_atr": cfg.MIN_BREAKOUT_ATR,
                "forward_window": cfg.FORWARD_WINDOW,
                "win_atr": cfg.WIN_ATR,
                "loss_atr": cfg.LOSS_ATR,
                "n_features": cfg.N_FEATURES,
                "population": args.population,
                "seed": args.seed,
                "source": args.source,
            },
            indent=2,
        )),
        ("Data audit", json.dumps(audit, indent=2)),
        ("Events", json.dumps(
            {
                "events_total": int(len(events)),
                "labels_1": int(events["label"].sum()),
                "labels_0": int((events["label"] == 0).sum()),
                "direction_up": int((events["direction"] == 1).sum()),
                "direction_dn": int((events["direction"] == -1).sum()),
                "passes_trend_filter": n_trend,
            },
            indent=2,
        )),
        ("Time-ordered split", json.dumps(split_info, indent=2)),
        ("Leakage audit", json.dumps(audit_res, indent=2, ensure_ascii=False)),
        ("Model metrics", json.dumps(m, indent=2)),
        ("ONNX verify", json.dumps(verify, indent=2)),
    ]
    write_report(run_dir, sections)

    print("\n=== summary ===")
    print(
        f"events: {len(events)} (pos {int(events['label'].sum())} / "
        f"neg {int((events['label'] == 0).sum())})"
    )
    print(f"split: {json.dumps(split_info)}")
    print(f"leakage_ok: {audit_res['leakage_ok']} (checked {audit_res['checked_events']} events)")
    print(
        f"test auc: {m['test']['auc']}, brier: {m['test']['brier']:.4f}, "
        f"prec@0.65: {m['test']['precision_at_threshold']:.3f}, "
        f"rec@0.65: {m['test']['recall_at_threshold']:.3f}"
    )
    print(f"onnx consistent: {verify['consistent']} (max_abs_diff {verify['max_abs_diff']:.3e})")
    print(f"artifacts: model.onnx, scaler.json, model.txt, metrics.json, report.md -> {run_dir}")

    # 门禁：泄漏审计 + ONNX 一致性 + 测试集双类别（AUC 可计算）全部通过才算成功
    ok = audit_res["leakage_ok"] and verify["consistent"] and m["test"]["auc"] is not None
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())

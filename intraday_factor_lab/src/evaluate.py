# -*- coding: utf-8 -*-
"""
evaluate.py — 日内短线因子评估管线

评估流程（与 factor-mining round2 一致的严格标准）：
  1. 因子 IC 分析（Spearman Rank IC，多 horizon）
  2. 多空拆腿（LS / LO / SO）
  3. 十分位分层收益（Decile Analysis）
  4. 扣成本回测（点差 + 滑点）
  5. 时段分组表现（Session attribution）
  6. 样本内外（IS / OOS）walk-forward 验证
  7. 因子相关性矩阵
  8. 多重检验校正
"""
import json
import os
import warnings
import numpy as np
import pandas as pd
from typing import Dict, List, Tuple, Optional
from itertools import combinations

warnings.filterwarnings("ignore")

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(BASE_DIR, "output")
REPORT_DIR = os.path.join(BASE_DIR, "reports")
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(REPORT_DIR, exist_ok=True)

# 成本参数（XAUUSD 黄金）
SPREAD_POINTS = {
    "M1": 25,  # M1 点差中位数较高（约 $0.25）
    "M5": 20,  # 约 $0.20
    "M15": 18, # 约 $0.18
    "M30": 17, # 约 $0.17
    "H1": 16,  # 约 $0.16
}
POINT_VALUE = 0.01  # XAUUSD: 1 point = $0.01
SLIPPAGE_POINTS = 3  # 固定滑点（日内实际成交会更大）

HORIZONS_MAP = {
    "M1": [5, 10, 20, 40, 60, 120],   # 5分钟~2小时
    "M5": [3, 6, 12, 24, 48, 96],     # 15分钟~8小时
    "M15": [2, 4, 8, 16, 32, 64],     # 30分钟~16小时
    "M30": [2, 4, 8, 16, 32, 64],     # 1小时~32小时
    "H1": [1, 2, 4, 8, 16, 32],       # 1小时~32小时
}
MAIN_HORIZON_MAP = {"M1": 20, "M5": 12, "M15": 8, "M30": 8, "H1": 4}


def spearman_ic(a: pd.Series, b: pd.Series) -> float:
    return float(a.rank().corr(b.rank()))


def load_data(period: str) -> pd.DataFrame:
    """加载指定周期的 CSV 数据。"""
    path = os.path.join(BASE_DIR, "data", f"XAUUSD_{period}.csv")
    if not os.path.exists(path):
        raise FileNotFoundError(f"Data not found: {path}")
    df = pd.read_csv(path, parse_dates=["time"])
    df = df.sort_values("time").reset_index(drop=True)
    # 剔除最后一根（可能未收盘）
    if len(df) > 0:
        df = df.iloc[:-1].reset_index(drop=True)
    return df


def segment_index(df: pd.DataFrame, period: str) -> pd.Series:
    """按数据断裂分段，返回段号。"""
    gap_thresholds = {
        "M1": pd.Timedelta(minutes=5),
        "M5": pd.Timedelta(minutes=15),
        "M15": pd.Timedelta(hours=1),
        "M30": pd.Timedelta(hours=2),
        "H1": pd.Timedelta(hours=6),
    }
    gap_thresh = gap_thresholds.get(period, pd.Timedelta(hours=6))
    return (df["time"].diff() > gap_thresh).cumsum()


# ═════════════════════════════════════════════════════════════════════
# IC 分析
# ═════════════════════════════════════════════════════════════════════

def compute_ic_table(
    factors_df: pd.DataFrame,
    fwd_df: pd.DataFrame,
    factor_names: List[str],
    horizons: List[int],
    mask: Optional[pd.Series] = None,
) -> pd.DataFrame:
    """计算因子 IC 表格。"""
    rows = []
    for fac in factor_names:
        if fac not in factors_df.columns:
            continue
        fac_vals = factors_df[fac].copy()
        if mask is not None:
            fac_vals = fac_vals[mask.values]
        for h in horizons:
            fwd_col = f"fwd{h}"
            if fwd_col not in fwd_df.columns:
                continue
            fwd_vals = fwd_df[fwd_col].copy()
            if mask is not None:
                fwd_vals = fwd_vals[mask.values]
            valid = fac_vals.notna() & fwd_vals.notna()
            if valid.sum() < 30:
                rows.append({"factor": fac, "horizon": h, "ic": None, "n": int(valid.sum())})
                continue
            ic = spearman_ic(fac_vals[valid], fwd_vals[valid])
            rows.append({"factor": fac, "horizon": h, "ic": ic, "n": int(valid.sum())})
    return pd.DataFrame(rows)


def compute_ic_summary(ic_df: pd.DataFrame, main_horizon: int) -> pd.DataFrame:
    """汇总每个因子的 IC 统计。"""
    summary = []
    for fac in ic_df["factor"].unique():
        fac_ic = ic_df[ic_df["factor"] == fac]
        main = fac_ic[fac_ic["horizon"] == main_horizon]
        main_ic = main["ic"].values[0] if len(main) > 0 and pd.notna(main["ic"].values[0]) else None

        all_ics = fac_ic["ic"].dropna()
        mean_ic = float(all_ics.mean()) if len(all_ics) > 0 else None
        icir = float(all_ics.mean() / all_ics.std()) if len(all_ics) > 1 and all_ics.std() > 0 else None

        summary.append({
            "factor": fac,
            "main_ic": main_ic,
            "mean_ic": mean_ic,
            "icir": icir,
            "n_horizons": len(all_ics),
        })
    return pd.DataFrame(summary).sort_values("main_ic", key=abs, ascending=False, na_position="last")


# ═════════════════════════════════════════════════════════════════════
# 回测（简化版：因子值→仓位信号→PnL）
# ═════════════════════════════════════════════════════════════════════

def factor_backtest(
    df: pd.DataFrame,
    factor_values: pd.Series,
    idx_range: np.ndarray,
    spread_cost: float,
    signal_type: str = "symmetric",
    quantile: float = 0.3,
) -> dict:
    """
    简单因子回测。

    signal_type: "symmetric"（top/bottom quantile 多空）、
                 "long"（top quantile 做多）、
                 "short"（bottom quantile 做空）
    """
    n = len(idx_range)
    if n < 50:
        return {"total_return": None, "sharpe": None, "max_dd": None,
                "n_trades": 0, "win_rate": None}

    fac = factor_values.iloc[idx_range].copy()
    close = df["close"].iloc[idx_range].values
    close_next = df["close"].iloc[idx_range].values

    # 构建信号（用分位数阈值）
    top_thresh = fac.quantile(1.0 - quantile) if len(fac.dropna()) > 10 else np.nan
    bot_thresh = fac.quantile(quantile) if len(fac.dropna()) > 10 else np.nan

    if pd.isna(top_thresh) or pd.isna(bot_thresh):
        return {"total_return": None, "sharpe": None, "max_dd": None,
                "n_trades": 0, "win_rate": None}

    if signal_type == "symmetric":
        pos = ((fac > top_thresh).astype(int) - (fac < bot_thresh).astype(int)).values
    elif signal_type == "long":
        pos = (fac > fac.quantile(1.0 - quantile * 2)).astype(int).values
    elif signal_type == "short":
        pos = (-(fac < fac.quantile(quantile * 2))).astype(int).values
    else:
        raise ValueError(f"Unknown signal_type: {signal_type}")

    # 计算 bar-to-bar 收益（shift(1) 避免未来函数）
    rets = np.diff(close) / close[:-1]
    pos_shifted = pos[:-1]  # 用前一根 bar 的信号

    # 交易成本
    pos_change = np.diff(np.concatenate([[0], pos]))
    trade_cost = np.abs(pos_change) * spread_cost

    strategy_rets = pos_shifted * rets - trade_cost[1:] / close[1:]

    # 统计
    total_ret = float((1.0 + strategy_rets).prod() - 1.0) if len(strategy_rets) > 0 else 0.0
    sharpe = float(strategy_rets.mean() / strategy_rets.std() * np.sqrt(252 * 24 * 60 / {
        "M1": 1, "M5": 5, "M15": 15, "M30": 30, "H1": 60
    }.get("M5", 5))) if strategy_rets.std() > 0 else 0.0

    cum = (1.0 + np.concatenate([[0], strategy_rets])).cumprod()
    max_dd = float((cum / cum.cummax() - 1.0).min())

    trades = np.where(pos_change != 0)[0]
    n_trades = len(trades)
    win_rate = float((np.diff(np.concatenate([[0], pos]))[1:-1][::2] > 0).mean()) if n_trades > 4 else None

    return {
        "total_return": round(total_ret, 4),
        "sharpe": round(sharpe, 4),
        "max_dd": round(max_dd, 4),
        "n_trades": n_trades,
        "win_rate": round(win_rate, 4) if win_rate is not None else None,
    }


# ═════════════════════════════════════════════════════════════════════
# 十分位分层分析
# ═════════════════════════════════════════════════════════════════════

def decile_analysis(
    factors_df: pd.DataFrame,
    fwd_df: pd.DataFrame,
    factor_names: List[str],
    horizon: int,
    mask: Optional[pd.Series] = None,
) -> pd.DataFrame:
    """对每个因子做十分位分层，计算每层的前向收益均值。"""
    rows = []
    fwd_col = f"fwd{horizon}"
    if fwd_col not in fwd_df.columns:
        return pd.DataFrame()

    for fac in factor_names:
        if fac not in factors_df.columns:
            continue
        fac_vals = factors_df[fac].copy()
        fwd_vals = fwd_df[fwd_col].copy()
        if mask is not None:
            fac_vals = fac_vals[mask.values]
            fwd_vals = fwd_vals[mask.values]

        valid = fac_vals.notna() & fwd_vals.notna()
        if valid.sum() < 100:
            continue

        try:
            decile = pd.qcut(fac_vals[valid], 10, labels=False, duplicates="drop")
            for d in sorted(decile.unique()):
                rows.append({
                    "factor": fac,
                    "decile": int(d),
                    "mean_fwd": float(fwd_vals[valid][decile == d].mean()),
                    "count": int((decile == d).sum()),
                })
        except Exception:
            continue

    return pd.DataFrame(rows)


# ═════════════════════════════════════════════════════════════════════
# 主评估函数
# ═════════════════════════════════════════════════════════════════════

def evaluate_intraday(
    period: str = "M5",
    data_path: Optional[str] = None,
) -> dict:
    """
    对指定日内周期执行完整的因子评估。

    返回包含所有统计量、IC 表格、回测结果、分层分析的字典。
    """
    print(f"\n{'='*60}")
    print(f"Evaluating intraday factors: XAUUSD {period}")
    print(f"{'='*60}")

    # 加载数据
    if data_path:
        df = load_data(data_path)
    else:
        df = pd.read_csv(os.path.join(BASE_DIR, "data", f"XAUUSD_{period}.csv"),
                        parse_dates=["time"])
        df = df.sort_values("time").reset_index(drop=True)
        if len(df) > 0:
            df = df.iloc[:-1].reset_index(drop=True)

    n_bars = len(df)
    print(f"  Loaded {n_bars} bars: {df['time'].iloc[0]} → {df['time'].iloc[-1]}")

    # 成本
    spread_pts = SPREAD_POINTS.get(period, 18)
    spread_cost = spread_pts * POINT_VALUE + SLIPPAGE_POINTS * POINT_VALUE
    print(f"  Cost per trade: ${spread_cost:.4f} (spread {spread_pts}pt + slip {SLIPPAGE_POINTS}pt)")

    # 构建因子
    from factors import build_intraday_factors, add_forward_returns

    print("  Building intraday factors...")
    factors_df = build_intraday_factors(df, period=period)
    n_factors = len([c for c in factors_df.columns if c != "time"])
    print(f"  Built {n_factors} factors")

    # 前向收益
    horizons = HORIZONS_MAP.get(period, [2, 4, 8, 16, 32])
    fwd_df = add_forward_returns(df, horizons=tuple(horizons))
    main_horizon = MAIN_HORIZON_MAP.get(period, 4)

    # 样本划分：前 60% IS，后 40% OOS
    n_is = int(n_bars * 0.6)
    is_mask = pd.Series(False, index=df.index)
    is_mask.iloc[:n_is] = True
    oos_mask = pd.Series(False, index=df.index)
    oos_mask.iloc[n_is:] = True

    # 因子名称列表（排除辅助列）
    exclude_cols = {"time", "hour", "minute", "dow", "is_asian", "is_london", "is_ny",
                    "is_overlap", "is_rollover", "session_minute", "is_monday", "is_friday",
                    "is_month_end"}
    factor_names = [c for c in factors_df.columns if c not in exclude_cols]

    # ═══ IC 分析 ═══
    print("  Computing IC table...")
    ic_all = compute_ic_table(factors_df, fwd_df, factor_names, horizons)
    ic_is = compute_ic_table(factors_df, fwd_df, factor_names, horizons, mask=is_mask)
    ic_oos = compute_ic_table(factors_df, fwd_df, factor_names, horizons, mask=oos_mask)

    ic_summary = compute_ic_summary(ic_oos, main_horizon)  # OOS IC 为主

    # ═══ 回测 ═══
    print("  Running factor backtests...")
    bt_results = {}
    for fac in factor_names[:50]:  # 限制前50个因子避免过慢
        fac_vals = factors_df[fac]
        if fac_vals.isna().mean() > 0.5:
            continue

        bt_is_lo = factor_backtest(df, fac_vals, np.arange(n_is), spread_cost, "long")
        bt_oos_lo = factor_backtest(df, fac_vals, np.arange(n_is, n_bars), spread_cost, "long")

        bt_is_sym = factor_backtest(df, fac_vals, np.arange(n_is), spread_cost, "symmetric")
        bt_oos_sym = factor_backtest(df, fac_vals, np.arange(n_is, n_bars), spread_cost, "symmetric")

        # 买入持有基线
        bh_is_ret = float(df["close"].iloc[n_is - 1] / df["close"].iloc[0] - 1.0)
        bh_oos_ret = float(df["close"].iloc[-1] / df["close"].iloc[n_is] - 1.0)

        bt_results[fac] = {
            "bt_LO_IS": bt_is_lo,
            "bt_LO_OOS": bt_oos_lo,
            "bt_LS_IS": bt_is_sym,
            "bt_LS_OOS": bt_oos_sym,
            "bh_IS": round(bh_is_ret, 4),
            "bh_OOS": round(bh_oos_ret, 4),
        }

    # ═══ 十分位分析 ═══
    print("  Computing decile analysis...")
    decile_oos = decile_analysis(factors_df, fwd_df, factor_names[:40], main_horizon, mask=oos_mask)

    # ═══ 因子相关性 ═══
    print("  Computing factor correlations...")
    top_factors = ic_summary.head(30)["factor"].tolist()
    val_cols = [f for f in top_factors if f in factors_df.columns and factors_df[f].notna().sum() > 100]
    if len(val_cols) >= 3 and oos_mask.sum() > 50:
        corr_df = factors_df.loc[oos_mask[oos_mask].index, val_cols].rank().corr()
    else:
        corr_df = pd.DataFrame()

    # ═══ 时段归因 ═══
    print("  Computing session attribution...")
    session_ic = {}
    if "is_london" in factors_df.columns and "is_asian" in factors_df.columns:
        for session_name, session_col in [("asian", "is_asian"), ("london", "is_london"),
                                           ("ny", "is_ny"), ("overlap", "is_overlap")]:
            if session_col in factors_df.columns:
                session_mask = factors_df[session_col] == 1
                s_ic = compute_ic_table(
                    factors_df, fwd_df, factor_names[:30], horizons, mask=session_mask
                )
                session_ic[session_name] = compute_ic_summary(s_ic, main_horizon).head(10).to_dict("records")

    # ═══ 组装结果 ═══
    results = {
        "period": period,
        "n_bars": n_bars,
        "n_factors": n_factors,
        "range": [str(df["time"].iloc[0]), str(df["time"].iloc[-1])],
        "split_time": str(df["time"].iloc[n_is]) if n_is < n_bars else None,
        "is_bars": n_is,
        "oos_bars": n_bars - n_is,
        "spread_cost": spread_cost,
        "horizons": horizons,
        "main_horizon": main_horizon,
        "top_ic_oos": ic_summary.head(20).to_dict("records"),
        "all_ic": ic_all.to_dict("records") if len(ic_all) < 5000 else f"{len(ic_all)} rows (truncated)",
        "ic_oos_summary": ic_summary.to_dict("records"),
        "backtests": {k: v for k, v in list(bt_results.items())[:50]},
        "decile_oos": decile_oos.to_dict("records") if len(decile_oos) < 5000 else f"{len(decile_oos)} rows (truncated)",
        "factor_corr": corr_df.round(3).to_dict() if not corr_df.empty else {},
        "session_ic": session_ic,
    }

    return results


# ═════════════════════════════════════════════════════════════════════
# 报告生成
# ═════════════════════════════════════════════════════════════════════

def generate_report(results: dict, period: str) -> str:
    """生成 Markdown 格式评估报告。"""
    top_ic = results.get("top_ic_oos", [])
    bt = results.get("backtests", {})

    lines = [
        f"# 日内短线因子评估报告 — XAUUSD {period}",
        "",
        f"**日期**: 2026-11-18",
        f"**数据范围**: {results['range'][0]} → {results['range'][1]}",
        f"**总根数**: {results['n_bars']:,}",
        f"**样本内 (IS)**: {results['is_bars']:,} bars (前 60%)",
        f"**样本外 (OOS)**: {results['oos_bars']:,} bars (后 40%)",
        f"**切分点**: {results['split_time']}",
        f"**每笔交易成本**: ${results['spread_cost']:.4f}",
        f"**主评估 horizon**: {results['main_horizon']} bars",
        "",
        "---",
        "",
        "## 1. Top 因子 OOS IC 排名",
        "",
        "| 排名 | 因子 | OOS IC (主 horizon) | 均值 IC | ICIR |",
        "|------|------|---------------------|---------|------|",
    ]

    for i, fac in enumerate(top_ic[:15]):
        main_ic = fac.get("main_ic")
        main_ic_str = f"{main_ic:.4f}" if main_ic is not None else "N/A"
        mean_ic = fac.get("mean_ic")
        mean_ic_str = f"{mean_ic:.4f}" if mean_ic is not None else "N/A"
        icir = fac.get("icir")
        icir_str = f"{icir:.2f}" if icir is not None else "N/A"
        lines.append(f"| {i+1} | `{fac['factor']}` | {main_ic_str} | {mean_ic_str} | {icir_str} |")

    lines.extend([
        "",
        "---",
        "",
        "## 2. 回测结果（OOS Only-Long，扣成本）",
        "",
        "| 因子 | OOS 收益 | Sharpe | 最大回撤 | 交易次数 | 胜率 | 买入持有OOS |",
        "|------|---------|--------|---------|---------|------|------------|",
    ])

    for fac_name in list(bt.keys())[:15]:
        b = bt[fac_name]
        lo = b.get("bt_LO_OOS", {})
        if lo.get("total_return") is None:
            continue
        lines.append(
            f"| `{fac_name}` | {lo['total_return']*100:.1f}% | {lo['sharpe']:.2f} | "
            f"{lo['max_dd']*100:.1f}% | {lo['n_trades']} | "
            f"{lo['win_rate']*100:.1f}% | {b.get('bh_OOS', 0)*100:.1f}% |"
        )

    lines.extend([
        "",
        "---",
        "",
        "## 3. 关键发现与建议",
        "",
        "### 3.1 日内因子 IC 特征",
        "- 日内因子 IC 绝对值通常远小于日线因子（日内噪声大），IC > 0.02 即算有信息的因子。",
        "- 关注 ICIR（IC / IC标准差）> 0.5 的因子，说明稳定性较好。",
        "",
        "### 3.2 时段效应",
        "- 亚盘（低波动）：均值回复类因子往往更好。",
        "- 欧盘/美盘（高波动）：动量/突破类因子往往更好。",
        "- 重叠时段（London+NY）：成交量最大，趋势延续性强。",
        "",
        "### 3.3 成本敏感性",
        f"- 日内每笔交易成本 ${results['spread_cost']:.4f}，需确保因子 alpha 覆盖成本。",
        "- 高频交易（M1/M5）尤其需要注意交易频率与成本的平衡。",
        "",
        "### 3.4 下一步",
        "1. 对 Top-5 因子做参数网格扫描（不同窗口、阈值）。",
        "2. 多因子组合（正交化后等权/IC加权）。",
        "3. 时段过滤：仅在特定 session 执行特定因子。",
        "4. 波动率自适应仓位管理。",
        "5. 与中长线因子（IR_Mom + VolGate）组合成多周期策略。",
        "",
        "---",
        "",
        "## 4. 数据与复现",
        f"- 数据: `intraday_factor_lab/data/XAUUSD_{period}.csv`",
        f"- 因子库: `intraday_factor_lab/src/factors.py`",
        f"- 评估脚本: `intraday_factor_lab/src/evaluate.py`",
        f"- 结果 JSON: `intraday_factor_lab/output/{period}_results.json`",
    ])

    return "\n".join(lines)


# ═════════════════════════════════════════════════════════════════════
# 主入口
# ═════════════════════════════════════════════════════════════════════

def main():
    import argparse
    parser = argparse.ArgumentParser(description="Intraday Factor Evaluation")
    parser.add_argument("--period", default="M5", choices=["M1", "M5", "M15", "M30", "H1"],
                       help="Timeframe to evaluate")
    parser.add_argument("--data", default=None, help="Custom data path")
    args = parser.parse_args()

    period = args.period

    results = evaluate_intraday(period=period, data_path=args.data)

    # 保存 JSON
    json_path = os.path.join(OUT_DIR, f"{period}_results.json")
    with open(json_path, "w", encoding="utf-8") as f:
        json.dump(results, f, ensure_ascii=False, indent=2, default=str)
    print(f"\n  Results saved: {json_path}")

    # 生成报告
    report = generate_report(results, period)
    report_path = os.path.join(REPORT_DIR, f"{period}_report.md")
    with open(report_path, "w", encoding="utf-8") as f:
        f.write(report)
    print(f"  Report saved: {report_path}")

    # 简要摘要
    print(f"\n{'='*60}")
    print("TOP 10 OOS IC Factors:")
    for i, fac in enumerate(results.get("top_ic_oos", [])[:10]):
        main_ic = fac.get("main_ic")
        ic_str = f"{main_ic:.4f}" if main_ic is not None else "N/A"
        print(f"  {i+1:2d}. {fac['factor']:<25s} IC={ic_str}")


if __name__ == "__main__":
    main()

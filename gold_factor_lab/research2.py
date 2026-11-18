# -*- coding: utf-8 -*-
"""
research2.py — 复合因子构建 + 简易策略验证 + 分年度 IC 稳定性。

输出:
    reports/composite.csv        复合因子与策略净值
    reports/research2_report.md  报告
"""
import os
import numpy as np
import pandas as pd

from factors import build_factor_panel, add_forward_returns

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, "data")
REPORTS = os.path.join(HERE, "reports")
os.makedirs(REPORTS, exist_ok=True)

COST_BP = 6.0  # 单边成本（1 bp = 0.0001）

# 复合因子：经济含义清晰、IC 稳定、彼此互补
COMPOSITE = [
    ("donchian55", +1),      # 55 日突破（趋势）
    ("ma50_200", +1),        # 长周期均线多头排列
    ("ma_align", +1),        # 均线排列一致性
    ("roc120", +1),          # 长期动量
    ("pct_from_high60", +1), # 距 60 日高点位置（高位续涨概率）
    ("obv", +1),             # 量能确认
    ("dxy_roc20", -1),       # 美元动量（负相关）
    ("dxy_dist_ma50", -1),   # 美元水平（负相关）
    ("gold_dxy_ratio", +1),  # 金/美元相对强弱
]


def load(name):
    df = pd.read_csv(os.path.join(DATA, name), encoding="utf-8-sig")
    df["time"] = pd.to_datetime(df["time"])
    return df.sort_values("time").reset_index(drop=True)


def yearly_ic(panel, factor_cols, horizon=20):
    panel = panel.copy()
    panel["year"] = panel["time"].dt.year
    rows = []
    for f in factor_cols:
        sub = panel.dropna(subset=[f, f"fwd{horizon}"])
        g = sub.groupby("year").apply(
            lambda x: x[f].rank().corr(x[f"fwd{horizon}"].rank()) if len(x) > 20 else np.nan,
            include_groups=False,
        )
        g = g.dropna()
        rows.append({
            "factor": f,
            "ic_mean": g.mean(),
            "ic_std": g.std(ddof=0),
            "icir": g.mean() / g.std(ddof=0) if g.std(ddof=0) > 0 else np.nan,
            "pos_years": (g > 0).sum(),
            "n_years": len(g),
            **{f"y{y}": g.get(y, np.nan) for y in range(2015, 2027)},
        })
    return pd.DataFrame(rows)


def build_composite(panel):
    df = panel.copy()
    z = pd.DataFrame(index=df.index)
    for f, sign in COMPOSITE:
        s = df[f]
        m = s.rolling(252, min_periods=120).mean()
        sd = s.rolling(252, min_periods=120).std(ddof=0)
        z[f] = sign * (s - m) / sd.replace(0.0, np.nan)
    df["composite"] = z.mean(axis=1, skipna=True)
    # 复合因子再做一个 60 日滚动 z，用于阈值判断
    m = df["composite"].rolling(60, min_periods=30).mean()
    sd = df["composite"].rolling(60, min_periods=30).std(ddof=0)
    df["composite_z"] = (df["composite"] - m) / sd.replace(0.0, np.nan)
    return df


def backtest(df, pos_col, cost_bp=COST_BP, long_only=False):
    """pos_col: 目标仓位（-1/0/1 或任意倍数）。按日调仓，成本按仓位变化计。"""
    d = df[["time", "close", pos_col]].dropna().copy()
    d["ret"] = d["close"].pct_change().fillna(0.0)
    d["pos"] = d[pos_col]
    d["dpos"] = d["pos"].diff().abs().fillna(d["pos"].abs())
    d["net"] = d["pos"].shift(1).fillna(0.0) * d["ret"] - d["dpos"] * cost_bp * 1e-4
    d["eq"] = (1.0 + d["net"]).cumprod()
    return d


def stats(d):
    eq = d["eq"]
    years = (d["time"].iloc[-1] - d["time"].iloc[0]).days / 365.25
    cagr = eq.iloc[-1] ** (1 / years) - 1 if years > 0 and eq.iloc[-1] > 0 else np.nan
    vol = d["net"].std(ddof=0) * np.sqrt(252)
    sharpe = d["net"].mean() / d["net"].std(ddof=0) * np.sqrt(252) if d["net"].std(ddof=0) > 0 else np.nan
    dd = (eq / eq.cummax() - 1.0).min()
    trades = int((d["dpos"] > 1e-9).sum())
    return {"cagr": cagr, "vol": vol, "sharpe": sharpe, "maxdd": dd, "trades": trades, "final": eq.iloc[-1]}


def main():
    gold = load("XAUUSDm_D1.csv")
    dxy = load("DXYm_D1.csv")
    F = build_factor_panel(gold, dxy)
    R = add_forward_returns(gold, [5, 10, 20, 60])
    panel = F.merge(R, on="time", how="inner")

    factor_cols = [c for c in F.columns if c != "time"]

    # 分年度 IC
    yic = yearly_ic(panel, [f for f, _ in COMPOSITE])
    yic.to_csv(os.path.join(REPORTS, "yearly_ic.csv"), index=False, encoding="utf-8-sig")

    # 复合因子
    df = build_composite(panel)

    # 策略
    df["pos_sign"] = np.sign(df["composite"])
    df["pos_thr"] = np.where(df["composite_z"] > 0.3, 1, np.where(df["composite_z"] < -0.3, -1, 0))
    df["pos_long"] = np.where(df["composite"] > 0, 1, 0)
    df["pos_long_thr"] = np.where(df["composite_z"] > 0.3, 1, 0)

    # 基准：买入持有
    df["pos_bh"] = 1.0

    results = {}
    for name, col in [("复合-双边(符号)", "pos_sign"), ("复合-双边(阈值)", "pos_thr"),
                      ("复合-多头(符号)", "pos_long"), ("复合-多头(阈值)", "pos_long_thr"),
                      ("买入持有", "pos_bh")]:
        results[name] = stats(backtest(df, col))

    df.to_csv(os.path.join(REPORTS, "composite.csv"), index=False, encoding="utf-8-sig")

    # 报告
    lines = ["# 复合因子与策略验证\n"]
    lines.append("## 1. 复合因子构成（等权 z-score）\n")
    lines.append("| 因子 | 方向 | 经济含义 |")
    lines.append("|---|---|---|")
    meaning = {
        "donchian55": "55 日突破，趋势跟随",
        "ma50_200": "长周期均线排列",
        "ma_align": "多均线一致性",
        "roc120": "长期动量",
        "pct_from_high60": "距 60 日高点位置",
        "obv": "量能确认",
        "dxy_roc20": "美元动量（负相关）",
        "dxy_dist_ma50": "美元水平（负相关）",
        "gold_dxy_ratio": "金/美元相对强弱",
    }
    for f, s in COMPOSITE:
        lines.append(f"| {f} | {'+' if s > 0 else '-'} | {meaning[f]} |")

    lines.append("\n## 2. 分年度 IC（20 日前向，Spearman）\n")
    cols = ["factor", "ic_mean", "ic_std", "icir", "pos_years", "n_years"] + [f"y{y}" for y in range(2015, 2027)]
    lines.append("| " + " | ".join(cols) + " |")
    lines.append("|" + "---|" * len(cols))
    for _, r in yic.iterrows():
        vals = []
        for c in cols:
            v = r[c]
            vals.append(f"{v:.3f}" if isinstance(v, (float, np.floating)) and not pd.isna(v) else ("-" if pd.isna(v) else str(v)))
        lines.append("| " + " | ".join(vals) + " |")

    lines.append("\n## 3. 策略表现（XAUUSDm 日线，2015-2026，单边成本 6bp）\n")
    lines.append("| 策略 | 年化 | 波动 | Sharpe | 最大回撤 | 期末净值 | 调仓次数 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|")
    for name, s in results.items():
        lines.append(f"| {name} | {s['cagr']*100:.1f}% | {s['vol']*100:.1f}% | {s['sharpe']:.2f} | {s['maxdd']*100:.1f}% | {s['final']:.2f} | {s['trades']} |")

    with open(os.path.join(REPORTS, "research2_report.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines))

    print(pd.DataFrame(results).T.to_string())
    print("\n分年度 IC:\n", yic[["factor", "ic_mean", "icir", "pos_years"]].to_string(index=False))


if __name__ == "__main__":
    main()

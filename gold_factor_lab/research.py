# -*- coding: utf-8 -*-
"""
research.py — 黄金中长线因子 IC 研究与初步策略验证。

输出:
    reports/factor_panel.csv      因子面板（含前向收益）
    reports/factor_ic.csv         因子 IC / ICIR 汇总
    reports/factor_report.md      研究报告
    reports/decile.csv            关键因子分层收益
"""
import os
import numpy as np
import pandas as pd

from factors import build_factor_panel, add_forward_returns

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, "data")
REPORTS = os.path.join(HERE, "reports")
os.makedirs(REPORTS, exist_ok=True)

HORIZONS = [5, 10, 20, 60]
COST_BP = 6.0  # 单边成本（点差+手续费），黄金约 0.6 美元/盎司 ≈ 60 点


def load(name):
    df = pd.read_csv(os.path.join(DATA, name), encoding="utf-8-sig")
    df["time"] = pd.to_datetime(df["time"])
    return df.sort_values("time").reset_index(drop=True)


def main():
    gold = load("XAUUSDm_D1.csv")
    dxy = load("DXYm_D1.csv")

    F = build_factor_panel(gold, dxy)
    R = add_forward_returns(gold, HORIZONS)
    panel = F.merge(R.drop(columns=["close"]), on="time", how="inner")
    panel.to_csv(os.path.join(REPORTS, "factor_panel.csv"), index=False, encoding="utf-8-sig")

    factor_cols = [c for c in F.columns if c != "time"]

    # ---------- IC 汇总 ----------
    rows = []
    for f in factor_cols:
        sub = panel.dropna(subset=[f])
        if len(sub) < 200:
            continue
        row = {"factor": f, "n": len(sub)}
        for h in HORIZONS:
            x = sub[[f, f"fwd{h}"]].dropna()
            if len(x) < 100:
                row[f"ic{h}"] = np.nan
                continue
            ic = x[f].rank().corr(x[f"fwd{h}"].rank())  # Spearman（避免依赖 scipy）
            row[f"ic{h}"] = ic
        # ICIR（以 20 日为主）
        ic20 = sub[[f, "fwd20"]].dropna()
        if len(ic20) > 100:
            # 滚动 60 日 IC 序列的均值/标准差
            roll = ic20[f].rank().rolling(60).corr(ic20["fwd20"].rank())
            row["icir20"] = roll.mean() / roll.std(ddof=0) if roll.std(ddof=0) > 0 else np.nan
        rows.append(row)

    ic = pd.DataFrame(rows)
    for h in HORIZONS:
        ic[f"rank{h}"] = ic[f"ic{h}"].abs().rank(ascending=False)
    ic["rank_avg"] = ic[[f"rank{h}" for h in HORIZONS]].mean(axis=1)
    ic = ic.sort_values("rank_avg")
    ic.to_csv(os.path.join(REPORTS, "factor_ic.csv"), index=False, encoding="utf-8-sig")

    # ---------- 分层收益（20 日前向） ----------
    decile_rows = []
    top_factors = ic.head(12)["factor"].tolist()
    for f in top_factors:
        sub = panel[["time", f, "fwd20"]].dropna().copy()
        if len(sub) < 300:
            continue
        sub["decile"] = pd.qcut(sub[f].rank(method="first"), 10, labels=False) + 1
        g = sub.groupby("decile")["fwd20"].agg(["mean", "count"])
        for d, r in g.iterrows():
            decile_rows.append({"factor": f, "decile": int(d), "mean_fwd20": r["mean"], "n": int(r["count"])})
        # 多空：最高组 - 最低组
        top = g.loc[10, "mean"] if 10 in g.index else np.nan
        bot = g.loc[1, "mean"] if 1 in g.index else np.nan
        decile_rows.append({"factor": f, "decile": 99, "mean_fwd20": top - bot, "n": 0})
    dec = pd.DataFrame(decile_rows)
    dec.to_csv(os.path.join(REPORTS, "decile.csv"), index=False, encoding="utf-8-sig")

    # ---------- 研究报告 ----------
    lines = []
    lines.append("# 黄金中长线因子 IC 研究报告\n")
    lines.append(f"- 标的: XAUUSDm 日线，样本 {panel['time'].min().date()} ~ {panel['time'].max().date()}，共 {len(panel)} 根 K 线")
    lines.append(f"- 关联品种: DXYm（美元指数）")
    lines.append(f"- 方法: Spearman 秩相关（因子值 vs 未来 N 日收益），ICIR 为 60 日滚动 IC 均值/标准差\n")

    lines.append("## 1. 因子 IC 排名（按 |IC| 平均排名）\n")
    lines.append("| 因子 | IC5 | IC10 | IC20 | IC60 | ICIR20 | 平均排名 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|")
    for _, r in ic.head(25).iterrows():
        lines.append("| {f} | {ic5:.3f} | {ic10:.3f} | {ic20:.3f} | {ic60:.3f} | {icir:.2f} | {rank:.1f} |".format(
            f=r["factor"],
            ic5=r.get("ic5", np.nan), ic10=r.get("ic10", np.nan),
            ic20=r.get("ic20", np.nan), ic60=r.get("ic60", np.nan),
            icir=r.get("icir20", np.nan), rank=r.get("rank_avg", np.nan)))

    lines.append("\n## 2. 关键因子分层（20 日前向收益，多空=10组-1组）\n")
    lines.append("| 因子 | 1组 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10组 | 多空 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for f in top_factors:
        sub = dec[dec["factor"] == f]
        if sub.empty:
            continue
        vals = {int(r["decile"]): r["mean_fwd20"] for _, r in sub.iterrows() if r["decile"] != 99}
        ls = sub[sub["decile"] == 99]["mean_fwd20"]
        ls = ls.iloc[0] if len(ls) else np.nan
        lines.append("| {f} | {v} |".format(f=f, v=" | ".join(f"{vals.get(d, np.nan):.4f}" for d in range(1, 11)) + f" | {ls:.4f} |"))

    lines.append("\n## 3. 结论与建议\n")
    lines.append("- 见同目录 `../docs/黄金中长线因子EA设计文档.md`。\n")

    with open(os.path.join(REPORTS, "factor_report.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines))

    print("因子数:", len(factor_cols))
    print(ic.head(20).to_string(index=False))
    print("\n报告:", os.path.join(REPORTS, "factor_report.md"))


if __name__ == "__main__":
    main()

# -*- coding: utf-8 -*-
"""
trend_scan.py — 中长线趋势/宏观过滤系统的参数扫描与子区间稳健性检验。

目标: 找到一个在 2015-2026 全样本及多个子区间都稳健的黄金中长线趋势逻辑，
而不是靠单一参数过拟合。

输出: reports/trend_scan.csv, reports/trend_scan.md
"""
import os
import itertools
import numpy as np
import pandas as pd

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, "data")
REPORTS = os.path.join(HERE, "reports")
os.makedirs(REPORTS, exist_ok=True)

COST_BP = 6.0


def load(name):
    df = pd.read_csv(os.path.join(DATA, name), encoding="utf-8-sig")
    df["time"] = pd.to_datetime(df["time"])
    return df.sort_values("time").reset_index(drop=True)


def sma(s, n):
    return s.rolling(n, min_periods=n).mean()


def stats(d):
    eq = d["eq"]
    years = (d["time"].iloc[-1] - d["time"].iloc[0]).days / 365.25
    cagr = eq.iloc[-1] ** (1 / years) - 1 if years > 0 and eq.iloc[-1] > 0 else np.nan
    vol = d["net"].std(ddof=0) * np.sqrt(252)
    sharpe = d["net"].mean() / d["net"].std(ddof=0) * np.sqrt(252) if d["net"].std(ddof=0) > 0 else np.nan
    dd = (eq / eq.cummax() - 1.0).min()
    return cagr, vol, sharpe, dd, eq.iloc[-1]


def backtest(df, pos, cost_bp=COST_BP):
    d = pd.DataFrame({"time": df["time"], "close": df["close"], "pos": pos}).dropna()
    d["ret"] = d["close"].pct_change().fillna(0.0)
    d["dpos"] = d["pos"].diff().abs().fillna(d["pos"].abs())
    d["net"] = d["pos"].shift(1).fillna(0.0) * d["ret"] - d["dpos"] * cost_bp * 1e-4
    d["eq"] = (1.0 + d["net"]).cumprod()
    return d


def subperiod_stats(d, periods):
    out = {}
    for name, (a, b) in periods.items():
        s = d[(d["time"] >= a) & (d["time"] <= b)]
        if len(s) < 60:
            out[name] = np.nan
            continue
        # 子区间内从 1 开始的净值
        eq = s["eq"] / s["eq"].iloc[0]
        years = (s["time"].iloc[-1] - s["time"].iloc[0]).days / 365.25
        out[name] = eq.iloc[-1] ** (1 / years) - 1 if years > 0 else np.nan
    return out


def main():
    gold = load("XAUUSDm_D1.csv")
    dxy = load("DXYm_D1.csv")[["time", "close"]].rename(columns={"close": "dxy"})
    df = gold.merge(dxy, on="time", how="left")
    df["dxy"] = df["dxy"].ffill()
    df["dxy_ma200"] = sma(df["dxy"], 200)
    df["dxy_ma50"] = sma(df["dxy"], 50)

    periods = {
        "2015-2019": ("2015-01-01", "2019-12-31"),
        "2020-2022": ("2020-01-01", "2022-12-31"),
        "2023-2026": ("2023-01-01", "2026-12-31"),
    }

    rows = []

    def run(name, pos):
        d = backtest(df, pos)
        cagr, vol, sharpe, dd, final = stats(d)
        sub = subperiod_stats(d, periods)
        rows.append({"name": name, "cagr": cagr, "vol": vol, "sharpe": sharpe, "maxdd": dd,
                     "final": final, **sub})

    # 基准
    run("买入持有", pd.Series(1.0, index=df.index))

    # 1) 单均线趋势（多头/空头）
    for n in (50, 100, 150, 200, 250):
        ma = sma(df["close"], n)
        run(f"MA{n} 多头", (df["close"] > ma).astype(float))
        run(f"MA{n} 双边", np.sign(df["close"] - ma))

    # 2) 双均线
    for f, s in ((20, 50), (50, 100), (50, 200), (100, 200)):
        fast, slow = sma(df["close"], f), sma(df["close"], s)
        run(f"MA{f}/{s} 多头", (fast > slow).astype(float))
        run(f"MA{f}/{s} 双边", np.sign(fast - slow))

    # 3) Donchian 突破
    for n in (20, 55, 100, 200):
        hi = df["high"].rolling(n, min_periods=n).max().shift(1)
        lo = df["low"].rolling(n, min_periods=n).min().shift(1)
        run(f"Donchian{n} 多头", (df["close"] > hi).astype(float))
        run(f"Donchian{n} 双边", np.where(df["close"] > hi, 1.0, np.where(df["close"] < lo, -1.0, 0.0)))

    # 4) 均线趋势 + DXY 宏观过滤（仅当美元指数走弱时做多）
    for n in (100, 200):
        ma = sma(df["close"], n)
        base = (df["close"] > ma).astype(float)
        run(f"MA{n} 多头 + DXY<MA200", base * (df["dxy"] < df["dxy_ma200"]).astype(float))
        run(f"MA{n} 多头 + DXY<MA50", base * (df["dxy"] < df["dxy_ma50"]).astype(float))

    # 5) 双均线 + DXY 过滤
    for f, s in ((50, 200),):
        fast, slow = sma(df["close"], f), sma(df["close"], s)
        base = (fast > slow).astype(float)
        run(f"MA{f}/{s} 多头 + DXY<MA200", base * (df["dxy"] < df["dxy_ma200"]).astype(float))

    res = pd.DataFrame(rows)
    res.to_csv(os.path.join(REPORTS, "trend_scan.csv"), index=False, encoding="utf-8-sig")

    # 报告
    lines = ["# 中长线趋势系统扫描\n"]
    lines.append("指标: 年化收益 / 波动 / Sharpe / 最大回撤 / 期末净值；子区间为年化收益。\n")
    lines.append("| 策略 | 年化 | 波动 | Sharpe | 最大回撤 | 期末 | 2015-19 | 2020-22 | 2023-26 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for _, r in res.iterrows():
        lines.append("| {n} | {c:.1%} | {v:.1%} | {s:.2f} | {d:.1%} | {f:.2f} | {a:.1%} | {b:.1%} | {c2:.1%} |".format(
            n=r["name"], c=r["cagr"], v=r["vol"], s=r["sharpe"], d=r["maxdd"], f=r["final"],
            a=r["2015-2019"], b=r["2020-2022"], c2=r["2023-2026"]))

    with open(os.path.join(REPORTS, "trend_scan.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines))

    # 打印最优（按 Sharpe）
    print(res.sort_values("sharpe", ascending=False).head(15).to_string(index=False))


if __name__ == "__main__":
    main()

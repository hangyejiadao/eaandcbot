# -*- coding: utf-8 -*-
"""
final_scan.py — 最终候选逻辑扫描（趋势 + 波动过滤 + 移动止损/回撤入场）。

输出: reports/final_scan.csv, reports/final_scan.md
"""
import os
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


def sma(s, n): return s.rolling(n, min_periods=n).mean()
def ema(s, n): return s.ewm(span=n, adjust=False, min_periods=n).mean()


def atr(h, l, c, n=14):
    tr = pd.concat([h - l, (h - c.shift()).abs(), (l - c.shift()).abs()], axis=1).max(axis=1)
    return ema(tr, n)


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


def subperiod(d, periods):
    out = {}
    for name, (a, b) in periods.items():
        s = d[(d["time"] >= a) & (d["time"] <= b)]
        if len(s) < 60:
            out[name] = np.nan
            continue
        eq = s["eq"] / s["eq"].iloc[0]
        years = (s["time"].iloc[-1] - s["time"].iloc[0]).days / 365.25
        out[name] = eq.iloc[-1] ** (1 / years) - 1 if years > 0 else np.nan
    return out


def trailing_stop_pos(close, atr_, entry_mask, k):
    """entry_mask 为允许持仓的布尔序列；持仓后若 close < 持仓期最高收盘 - k*ATR 则离场。"""
    pos = np.zeros(len(close))
    hold = False
    runmax = np.nan
    for i in range(len(close)):
        if hold:
            runmax = max(runmax, close.iloc[i])
            if close.iloc[i] < runmax - k * atr_.iloc[i]:
                hold = False
                pos[i] = 0.0
                runmax = np.nan
            else:
                pos[i] = 1.0
        if not hold and entry_mask.iloc[i]:
            hold = True
            runmax = close.iloc[i]
            pos[i] = 1.0
    return pd.Series(pos, index=close.index)


def main():
    gold = load("XAUUSDm_D1.csv")
    c, h, l = gold["close"], gold["high"], gold["low"]
    ma50, ma200 = sma(c, 50), sma(c, 200)
    a14 = atr(h, l, c, 14)
    atr_pct = a14 / c

    trend = (ma50 > ma200)
    vol_ok = atr_pct < 0.02
    entry = trend & vol_ok

    periods = {"2015-2019": ("2015-01-01", "2019-12-31"), "2020-2022": ("2020-01-01", "2022-12-31"),
               "2023-2026": ("2023-01-01", "2026-12-31")}
    rows = []

    def run(name, pos):
        d = backtest(gold, pos)
        cagr, vol, sharpe, dd, final = stats(d)
        rows.append({"name": name, "cagr": cagr, "vol": vol, "sharpe": sharpe, "maxdd": dd, "final": final,
                     **subperiod(d, periods)})

    run("趋势+波动过滤", entry.astype(float))
    run("趋势+波动过滤 + 止损2ATR", trailing_stop_pos(c, a14, entry, 2.0))
    run("趋势+波动过滤 + 止损3ATR", trailing_stop_pos(c, a14, entry, 3.0))
    run("趋势+波动过滤 + 止损4ATR", trailing_stop_pos(c, a14, entry, 4.0))

    # 回撤入场: 趋势允许时，收盘价回到 MA20 上方才入场
    pull = trend & (c > sma(c, 20)) & vol_ok
    run("趋势+波动+价格>MA20", pull.astype(float))
    run("趋势+波动+价格>MA20 + 止损3ATR", trailing_stop_pos(c, a14, pull, 3.0))

    # 连续确认
    for n in (3, 5):
        conf = trend.rolling(n).sum() == n
        run(f"趋势确认{n}日 + 波动过滤", (conf & vol_ok).astype(float))

    # 波动阈值敏感性
    for th in (0.018, 0.02, 0.022, 0.025):
        run(f"趋势 + ATR%<{th:.1%}", (trend & (atr_pct < th)).astype(float))

    res = pd.DataFrame(rows)
    res.to_csv(os.path.join(REPORTS, "final_scan.csv"), index=False, encoding="utf-8-sig")

    lines = ["# 最终候选逻辑扫描\n"]
    lines.append("| 策略 | 年化 | 波动 | Sharpe | 最大回撤 | 期末 | 2015-19 | 2020-22 | 2023-26 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for _, r in res.iterrows():
        lines.append("| {n} | {c:.1%} | {v:.1%} | {s:.2f} | {d:.1%} | {f:.2f} | {a:.1%} | {b:.1%} | {c2:.1%} |".format(
            n=r["name"], c=r["cagr"], v=r["vol"], s=r["sharpe"], d=r["maxdd"], f=r["final"],
            a=r["2015-2019"], b=r["2020-2022"], c2=r["2023-2026"]))
    with open(os.path.join(REPORTS, "final_scan.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines))

    print(res.sort_values("sharpe", ascending=False).to_string(index=False))


if __name__ == "__main__":
    main()

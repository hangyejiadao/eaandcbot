# -*- coding: utf-8 -*-
"""
refine_scan.py — 在 MA50/200 趋势基准上做精细化改进扫描。

输出: reports/refine_scan.csv, reports/refine_scan.md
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


def main():
    gold = load("XAUUSDm_D1.csv")
    dxy = load("DXYm_D1.csv")[["time", "close"]].rename(columns={"close": "dxy"})
    df = gold.merge(dxy, on="time", how="left")
    df["dxy"] = df["dxy"].ffill()

    c = df["close"]
    ma50, ma200 = sma(c, 50), sma(c, 200)
    ma100 = sma(c, 100)
    a14 = atr(df["high"], df["low"], c, 14)
    atr_pct = a14 / c
    dxy_ma200 = sma(df["dxy"], 200)
    dxy_ma50 = sma(df["dxy"], 50)
    dxy_slope = dxy_ma50 / dxy_ma50.shift(20) - 1

    # ADX
    up, dn = df["high"].diff(), -df["low"].diff()
    plus = ema(pd.Series(np.where((up > dn) & (up > 0), up, 0.0), index=df.index), 14)
    minus = ema(pd.Series(np.where((dn > up) & (dn > 0), dn, 0.0), index=df.index), 14)
    tr = pd.concat([df["high"] - df["low"], (df["high"] - c.shift()).abs(), (df["low"] - c.shift()).abs()], axis=1).max(axis=1)
    atr_e = ema(tr, 14)
    pdi = 100 * plus / atr_e
    mdi = 100 * minus / atr_e
    dx = 100 * (pdi - mdi).abs() / (pdi + mdi).replace(0, np.nan)
    adx = ema(dx, 14)

    base = (ma50 > ma200).astype(float)
    periods = {"2015-2019": ("2015-01-01", "2019-12-31"), "2020-2022": ("2020-01-01", "2022-12-31"),
               "2023-2026": ("2023-01-01", "2026-12-31")}

    rows = []

    def run(name, pos):
        d = backtest(df, pos)
        cagr, vol, sharpe, dd, final = stats(d)
        rows.append({"name": name, "cagr": cagr, "vol": vol, "sharpe": sharpe, "maxdd": dd, "final": final,
                     **subperiod(d, periods)})

    run("基准 MA50/200 多头", base)
    run("买入持有", pd.Series(1.0, index=df.index))

    # 缓冲带
    for buf in (0.005, 0.01):
        pos = pd.Series(0.0, index=df.index)
        raw = np.where(ma50 > ma200 * (1 + buf), 1.0, np.where(ma50 < ma200 * (1 - buf), 0.0, np.nan))
        pos[:] = pd.Series(raw, index=df.index).ffill().fillna(0.0)
        run(f"MA50/200 缓冲{buf:.1%}", pos)

    # ADX 过滤
    for th in (15, 20, 25):
        run(f"MA50/200 + ADX>{th}", base * (adx > th))

    # 波动率过滤
    for th in (0.015, 0.02, 0.025):
        run(f"MA50/200 + ATR%<{th:.1%}", base * (atr_pct < th))

    # DXY 软/硬过滤
    run("MA50/200 + DXY软(强美元半仓)", base * np.where(df["dxy"] < dxy_ma200, 1.0, 0.5))
    run("MA50/200 + DXY硬", base * (df["dxy"] < dxy_ma200))
    run("MA50/200 + 美元趋势软", base * np.where(dxy_slope < 0, 1.0, 0.5))
    run("MA50/200 + 美元趋势硬", base * (dxy_slope < 0))

    # 趋势强度确认: 价格 > MA200 且 MA50 > MA200
    run("MA50/200 + 价格>MA200", base * (c > ma200))

    # ATR 仓位缩放（目标波动 10% 年化）
    target_vol = 0.10 / np.sqrt(252)
    daily_vol = atr_pct / np.sqrt(1)  # 近似
    size = (target_vol / (c.pct_change().rolling(20).std(ddof=0))).clip(upper=2.0)
    run("MA50/200 + 波动缩放", base * size)

    # 移动止损: 多头时若收盘 < 入场后最高价 - 3*ATR，则离场（简化：用通道）
    # 这里用一条长期均线作为止损线
    run("MA50/200 + 止损线MA100", np.where(base > 0, (c > ma100).astype(float), 0.0))

    res = pd.DataFrame(rows)
    res.to_csv(os.path.join(REPORTS, "refine_scan.csv"), index=False, encoding="utf-8-sig")

    lines = ["# 趋势系统精细化扫描\n"]
    lines.append("| 策略 | 年化 | 波动 | Sharpe | 最大回撤 | 期末 | 2015-19 | 2020-22 | 2023-26 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for _, r in res.iterrows():
        lines.append("| {n} | {c:.1%} | {v:.1%} | {s:.2f} | {d:.1%} | {f:.2f} | {a:.1%} | {b:.1%} | {c2:.1%} |".format(
            n=r["name"], c=r["cagr"], v=r["vol"], s=r["sharpe"], d=r["maxdd"], f=r["final"],
            a=r["2015-2019"], b=r["2020-2022"], c2=r["2023-2026"]))
    with open(os.path.join(REPORTS, "refine_scan.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines))

    print(res.sort_values("sharpe", ascending=False).to_string(index=False))


if __name__ == "__main__":
    main()

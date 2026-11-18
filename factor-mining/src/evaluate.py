"""黄金因子挖掘第一轮：因子计算 + 样本外评估 + 最简规则回测（分段感知版）。

数据处理：
- 每条系列剔除最后一根（可能未收盘）。
- D1 系列剔除周六 bar（该经纪商 D1 feed 含周六占位 bar，tick_volume 中位数仅为工作日的 ~0.5%，属伪影）。
- 按时间空洞分段（H4 间隔 >5 天、D1 间隔 >10 天视为断裂）：所有指标、收益、前向收益
  只在段内计算，持仓不跨段（段界强制平仓），杜绝跨空洞的失真。

对齐口径（杜绝未来函数）：
- 指标在 bar t 收盘时用 <=t 的数据算出因子值 value_t 与目标持仓 position_t。
- 因子统计：value_t 对前向收益 close_{t+h}/close_t - 1（段内）。
- 回测：position_t 在 t+1 根 bar 才产生收益（pos_held = position.shift(1)，段首强制为 0）；
  交易在收盘价发生，成本按该系列 spread 中位数（点）x point 换成价格，开/平各扣一半，翻仓扣全额。
样本划分：按 bar 序号前 60% 样本内、后 40% 样本外，结论只认样本外。
"""
import json
import os

import numpy as np
import pandas as pd
from scipy import stats

POINT = {"XAUUSD": 0.01, "EURUSD": 0.00001}
MAIN_HORIZON = {"H4": 12, "D1": 10}
HORIZONS = {"H4": [6, 12, 24], "D1": [5, 10, 20]}
GAP_DAYS = {"H4": 5, "D1": 10}
AUX_TOLERANCE = {"H4": pd.Timedelta(days=3), "D1": pd.Timedelta(days=10)}
AUX_ROC_N = {"H4": 72, "D1": 20}


# ---------- 数据准备 ----------
def load_series(path, period):
    df = pd.read_csv(path, parse_dates=["time"])
    df = df.iloc[:-1].reset_index(drop=True)  # 剔除最后一根（可能未收盘）
    n_sat = 0
    if period == "D1":
        sat = df["time"].dt.dayofweek == 5
        n_sat = int(sat.sum())
        df = df[~sat].reset_index(drop=True)
    gap = df["time"].diff() > pd.Timedelta(days=GAP_DAYS[period])
    df["seg"] = gap.cumsum()
    return df, n_sat


def segments_of(df):
    out = []
    for _, g in df.groupby("seg", sort=False):
        out.append((g.index[0], g.index[-1], str(g["time"].iloc[0].date()), str(g["time"].iloc[-1].date()), len(g)))
    return out


def per_segment(df, fn):
    parts = [fn(g) for _, g in df.groupby("seg", sort=False)]
    return pd.concat(parts).sort_index()


# ---------- 指标（段内调用） ----------
def rsi_wilder(close, n=14):
    delta = close.diff()
    gain = delta.clip(lower=0)
    loss = (-delta).clip(lower=0)
    avg_gain = gain.ewm(alpha=1 / n, adjust=False, min_periods=n).mean()
    avg_loss = loss.ewm(alpha=1 / n, adjust=False, min_periods=n).mean()
    rs = avg_gain / avg_loss.replace(0, np.nan)
    return 100 - 100 / (1 + rs)


def atr_wilder(df, n=14):
    prev_close = df["close"].shift(1)
    tr = pd.concat([
        df["high"] - df["low"],
        (df["high"] - prev_close).abs(),
        (df["low"] - prev_close).abs(),
    ], axis=1).max(axis=1)
    return tr.ewm(alpha=1 / n, adjust=False, min_periods=n).mean()


def trailing_percentile_seg(s, window=500):
    return s.rolling(window, min_periods=100).apply(
        lambda x: (x[:-1] < x[-1]).mean() if len(x) > 1 else np.nan, raw=True)


def donchian_state(df, n):
    hh = df["high"].shift(1).rolling(n).max()
    ll = df["low"].shift(1).rolling(n).min()
    close = df["close"].to_numpy()
    hhv, llv = hh.to_numpy(), ll.to_numpy()
    state = np.zeros(len(df))
    cur = 0
    for i in range(len(df)):
        if not np.isnan(hhv[i]) and close[i] > hhv[i]:
            cur = 1
        elif not np.isnan(llv[i]) and close[i] < llv[i]:
            cur = -1
        state[i] = cur
    return pd.Series(state, index=df.index)


# ---------- 因子构造 ----------
def build_factors(df, period, aux_roc=None):
    """aux_roc: 已对齐到 df 时间轴的 EURUSD 动量（美元因子取其相反数）。"""
    def seg_factors(g):
        close = g["close"]
        ma20 = close.rolling(20).mean()
        ma50 = close.rolling(50).mean()
        ma200 = close.rolling(200).mean()
        rsi = rsi_wilder(close)
        dev = close - ma200
        z = dev / dev.rolling(250).std()
        f = {}
        v = (close - ma50) / close
        f["ma50_state"] = pd.DataFrame({"value": v, "pos": np.sign(v)}, index=g.index)
        v = (close - ma200) / close
        f["ma200_trend"] = pd.DataFrame({"value": v, "pos": np.sign(v)}, index=g.index)
        score = ((ma20 > ma50).astype(int) + (ma50 > ma200).astype(int)
                 - (ma20 < ma50).astype(int) - (ma50 < ma200).astype(int))
        f["ma_align"] = pd.DataFrame(
            {"value": score.astype(float),
             "pos": np.where(score == 2, 1, np.where(score == -2, -1, 0))}, index=g.index)
        for n in ([24, 72, 168] if period == "H4" else [10, 20, 60]):
            roc = close / close.shift(n) - 1
            f[f"roc{n}"] = pd.DataFrame({"value": roc, "pos": np.sign(roc)}, index=g.index)
        for n in [20, 55]:
            st = donchian_state(g, n)
            f[f"donchian{n}"] = pd.DataFrame({"value": st, "pos": st}, index=g.index)
        f["rsi_mr"] = pd.DataFrame(
            {"value": (50 - rsi) / 50,
             "pos": np.where(rsi < 30, 1, np.where(rsi > 70, -1, 0))}, index=g.index)
        f["zscore_mr"] = pd.DataFrame(
            {"value": -z,
             "pos": np.where(z < -2, 1, np.where(z > 2, -1, 0))}, index=g.index)
        extra = pd.DataFrame({"ma200": ma200, "rsi": rsi, "z": z}, index=g.index)
        return f, extra

    factor_parts = {}
    extra_parts = []
    for _, g in df.groupby("seg", sort=False):
        f, extra = seg_factors(g)
        extra_parts.append(extra)
        for name, frame in f.items():
            factor_parts.setdefault(name, []).append(frame)
    factors = {name: pd.concat(parts).sort_index() for name, parts in factor_parts.items()}
    extra_all = pd.concat(extra_parts).sort_index()
    if aux_roc is not None:
        factors["usd_mom"] = pd.DataFrame(
            {"value": aux_roc, "pos": np.sign(aux_roc)}, index=df.index)
    return factors, extra_all


def build_aux_roc(aux_df, period):
    """EURUSD 动量（段内计算），返回 (time, roc) 表供 merge_asof 对齐。"""
    n = AUX_ROC_N[period]
    roc = per_segment(aux_df, lambda g: g["close"] / g["close"].shift(n) - 1)
    return pd.DataFrame({"time": aux_df["time"], "roc": roc.to_numpy()})


# ---------- 收益 ----------
def bar_returns(df):
    return per_segment(df, lambda g: g["close"].pct_change())


def forward_returns(df, h):
    return per_segment(df, lambda g: g["close"].shift(-h) / g["close"] - 1)


# ---------- 因子统计 ----------
def factor_stats(fac, df, horizons, mask):
    out = {}
    val, pos = fac["value"][mask], fac["pos"][mask]
    for h in horizons:
        f = forward_returns(df, h)[mask]
        d = pd.DataFrame({"v": val, "p": pos, "f": f}).dropna()
        if len(d) < 30:
            out[h] = None
            continue
        traded = d[d["p"] != 0]
        hit = float((np.sign(traded["p"]) == np.sign(traded["f"])).mean()) if len(traded) >= 10 else None
        ic = float(stats.spearmanr(d["v"], d["f"])[0]) if d["v"].nunique() >= 2 else None
        if d["v"].nunique() <= 3:
            g_pos = d.loc[d["v"] > 0, "f"].mean()
            g_neg = d.loc[d["v"] < 0, "f"].mean()
            spread = float(g_pos - g_neg) if pd.notna(g_pos) and pd.notna(g_neg) else None
        else:
            try:
                q = pd.qcut(d["v"], 5, labels=False, duplicates="drop")
                gm = d.groupby(q)["f"].mean()
                spread = float(gm.iloc[-1] - gm.iloc[0]) if len(gm) >= 2 else None
            except ValueError:
                spread = None
        out[h] = {"n": int(len(d)), "n_traded": int(len(traded)),
                  "hit": hit, "ic": ic, "group_spread": spread}
    return out


# ---------- 回测 ----------
def held_positions(position, df):
    held = position.shift(1).fillna(0).copy()
    seg_starts = df.groupby("seg", sort=False).head(1).index
    held.loc[seg_starts] = 0  # 持仓不跨段
    return held


def bar_pnl(position, df, spread_price):
    close = df["close"]
    held = held_positions(position, df)
    bret = bar_returns(df)
    turnover = held.diff().abs().fillna(held.abs())
    cost = (turnover * 0.5 * spread_price / close.shift(1).replace(0, np.nan)).fillna(0)
    pnl = (held * bret).fillna(0) - cost
    return pnl, held


def extract_trades(position, df, spread_price):
    """段内提取交易：段尾强制平仓（按段尾收盘价计价），开/平各扣半个点差（按入场价折算）。"""
    close = df["close"]
    trades = []
    for _, g in df.groupby("seg", sort=False):
        pos_arr = position.loc[g.index].fillna(0).to_numpy()
        px = close.loc[g.index].to_numpy()
        idxs = g.index.to_numpy()
        cur, entry_price, entry_i = 0, None, None
        for j in range(len(pos_arr)):
            p = int(pos_arr[j])
            if p != cur:
                if cur != 0:
                    trades.append({"entry_i": int(entry_i), "exit_i": int(idxs[j]),
                                   "ret": cur * (px[j] / entry_price - 1) - spread_price / entry_price})
                if p != 0:
                    entry_price, entry_i = px[j], idxs[j]
                cur = p
        if cur != 0:  # 段尾强制平仓
            j = len(pos_arr) - 1
            trades.append({"entry_i": int(entry_i), "exit_i": int(idxs[j]),
                           "ret": cur * (px[j] / entry_price - 1) - spread_price / entry_price})
    return trades


def backtest(position, df, spread_price, mask_idx):
    pnl, held = bar_pnl(position, df, spread_price)
    pnl_seg = pnl.iloc[mask_idx]
    equity = (1 + pnl_seg).cumprod()
    total = float(equity.iloc[-1] - 1) if len(equity) else 0.0
    t0, t1 = df["time"].iloc[mask_idx[0]], df["time"].iloc[mask_idx[-1]]
    years = max((t1 - t0).days / 365.25, 0.01)
    cagr = float((1 + total) ** (1 / years) - 1) if total > -1 else -1.0
    maxdd = float((equity / equity.cummax() - 1).min()) if len(equity) else 0.0
    trades = extract_trades(position, df, spread_price)
    seg_set = set(mask_idx.tolist())
    seg_trades = [t for t in trades if t["entry_i"] in seg_set]
    rets = np.array([t["ret"] for t in seg_trades]) if seg_trades else np.array([])
    if len(rets):
        wins, losses = rets[rets > 0], rets[rets <= 0]
        win_rate = float((rets > 0).mean())
        pf = float(wins.sum() / abs(losses.sum())) if losses.sum() != 0 else float("inf")
    else:
        win_rate, pf = None, None
    return {"total_return": total, "cagr": cagr, "max_dd": maxdd,
            "n_trades": int(len(rets)), "win_rate": win_rate, "profit_factor": pf,
            "exposure": float((held.iloc[mask_idx] != 0).mean())}


# ---------- 主流程 ----------
def run_series(period):
    df, n_sat = load_series(f"data/XAUUSD_{period}.csv", period)
    spread_price = float(df["spread"].median()) * POINT["XAUUSD"]

    aux_roc = None
    aux_note = None
    aux_path = f"data/EURUSD_{period}.csv"
    if os.path.exists(aux_path):
        aux_df, aux_sat = load_series(aux_path, period)
        aux_tab = build_aux_roc(aux_df, period)
        merged = pd.merge_asof(df[["time"]].copy(), aux_tab.sort_values("time"),
                                on="time", direction="backward",
                                tolerance=AUX_TOLERANCE[period])
        aux_roc = pd.Series((-merged["roc"]).to_numpy(), index=df.index)  # 美元走强 -> 黄金逆风
        aux_note = {"eurusd_bars": int(len(aux_df)), "eurusd_saturday_dropped": aux_sat,
                    "aligned_nonnull": int(aux_roc.notna().sum())}

    factors, extra = build_factors(df, period, aux_roc)
    n_bars = len(df)
    n_is = int(n_bars * 0.6)
    is_idx, oos_idx = np.arange(0, n_is), np.arange(n_is, n_bars)

    results = {"period": period, "n_bars": n_bars, "saturday_dropped": n_sat,
               "range": [str(df["time"].iloc[0]), str(df["time"].iloc[-1])],
               "segments": segments_of(df),
               "split_time": str(df["time"].iloc[n_is]),
               "median_spread_points": float(df["spread"].median()),
               "spread_price": spread_price, "aux": aux_note, "factors": {}}

    for name, fac in factors.items():
        entry = {}
        for seg_name, midx in [("IS", is_idx), ("OOS", oos_idx)]:
            mask = pd.Series(False, index=df.index)
            mask.iloc[midx] = True
            entry[f"stats_{seg_name}"] = factor_stats(fac, df, HORIZONS[period], mask)
            entry[f"bt_{seg_name}"] = backtest(fac["pos"], df, spread_price, midx)
        results["factors"][name] = entry

    bh_pos = pd.Series(1.0, index=df.index)
    results["buyhold"] = {s: backtest(bh_pos, df, spread_price, m)
                          for s, m in [("IS", is_idx), ("OOS", oos_idx)]}

    # 波动 regime 分组（OOS，趋势基线信号）
    atr = per_segment(df, lambda g: atr_wilder(g))
    atr_pct = per_segment(df.assign(_a=atr), lambda g: trailing_percentile_seg(g["_a"]))
    rv = per_segment(df, lambda g: g["close"].pct_change().rolling(20).std())
    rv_pct = per_segment(df.assign(_r=rv), lambda g: trailing_percentile_seg(g["_r"]))
    main_h = MAIN_HORIZON[period]
    fwd = forward_returns(df, main_h)
    trend_pos = factors["ma200_trend"]["pos"]
    regime = {}
    for label, pct in [("atr_pct", atr_pct), ("rv_pct", rv_pct)]:
        d = pd.DataFrame({"pct": pct, "p": trend_pos, "f": fwd}).iloc[oos_idx].dropna()
        d = d[d["p"] != 0]
        groups = {}
        for gname, lo, hi in [("low", 0, 1 / 3), ("mid", 1 / 3, 2 / 3), ("high", 2 / 3, 1.01)]:
            g = d[(d["pct"] >= lo) & (d["pct"] < hi)]
            if len(g) >= 10:
                groups[gname] = {"n": int(len(g)),
                                 "hit": float((np.sign(g["p"]) == np.sign(g["f"])).mean()),
                                 "mean_fwd_signed": float((np.sign(g["p"]) * g["f"]).mean())}
        regime[label] = groups
    results["regime_oos"] = regime

    # 过滤候选（OOS）：趋势基线 + 极值过滤
    base_pos = factors["ma200_trend"]["pos"]
    z, rsi = extra["z"], extra["rsi"]
    filt_z = base_pos.where(~(((base_pos == 1) & (z > 2)) | ((base_pos == -1) & (z < -2))), 0)
    filt_rsi = base_pos.where(~(((base_pos == 1) & (rsi > 70)) | ((base_pos == -1) & (rsi < 30))), 0)
    results["filters_oos"] = {
        "baseline": backtest(base_pos, df, spread_price, oos_idx),
        "zscore_filter": backtest(filt_z, df, spread_price, oos_idx),
        "rsi_filter": backtest(filt_rsi, df, spread_price, oos_idx),
    }

    # 年度分解（固定规则、无拟合：逐年收益看稳定性）
    years = df["time"].dt.year
    yearly = {}
    names = ["ma200_trend", "ma50_state", "ma_align",
             *[f"roc{n}" for n in ([24, 72, 168] if period == "H4" else [10, 20, 60])],
             "donchian20", "donchian55"]
    for name in names:
        pnl, _ = bar_pnl(factors[name]["pos"], df, spread_price)
        yearly[name] = {int(y): float((1 + g).prod() - 1) for y, g in pnl.groupby(years)}
    results["yearly"] = yearly
    return results


def main():
    all_results = {p: run_series(p) for p in ["H4", "D1"]}
    with open("output/round1-results.json", "w") as f:
        json.dump(all_results, f, ensure_ascii=False, indent=1, default=str)
    print("saved output/round1-results.json")


if __name__ == "__main__":
    main()

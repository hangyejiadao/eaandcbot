"""黄金因子挖掘第二轮：完整 19 年 D1 补齐 + 多空拆腿归因 + 新因子族挖掘 + 波动率门控与组合 + 隔夜 Swap 成本压力测试。"""
import json
import os
import numpy as np
import pandas as pd
def spearman_ic(a: pd.Series, b: pd.Series) -> float:
    return float(a.rank().corr(b.rank()))

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_DIR = os.path.join(BASE_DIR, "data")
LAB_DATA_DIR = os.path.join(os.path.dirname(BASE_DIR), "gold_factor_lab", "data")
OUT_DIR = os.path.join(BASE_DIR, "output")
os.makedirs(OUT_DIR, exist_ok=True)

POINT = {"XAUUSD": 0.01, "EURUSD": 0.00001}
BARS_PER_YEAR = {"H4": 252 * 6, "D1": 252}
HORIZONS = {"H4": [6, 12, 24, 48], "D1": [5, 10, 20, 40]}
MAIN_HORIZON = {"H4": 12, "D1": 10}
GAP_DAYS = {"H4": 5, "D1": 10}
AUX_TOLERANCE = {"H4": pd.Timedelta(days=3), "D1": pd.Timedelta(days=10)}


# ==================== 1. 数据补齐与加载 ====================
def build_complete_d1():
    """用同源连续 XAUUSD_H4 (2010-2026) 聚合补齐 XAUUSD_D1 的 12 年空洞，并补齐 EURUSD_D1。"""
    h4 = pd.read_csv(os.path.join(DATA_DIR, "XAUUSD_H4.csv"), parse_dates=["time"])
    d1 = pd.read_csv(os.path.join(DATA_DIR, "XAUUSD_D1.csv"), parse_dates=["time"])
    d1_clean = d1[d1["time"].dt.dayofweek != 5].reset_index(drop=True)

    h4["date"] = h4["time"].dt.floor("D")
    h4_d1 = h4.groupby("date", as_index=False).agg(
        open=("open", "first"),
        high=("high", "max"),
        low=("low", "min"),
        close=("close", "last"),
        tick_volume=("tick_volume", "sum"),
        spread=("spread", "median"),
        volume=("volume", "sum"),
    ).rename(columns={"date": "time"})
    h4_d1 = h4_d1[h4_d1["time"].dt.dayofweek != 5].reset_index(drop=True)

    overlap = pd.merge(h4_d1, d1_clean, on="time", suffixes=("_h4", "_d1"))
    exact_match = float(((overlap["close_h4"] - overlap["close_d1"]).abs() < 1e-4).mean())

    pre = d1_clean[d1_clean["time"] < h4_d1["time"].min()].copy()
    full_d1 = pd.concat([pre, h4_d1], ignore_index=True)
    full_d1["spread"] = full_d1["spread"].fillna(full_d1["spread"].median()).round().astype(int)
    full_d1.to_csv(os.path.join(DATA_DIR, "XAUUSD_D1_full.csv"), index=False)

    # EURUSD D1 补齐
    eh4 = pd.read_csv(os.path.join(DATA_DIR, "EURUSD_H4.csv"), parse_dates=["time"])
    ed1 = pd.read_csv(os.path.join(DATA_DIR, "EURUSD_D1.csv"), parse_dates=["time"])
    ed1_clean = ed1[ed1["time"].dt.dayofweek != 5].reset_index(drop=True)
    eh4["date"] = eh4["time"].dt.floor("D")
    eh4_d1 = eh4.groupby("date", as_index=False).agg(
        open=("open", "first"),
        high=("high", "max"),
        low=("low", "min"),
        close=("close", "last"),
        tick_volume=("tick_volume", "sum"),
        spread=("spread", "median"),
        volume=("volume", "sum"),
    ).rename(columns={"date": "time"})
    eh4_d1 = eh4_d1[eh4_d1["time"].dt.dayofweek != 5].reset_index(drop=True)
    epre = ed1_clean[ed1_clean["time"] < eh4_d1["time"].min()].copy()
    full_ed1 = pd.concat([epre, eh4_d1], ignore_index=True)
    full_ed1["spread"] = full_ed1["spread"].fillna(full_ed1["spread"].median()).round().astype(int)
    full_ed1.to_csv(os.path.join(DATA_DIR, "EURUSD_D1_full.csv"), index=False)

    return {
        "xauusd_d1_raw_bars": int(len(d1_clean)),
        "xauusd_d1_full_bars": int(len(full_d1) - 1),
        "overlap_bars": int(len(overlap)),
        "overlap_exact_match_ratio": exact_match,
        "max_gap_days": int(full_d1["time"].diff().max().days),
        "range": [str(full_d1["time"].iloc[0].date()), str(full_d1["time"].iloc[-2].date())],
    }


def load_series(path, period):
    df = pd.read_csv(path, parse_dates=["time"])
    df = df.iloc[:-1].reset_index(drop=True)  # 剔除最后一根（可能未收盘）
    if "tick_volume" not in df.columns and "volume" in df.columns:
        df["tick_volume"] = df["volume"]
    if period == "D1":
        df = df[df["time"].dt.dayofweek != 5].reset_index(drop=True)
    gap = df["time"].diff() > pd.Timedelta(days=GAP_DAYS[period])
    df["seg"] = gap.cumsum()
    return df


def per_segment(df, fn):
    parts = [fn(g) for _, g in df.groupby("seg", sort=False)]
    return pd.concat(parts).sort_index()


# ==================== 2. 指标与因子构造 ====================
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
    arr = s.to_numpy(dtype=float)
    out = np.full(len(arr), np.nan)
    for i in range(100, len(arr)):
        w = arr[max(0, i - window + 1):i + 1]
        valid = w[~np.isnan(w)]
        if len(valid) > 20 and not np.isnan(arr[i]):
            out[i] = np.mean(valid[:-1] < arr[i])
    return pd.Series(out, index=s.index)


def keltner_state(df, n_ema=20, n_atr=20, mult=1.5):
    """非对称 Keltner 通道状态：突破上轨 (+1.5 ATR) 做多、跌破中轨平多；跌破下轨 (-1.5 ATR) 做空、突破中轨平空。"""
    close = df["close"]
    ema_mid = close.ewm(span=n_ema, adjust=False, min_periods=n_ema).mean()
    atr_v = atr_wilder(df, n_atr)
    up = ema_mid + mult * atr_v
    dn = ema_mid - mult * atr_v
    c_arr = close.to_numpy()
    m_arr = ema_mid.to_numpy()
    u_arr, d_arr = up.to_numpy(), dn.to_numpy()
    state = np.zeros(len(df))
    cur = 0
    for i in range(len(df)):
        if np.isnan(u_arr[i]):
            continue
        if cur == 1 and c_arr[i] < m_arr[i]:
            cur = 0
        elif cur == -1 and c_arr[i] > m_arr[i]:
            cur = 0
        if c_arr[i] > u_arr[i]:
            cur = 1
        elif c_arr[i] < d_arr[i]:
            cur = -1
        state[i] = cur
    val = (close - ema_mid) / atr_v.replace(0, np.nan)
    return val, pd.Series(state, index=df.index)


def supertrend_state(df, n_atr=14, mult=3.0):
    """3 倍 ATR 跟踪止损状态（Supertrend / Chandelier 状态）。"""
    close = df["close"].to_numpy()
    high = df["high"].to_numpy()
    low = df["low"].to_numpy()
    atr_v = atr_wilder(df, n_atr).to_numpy()
    hl2 = 0.5 * (high + low)
    basic_ub = hl2 + mult * atr_v
    basic_lb = hl2 - mult * atr_v
    final_ub = np.copy(basic_ub)
    final_lb = np.copy(basic_lb)
    st = np.zeros(len(df))
    cur = 1
    for i in range(1, len(df)):
        if np.isnan(atr_v[i]) or np.isnan(final_ub[i - 1]):
            continue
        if basic_ub[i] < final_ub[i - 1] or close[i - 1] > final_ub[i - 1]:
            final_ub[i] = basic_ub[i]
        else:
            final_ub[i] = final_ub[i - 1]
        if basic_lb[i] > final_lb[i - 1] or close[i - 1] < final_lb[i - 1]:
            final_lb[i] = basic_lb[i]
        else:
            final_lb[i] = final_lb[i - 1]
        if cur == 1 and close[i] < final_lb[i]:
            cur = -1
        elif cur == -1 and close[i] > final_ub[i]:
            cur = 1
        st[i] = cur
    return pd.Series(st, index=df.index)


def build_round2_factors(df, period, eur_roc=None, dxy_roc=None):
    """构造第二轮全部因子与辅助序列（分段安全、无未来函数）。"""
    w_short, w_mid, w_long, w_vlong = (24, 72, 168, 336) if period == "H4" else (10, 20, 60, 120)
    slope_lag = 24 if period == "H4" else 10

    def seg_fn(g):
        close = g["close"]
        high = g["high"]
        low = g["low"]
        open_ = g["open"]
        vol = g["tick_volume"].astype(float)
        ret1 = close.pct_change()
        atr14 = atr_wilder(g, 14)
        atr_pct = atr14 / close
        rv20 = ret1.rolling(20, min_periods=15).std() * np.sqrt(BARS_PER_YEAR[period])

        ma20 = close.rolling(20).mean()
        ma50 = close.rolling(50).mean()
        ma100 = close.rolling(100).mean()
        ma200 = close.rolling(200).mean()

        f = {}

        # 1) 均线与趋势结构族
        v_ma200 = (close - ma200) / close
        f["ma200_trend"] = pd.DataFrame({"value": v_ma200, "pos": np.sign(v_ma200)}, index=g.index)

        v_50_200 = (ma50 - ma200) / ma200
        f["ma_cross_50_200"] = pd.DataFrame({"value": v_50_200, "pos": np.sign(v_50_200)}, index=g.index)

        score = ((ma20 > ma50).astype(int) + (ma50 > ma200).astype(int)
                 - (ma20 < ma50).astype(int) - (ma50 < ma200).astype(int))
        f["ma_align"] = pd.DataFrame(
            {"value": score.astype(float),
             "pos": np.where(score == 2, 1, np.where(score == -2, -1, 0))}, index=g.index)

        v_slope100 = ma100 / ma100.shift(slope_lag) - 1.0
        f["ma100_slope"] = pd.DataFrame({"value": v_slope100, "pos": np.sign(v_slope100)}, index=g.index)

        # 2) 纯动量族 (ROC)
        for label, n in [("roc_short", w_short), ("roc_mid", w_mid), ("roc_long", w_long), ("roc_vlong", w_vlong)]:
            roc = close / close.shift(n) - 1.0
            f[label] = pd.DataFrame({"value": roc, "pos": np.sign(roc)}, index=g.index)

        # 3) 风险调整动量族 (Information Ratio / Sharpe Momentum)
        for label, n in [("ir_mom_mid", w_mid), ("ir_mom_long", w_long), ("ir_mom_vlong", w_vlong)]:
            m = ret1.rolling(n).mean()
            s = ret1.rolling(n).std().replace(0, np.nan)
            ir = (m / s) * np.sqrt(n)
            # 当 |IR| > 0.25 时进场，过滤微弱噪音
            pos = np.where(ir > 0.25, 1, np.where(ir < -0.25, -1, 0))
            f[label] = pd.DataFrame({"value": ir, "pos": pos}, index=g.index)

        # 4) 路径效率动量族 (Kaufman Efficiency Ratio Signed Momentum)
        abs_diff = close.diff().abs()
        for label, n in [("er_mom_mid", w_mid), ("er_mom_long", w_long)]:
            net_chg = close - close.shift(n)
            path_len = abs_diff.rolling(n).sum().replace(0, np.nan)
            er_signed = (net_chg / path_len)
            # 效率比 >= 0.15 代表趋势路径清晰，否则视为震荡市空仓
            pos = np.where(er_signed >= 0.15, 1, np.where(er_signed <= -0.15, -1, 0))
            f[label] = pd.DataFrame({"value": er_signed, "pos": pos}, index=g.index)

        # 5) 通道突破与强势延续族
        k_val, k_pos = keltner_state(g, 20, 20, 1.5)
        f["keltner_break"] = pd.DataFrame({"value": k_val, "pos": k_pos}, index=g.index)

        st_pos = supertrend_state(g, 14, 3.0)
        f["supertrend_3atr"] = pd.DataFrame({"value": st_pos, "pos": st_pos}, index=g.index)

        # 近高点强势延续（第一轮发现极值为延续信号而非均值回归）
        hh_long = high.rolling(w_long).max()
        ll_long = low.rolling(w_long).min()
        range_pos = (close - ll_long) / (hh_long - ll_long).replace(0, np.nan) - 0.5
        pos_prox = np.where(range_pos > 0.30, 1, np.where(range_pos < -0.30, -1, 0))
        f["prox_extreme"] = pd.DataFrame({"value": range_pos, "pos": pos_prox}, index=g.index)

        # 6) K 线微观结构与量价共振族
        lower_sh = np.minimum(open_, close) - low
        upper_sh = high - np.maximum(open_, close)
        sh_imb = ((lower_sh - upper_sh) / atr14.replace(0, np.nan)).ewm(span=w_short, min_periods=w_short).mean()
        f["shadow_imb"] = pd.DataFrame({"value": sh_imb, "pos": np.sign(sh_imb)}, index=g.index)

        obv = (np.sign(close.diff()).fillna(0.0) * vol).cumsum()
        obv_ma = obv.rolling(w_mid).mean()
        obv_diff = (obv - obv_ma) / vol.rolling(w_mid).sum().replace(0, np.nan)
        f["obv_mom"] = pd.DataFrame({"value": obv_diff, "pos": np.sign(obv_diff)}, index=g.index)

        # 7) H4 专属：日内欧美主力盘动量 (Session Momentum)
        if period == "H4":
            hours = g["time"].dt.hour
            is_useu = hours.isin([12, 16, 20])
            useu_ret = ret1.where(is_useu, 0.0).rolling(90, min_periods=30).sum()
            asia_ret = ret1.where(~is_useu, 0.0).rolling(90, min_periods=30).sum()
            f["session_useu_mom"] = pd.DataFrame({"value": useu_ret, "pos": np.sign(useu_ret)}, index=g.index)
            sess_diff = useu_ret - asia_ret
            f["session_useu_vs_asia"] = pd.DataFrame({"value": sess_diff, "pos": np.sign(sess_diff)}, index=g.index)

        extra = pd.DataFrame({
            "atr14": atr14,
            "atr_pct": atr_pct,
            "atr_pct_rank": trailing_percentile_seg(atr_pct, 500),
            "rv20": rv20,
            "ma50": ma50,
            "ma200": ma200,
        }, index=g.index)
        return f, extra

    factor_parts = {}
    extra_parts = []
    for _, g in df.groupby("seg", sort=False):
        f, extra = seg_fn(g)
        extra_parts.append(extra)
        for name, frame in f.items():
            factor_parts.setdefault(name, []).append(frame)
    factors = {name: pd.concat(parts).sort_index() for name, parts in factor_parts.items()}
    extra_all = pd.concat(extra_parts).sort_index()

    # 8) 跨市场因子
    gold_roc = factors["roc_mid"]["value"]
    if eur_roc is not None:
        # usd_eur_mom: -EURUSD 动量反指（即 EURUSD 涨 -> 美元弱 -> 看多黄金）
        factors["usd_eur_mom"] = pd.DataFrame(
            {"value": -eur_roc, "pos": np.sign(-eur_roc)}, index=df.index)
        # 黄金相对美元超额动量（黄金自身动量且不逆美元强趋势）
        rs_eur = gold_roc - eur_roc
        factors["gold_usd_rs"] = pd.DataFrame(
            {"value": rs_eur, "pos": np.where((gold_roc > 0) & (-eur_roc > -0.015), 1,
                                             np.where((gold_roc < 0) & (-eur_roc < 0.015), -1, 0))},
            index=df.index)
    if dxy_roc is not None:
        factors["dxy_mom"] = pd.DataFrame(
            {"value": -dxy_roc, "pos": np.sign(-dxy_roc)}, index=df.index)

    return factors, extra_all


# ==================== 3. 统计与回测引擎（支持 LS / LO / SO 与隔夜 Swap） ====================
def bar_returns(df):
    return per_segment(df, lambda g: g["close"].pct_change())


def forward_returns(df, h):
    return per_segment(df, lambda g: g["close"].shift(-h) / g["close"] - 1.0)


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
        long_d = d[d["p"] > 0]
        short_d = d[d["p"] < 0]
        hit = float((np.sign(traded["p"]) == np.sign(traded["f"])).mean()) if len(traded) >= 10 else None
        hit_long = float((long_d["f"] > 0).mean()) if len(long_d) >= 10 else None
        hit_short = float((short_d["f"] < 0).mean()) if len(short_d) >= 10 else None
        ic = spearman_ic(d["v"], d["f"]) if d["v"].nunique() >= 2 else None
        out[h] = {
            "n": int(len(d)),
            "n_traded": int(len(traded)),
            "hit_ls": hit,
            "hit_long": hit_long,
            "hit_short": hit_short,
            "ic": ic,
            "mean_fwd_long": float(long_d["f"].mean()) if len(long_d) >= 10 else None,
            "mean_fwd_short": float((-short_d["f"]).mean()) if len(short_d) >= 10 else None,
        }
    return out


def held_positions(position, df):
    held = position.shift(1).fillna(0.0).copy()
    seg_starts = df.groupby("seg", sort=False).head(1).index
    held.loc[seg_starts] = 0.0
    return held


def bar_pnl(position, df, spread_price, period, annual_long_swap=0.0, annual_short_swap=0.0):
    """计算逐根 bar 净收益（含点差成本与可选的隔夜利息成本）。"""
    close = df["close"]
    held = held_positions(position, df)
    bret = bar_returns(df)
    turnover = held.diff().abs().fillna(held.abs())
    spread_cost = (turnover * 0.5 * spread_price / close.shift(1).replace(0, np.nan)).fillna(0.0)

    bpy = BARS_PER_YEAR[period]
    swap_cost = pd.Series(0.0, index=df.index)
    if annual_long_swap != 0.0:
        swap_cost += held.clip(lower=0.0) * (abs(annual_long_swap) / bpy)
    if annual_short_swap != 0.0:
        swap_cost += (-held.clip(upper=0.0)) * (abs(annual_short_swap) / bpy)

    pnl = (held * bret).fillna(0.0) - spread_cost - swap_cost
    return pnl, held


def extract_trades(position, df, spread_price):
    close = df["close"]
    trades = []
    for _, g in df.groupby("seg", sort=False):
        pos_arr = np.sign(position.loc[g.index].fillna(0.0).to_numpy())
        px = close.loc[g.index].to_numpy()
        idxs = g.index.to_numpy()
        cur, entry_price, entry_i = 0, None, None
        for j in range(len(pos_arr)):
            p = int(pos_arr[j])
            if p != cur:
                if cur != 0:
                    trades.append({
                        "entry_i": int(entry_i),
                        "exit_i": int(idxs[j]),
                        "ret": cur * (px[j] / entry_price - 1.0) - spread_price / entry_price,
                    })
                if p != 0:
                    entry_price, entry_i = px[j], idxs[j]
                cur = p
        if cur != 0:
            j = len(pos_arr) - 1
            trades.append({
                "entry_i": int(entry_i),
                "exit_i": int(idxs[j]),
                "ret": cur * (px[j] / entry_price - 1.0) - spread_price / entry_price,
            })
    return trades


def backtest(position, df, spread_price, mask_idx, period, annual_long_swap=0.0):
    pnl, held = bar_pnl(position, df, spread_price, period, annual_long_swap=annual_long_swap)
    pnl_seg = pnl.iloc[mask_idx]
    held_seg = held.iloc[mask_idx]
    equity = (1.0 + pnl_seg).cumprod()
    total = float(equity.iloc[-1] - 1.0) if len(equity) else 0.0
    t0, t1 = df["time"].iloc[mask_idx[0]], df["time"].iloc[mask_idx[-1]]
    years = max((t1 - t0).days / 365.25, 0.01)
    cagr = float((1.0 + total) ** (1.0 / years) - 1.0) if total > -1.0 else -1.0
    bpy = BARS_PER_YEAR[period]
    std = float(pnl_seg.std(ddof=0))
    ann_vol = float(std * np.sqrt(bpy))
    sharpe = float((pnl_seg.mean() / std) * np.sqrt(bpy)) if std > 1e-12 else 0.0
    maxdd = float((equity / equity.cummax() - 1.0).min()) if len(equity) else 0.0
    calmar = float(cagr / abs(maxdd)) if maxdd < -1e-6 else 0.0
    exposure = float((held_seg.abs() > 1e-6).mean())

    trades = extract_trades(position, df, spread_price)
    seg_set = set(mask_idx.tolist())
    seg_trades = [t for t in trades if t["entry_i"] in seg_set]
    rets = np.array([t["ret"] for t in seg_trades]) if seg_trades else np.array([])
    if len(rets):
        wins, losses = rets[rets > 0], rets[rets <= 0]
        win_rate = float((rets > 0).mean())
        pf = float(wins.sum() / abs(losses.sum())) if losses.sum() != 0 else 99.0
    else:
        win_rate, pf = None, None

    return {
        "total_return": round(total, 4),
        "cagr": round(cagr, 4),
        "ann_vol": round(ann_vol, 4),
        "sharpe": round(sharpe, 3),
        "max_dd": round(maxdd, 4),
        "calmar": round(calmar, 3),
        "n_trades": int(len(rets)),
        "win_rate": round(win_rate, 4) if win_rate is not None else None,
        "profit_factor": round(pf, 3) if pf is not None else None,
        "exposure": round(exposure, 4),
    }


# ==================== 4. 组合与波动率门控实验 ====================
def evaluate_combinations_and_gates(df, factors, extra, spread_price, is_idx, oos_idx, period):
    """系统评估：单因子 LO vs 波动率门控 (Vol Gate) vs 波动率目标缩放 (Vol Targeting) vs 多因子共振组合。"""
    atr_pct = extra["atr_pct"]
    atr_rank = extra["atr_pct_rank"]
    rv20 = extra["rv20"]

    # 波动率门控条件：
    # 1) 分位数门控（无量纲，适应 1000~3800 美元不同金价年代）：剔除滚动 500 根内 ATR% 最高的 15% 极端恐慌期
    gate_pct85 = (atr_rank < 0.85) | atr_rank.isna()
    # 2) 绝对水平门控（对标 GoldTrendVF）：D1 ATR% < 2.0%，H4 ATR% < 0.75%
    abs_th = 0.020 if period == "D1" else 0.0075
    gate_abs = (atr_pct < abs_th)

    # 3) 波动率目标缩放权重（目标年化波动率 12%，上限 1.0 倍名义敞口）
    vol_scale = (0.12 / rv20.replace(0, np.nan)).clip(upper=1.0).fillna(1.0)

    # 核心基础多头信号（Only-Long）
    p_ma50_200 = factors["ma_cross_50_200"]["pos"].clip(lower=0)
    p_roc_long = factors["roc_long"]["pos"].clip(lower=0)
    p_ir_long = factors["ir_mom_long"]["pos"].clip(lower=0)
    p_ir_vlong = factors["ir_mom_vlong"]["pos"].clip(lower=0)
    p_er_long = factors["er_mom_long"]["pos"].clip(lower=0)
    p_keltner = factors["keltner_break"]["pos"].clip(lower=0)
    p_supertrend = factors["supertrend_3atr"]["pos"].clip(lower=0)

    # 复合投票分数（0 ~ 4 分，>=2 分做多）
    vote_score = p_ma50_200 + p_ir_long + p_er_long + p_supertrend
    p_vote_2of4 = (vote_score >= 2).astype(float)
    p_vote_3of4 = (vote_score >= 3).astype(float)

    strategies = {
        "bh_long": pd.Series(1.0, index=df.index),
        "ma200_lo": factors["ma200_trend"]["pos"].clip(lower=0),
        "ma50_200_lo": p_ma50_200,
        "roc_long_lo": p_roc_long,
        "ir_mom_long_lo": p_ir_long,
        "er_mom_long_lo": p_er_long,
        "keltner_lo": p_keltner,
        "supertrend_lo": p_supertrend,
        # 叠加分位数波动率门控 (ATR% 500bar rank < 85%)
        "ma50_200_lo + gate_pct85": p_ma50_200.where(gate_pct85, 0.0),
        "roc_long_lo + gate_pct85": p_roc_long.where(gate_pct85, 0.0),
        "ir_mom_long_lo + gate_pct85": p_ir_long.where(gate_pct85, 0.0),
        "er_mom_long_lo + gate_pct85": p_er_long.where(gate_pct85, 0.0),
        # 叠加绝对阈值波动率门控 (D1<2.0%, H4<0.75%)
        "ma50_200_lo + gate_abs": p_ma50_200.where(gate_abs, 0.0),
        "roc_long_lo + gate_abs": p_roc_long.where(gate_abs, 0.0),
        "ir_mom_long_lo + gate_abs": p_ir_long.where(gate_abs, 0.0),
        "ir_mom_vlong_lo": p_ir_vlong,
        "ir_mom_vlong_lo + gate_pct85": p_ir_vlong.where(gate_pct85, 0.0),
        "ir_mom_vlong_lo + gate_abs": p_ir_vlong.where(gate_abs, 0.0),
        # 叠加目标波动率缩放 (VolTarget 12%)
        "roc_long_lo + vol_target": p_roc_long * vol_scale,
        "ir_mom_long_lo + vol_target": p_ir_long * vol_scale,
        # 多因子复合共振 + 波动率门控
        "combo_vote_2of4_lo": p_vote_2of4,
        "combo_vote_2of4_lo + gate_pct85": p_vote_2of4.where(gate_pct85, 0.0),
        "combo_vote_2of4_lo + gate_abs": p_vote_2of4.where(gate_abs, 0.0),
        "combo_vote_3of4_lo + gate_pct85": p_vote_3of4.where(gate_pct85, 0.0),
    }

    if period == "H4" and "session_useu_mom" in factors:
        p_sess = factors["session_useu_mom"]["pos"].clip(lower=0)
        strategies["session_useu_lo"] = p_sess
        strategies["session_useu_lo + gate_pct85"] = p_sess.where(gate_pct85, 0.0)
        # H4 欧美盘动量 + 长期风险调整动量共振
        p_sess_ir = ((p_sess > 0) & (p_ir_long > 0)).astype(float)
        strategies["combo_useu_ir_lo + gate_pct85"] = p_sess_ir.where(gate_pct85, 0.0)

    out = {}
    for name, pos in strategies.items():
        out[name] = {
            "IS": backtest(pos, df, spread_price, is_idx, period, annual_long_swap=0.0),
            "OOS": backtest(pos, df, spread_price, oos_idx, period, annual_long_swap=0.0),
            "OOS_2x_spread": backtest(pos, df, spread_price * 2.0, oos_idx, period, annual_long_swap=0.0),
            "OOS_with_swap_2.5pct": backtest(pos, df, spread_price, oos_idx, period, annual_long_swap=0.025),
            "IS_with_swap_2.5pct": backtest(pos, df, spread_price, is_idx, period, annual_long_swap=0.025),
        }

        # 年度分解（看 Walk-Forward 逐年稳健性）
        pnl, _ = bar_pnl(pos, df, spread_price, period, annual_long_swap=0.0)
        years = df["time"].dt.year
        out[name]["yearly"] = {int(y): round(float((1.0 + g).prod() - 1.0), 4) for y, g in pnl.groupby(years)}

    return out


# ==================== 5. 主流程运行 ====================
def load_aux_roc(df, period, aux_csv_path, n_roc):
    if not os.path.exists(aux_csv_path):
        return None
    aux_df = load_series(aux_csv_path, period)
    roc = per_segment(aux_df, lambda g: g["close"] / g["close"].shift(n_roc) - 1.0)
    aux_tab = pd.DataFrame({"time": aux_df["time"], "roc": roc.to_numpy()}).sort_values("time")
    merged = pd.merge_asof(
        df[["time"]].copy(), aux_tab, on="time", direction="backward", tolerance=AUX_TOLERANCE[period]
    )
    return pd.Series(merged["roc"].to_numpy(), index=df.index)


def run_period(period):
    gold_path = os.path.join(DATA_DIR, "XAUUSD_H4.csv" if period == "H4" else "XAUUSD_D1_full.csv")
    df = load_series(gold_path, period)
    spread_price = float(df["spread"].median()) * POINT["XAUUSD"]

    n_roc_aux = 72 if period == "H4" else 20
    eur_path = os.path.join(DATA_DIR, "EURUSD_H4.csv" if period == "H4" else "EURUSD_D1_full.csv")
    dxy_path = os.path.join(LAB_DATA_DIR, f"DXYm_{period}.csv")

    eur_roc = load_aux_roc(df, period, eur_path, n_roc_aux)
    dxy_roc = load_aux_roc(df, period, dxy_path, n_roc_aux)

    factors, extra = build_round2_factors(df, period, eur_roc=eur_roc, dxy_roc=dxy_roc)

    n_bars = len(df)
    n_is = int(n_bars * 0.6)
    is_idx = np.arange(0, n_is)
    oos_idx = np.arange(n_is, n_bars)

    res = {
        "period": period,
        "n_bars": n_bars,
        "range": [str(df["time"].iloc[0]), str(df["time"].iloc[-1])],
        "split_time": str(df["time"].iloc[n_is]),
        "is_bars": int(len(is_idx)),
        "oos_bars": int(len(oos_idx)),
        "median_spread_points": float(df["spread"].median()),
        "spread_price": spread_price,
        "factors": {},
    }

    # 单因子评估（同时报告 LS / LO / SO 三条腿）
    for name, fac in factors.items():
        pos_ls = fac["pos"]
        pos_lo = pos_ls.clip(lower=0)
        pos_so = pos_ls.clip(upper=0)
        entry = {}
        for seg_name, midx in [("IS", is_idx), ("OOS", oos_idx)]:
            mask = pd.Series(False, index=df.index)
            mask.iloc[midx] = True
            entry[f"stats_{seg_name}"] = factor_stats(fac, df, HORIZONS[period], mask)
            entry[f"bt_LS_{seg_name}"] = backtest(pos_ls, df, spread_price, midx, period)
            entry[f"bt_LO_{seg_name}"] = backtest(pos_lo, df, spread_price, midx, period)
            entry[f"bt_SO_{seg_name}"] = backtest(pos_so, df, spread_price, midx, period)
        res["factors"][name] = entry

    # 核心因子相关性矩阵（OOS 因子值 Spearman 相关）
    core_names = [k for k in ["ma200_trend", "ma_cross_50_200", "roc_long", "ir_mom_long",
                              "er_mom_long", "keltner_break", "supertrend_3atr", "prox_extreme",
                              "shadow_imb", "obv_mom", "session_useu_mom"] if k in factors]
    val_df = pd.DataFrame({k: factors[k]["value"].iloc[oos_idx] for k in core_names}).dropna()
    corr_mat = val_df.rank().corr().round(3).to_dict()
    res["oos_factor_corr"] = corr_mat

    # 组合、门控与成本压力测试
    res["combinations"] = evaluate_combinations_and_gates(
        df, factors, extra, spread_price, is_idx, oos_idx, period
    )
    return res


def run_cross_broker():
    out = {}
    for period, fname in [("D1", "XAUUSDm_D1.csv"), ("H4", "XAUUSDm_H4.csv")]:
        path = os.path.join(LAB_DATA_DIR, fname)
        if not os.path.exists(path):
            continue
        df = load_series(path, period)
        spread_price = float(df["spread"].median()) * POINT["XAUUSD"]
        factors, extra = build_round2_factors(df, period)
        n = len(df)
        n_is = int(n * 0.6)
        is_idx, oos_idx = np.arange(0, n_is), np.arange(n_is, n)
        combos = evaluate_combinations_and_gates(df, factors, extra, spread_price, is_idx, oos_idx, period)
        out[f"XAUUSDm_{period}"] = {
            "n_bars": n,
            "range": [str(df["time"].iloc[0]), str(df["time"].iloc[-1])],
            "split_time": str(df["time"].iloc[n_is]),
            "combinations": combos,
        }
    return out


def main():
    d1_info = build_complete_d1()
    print("D1 rebuild info:", d1_info)
    results = {"d1_rebuild_info": d1_info}
    for p in ["H4", "D1"]:
        print(f"Running Round 2 evaluation for {p} ...")
        results[p] = run_period(p)
    print("Running cross-broker validation ...")
    results["cross_broker"] = run_cross_broker()

    out_json = os.path.join(OUT_DIR, "round2-results.json")
    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(results, f, ensure_ascii=False, indent=2, default=str)
    print("Saved:", out_json)

if __name__ == "__main__":
    main()

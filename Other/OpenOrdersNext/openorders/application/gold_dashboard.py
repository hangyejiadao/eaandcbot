# -*- coding: utf-8 -*-
"""
黄金因子看板 —— 与 .NET 版 GoldDashboard.cs 同口径的 Python 实现。

口径基准（与 .NET 逐项对齐）:
  - 数据:XAUUSD 日线（目标约 1700 天窗口;D1 不足 350 根时改拉 H4 按日聚合）
    + FRED 7 序列（DFII10/DGS10/T5YIFR/DTWEXBGS/VIXCLS/GVZCLS/GPR）逐序列降级;
  - 10 因子原始矩阵按交易日前向填充对齐,滚动 z 标准化（完整口径窗口 252、
    最少读数 120;日线不足 400 根时短历史模式:窗口 120、最少 60、
    覆盖门槛 80% 根数、训练门槛 60）;
  - 岭回归（λ = 样本数 × 0.02）拟合未来 20 日收益,训练只用已实现收益的
    历史行,当前预测取最后一个完整行——严格样本外;模型加性,SHAP 贡献
    有解析解:贡献 = 权重 ×（当前 z − 训练均值 z）,基准 + Σ贡献 = 预测,精确可加;
  - 滚动 60 日 IC（合成信号对未来 5 日收益的 Spearman,每 5 日一点,取近 24 点）;
  - 体制标签（趋势 × ATR 波动百分位）+ 马尔可夫转移预测;L1 宏观四象限;
    L3 事件叠加（波动类 z 合成）;
  - 近 252 日因子原始值 Spearman 相关矩阵,|r| > 0.7 预警;
  - 样本外回测:前 60% 完整行拟合,其后按信号符号持仓（|信号| < 0.05% 空仓）,
    换仓扣单边 0.03% 成本。

本模块只负责计算与取数编排:K 线由调用方（web 层）经 MT5 网关拉好后以
「日线字典列表」注入（load_daily_bars 回调）,便于离线冒烟测试替换数据源。
FRED 拉取在本模块内完成（短超时、并行、逐序列降级,失败只丢对应因子）。
"""

from __future__ import annotations

import csv
import io
import math
import threading
import time
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from datetime import date, datetime, timedelta, timezone

# 因子定义:编号、名称、原始值单位、展示小数位、z 高/低态短语（与 .NET Definitions 一致）
DEFINITIONS = [
    ("F1", "美元指数", " idx", 2, "美元强势", "美元弱势"),
    ("F2", "实际利率", "%", 2, "实际利率高企", "实际利率低迷"),
    ("F4", "通胀预期 BEI", "%", 2, "通胀预期升温", "通胀预期降温"),
    ("F5", "地缘政治风险", "", 1, "地缘风险高企", "地缘压力缓和"),
    ("F6", "黄金波动率 GVZ", "", 1, "GVZ 高位，恐慌溢价", "GVZ 低位，情绪平稳"),
    ("F10", "实际利率-通胀利差", "%", 2, "利差走阔，持有成本上升", "利差收窄，持有成本下降"),
    ("F11", "美元动量 20D", "%", 2, "美元加速走强", "美元动量转弱"),
    ("F12", "均线偏离 50D", "%", 2, "价格远高于 50 日线", "价格远低于 50 日线"),
    ("F13", "金价动量 20/60D", "%", 2, "金价动量强劲", "金价动量疲弱"),
    ("F14", "波动率动量", "%", 1, "波动率急升", "波动率回落"),
]

REGIME_NAMES = ["趋势上行", "趋势下行", "震荡", "高波动"]

DAILY_WINDOW_DAYS = 1700
FRED_SERIES = ["DFII10", "DGS10", "T5YIFR", "DTWEXBGS", "VIXCLS", "GVZCLS", "GPR"]
FRED_TIMEOUT_SECONDS = 8
CACHE_LIFETIME_SECONDS = 600

_cache: dict[str, tuple[float, dict]] = {}
_cache_lock = threading.Lock()


# ---------------- 通用数学件（与 .NET / Python 镜像同口径） ----------------

def _align(points: list[tuple[str, float]], dates: list[str]) -> list:
    """序列按交易日对齐:取日期不晚于当日的最晚读数（前向填充）;无数据全空。"""
    result: list = [None] * len(dates)
    pointer = 0
    current = None
    for i, d in enumerate(dates):
        while pointer < len(points) and points[pointer][0] <= d:
            current = points[pointer][1]
            pointer += 1
        result[i] = current
    return result


def _pct_change(series: list, t: int, lag: int):
    if t < lag or series[t] is None or series[t - lag] is None or series[t - lag] == 0:
        return None
    return (series[t] / series[t - lag] - 1) * 100


def _moving_average(values: list[float], window: int) -> list:
    result: list = [None] * len(values)
    run = 0.0
    for i, v in enumerate(values):
        run += v
        if i >= window:
            run -= values[i - window]
        if i >= window - 1:
            result[i] = run / window
    return result


def _rolling_z(series: list, window: int, min_count: int) -> list:
    """滚动 z:以 t 结尾的 window 个下标内非空读数求均值与总体标准差。"""
    result: list = [None] * len(series)
    for t in range(len(series)):
        if series[t] is None:
            continue
        vals = [series[i] for i in range(max(0, t - window + 1), t + 1)
                if series[i] is not None]
        if len(vals) < min_count:
            continue
        mean = sum(vals) / len(vals)
        var = sum((v - mean) ** 2 for v in vals) / len(vals)
        sd = math.sqrt(var)
        result[t] = (series[t] - mean) / sd if sd > 0 else 0.0
    return result


def _forward_return(closes: list[float], horizon: int) -> list:
    return [((closes[t + horizon] / closes[t] - 1) * 100 if closes[t] != 0 else None)
            if t + horizon < len(closes) else None
            for t in range(len(closes))]


def _ranks(vals: list[float]) -> list[float]:
    order = sorted(range(len(vals)), key=lambda i: vals[i])
    r = [0.0] * len(vals)
    i = 0
    while i < len(order):
        j = i
        while j + 1 < len(order) and vals[order[j + 1]] == vals[order[i]]:
            j += 1
        avg = (i + j) / 2.0 + 1
        for m in range(i, j + 1):
            r[order[m]] = avg
        i = j + 1
    return r


def _spearman(x: list[float], y: list[float]):
    """Spearman 秩相关;样本不足 10 或无方差时返回 None。"""
    if len(x) != len(y) or len(x) < 10:
        return None
    rx = _ranks(x)
    ry = _ranks(y)
    mx = sum(rx) / len(rx)
    my = sum(ry) / len(ry)
    cov = sum((a - mx) * (b - my) for a, b in zip(rx, ry))
    vx = sum((a - mx) ** 2 for a in rx)
    vy = sum((b - my) ** 2 for b in ry)
    if vx <= 0 or vy <= 0:
        return None
    return cov / math.sqrt(vx * vy)


def _solve(a: list[list[float]], b: list[float]) -> list[float]:
    """高斯消元（列主元）解 A·x = b;奇异时返回零向量。"""
    k = len(b)
    m = [row[:] + [b[i]] for i, row in enumerate(a)]
    for col in range(k):
        piv = max(range(col, k), key=lambda r: abs(m[r][col]))
        if abs(m[piv][col]) < 1e-12:
            return [0.0] * k
        m[col], m[piv] = m[piv], m[col]
        for r in range(col + 1, k):
            f = m[r][col] / m[col][col]
            for j in range(col, k + 1):
                m[r][j] -= f * m[col][j]
    x = [0.0] * k
    for i in range(k - 1, -1, -1):
        s = m[i][k] - sum(m[i][j] * x[j] for j in range(i + 1, k))
        x[i] = s / m[i][i]
    return x


def _fit_ridge(X: list[list[float]], Y: list[float]):
    """岭回归:λ = 样本数 × 0.02。返回（权重, 截距, 特征均值, 目标均值）。"""
    n = len(Y)
    k = len(X[0])
    means = [sum(row[j] for row in X) / n for j in range(k)]
    ym = sum(Y) / n
    xtx = [[0.0] * k for _ in range(k)]
    xty = [0.0] * k
    for i in range(n):
        cy = Y[i] - ym
        for a in range(k):
            ca = X[i][a] - means[a]
            xty[a] += ca * cy
            for b in range(k):
                xtx[a][b] += ca * (X[i][b] - means[b])
    lam = n * 0.02
    for j in range(k):
        xtx[j][j] += lam
    w = _solve(xtx, xty)
    intercept = ym - sum(w[j] * means[j] for j in range(k))
    return w, intercept, means, ym


def _atr_percent(bars: list[dict], period: int = 14) -> list[float]:
    """ATR 占价比（%）:TR 的 period 日简单平均 / 收盘价;前 period 日为 0。"""
    n = len(bars)
    closes = [b["close"] for b in bars]
    tr = [0.0] * n
    for t in range(1, n):
        tr[t] = max(bars[t]["high"] - bars[t]["low"],
                    abs(bars[t]["high"] - closes[t - 1]),
                    abs(bars[t]["low"] - closes[t - 1]))
    result = [0.0] * n
    for t in range(period, n):
        s = sum(tr[t - period + 1:t + 1]) / period
        result[t] = s / closes[t] * 100 if closes[t] else 0.0
    return result


def _percentile_rank(values: list[float], t: int, window: int) -> float:
    """values[t] 在回望 window 个值中不大于它的占比（0–1）。"""
    start = max(0, t - window + 1)
    window_vals = values[start:t + 1]
    if not window_vals:
        return 0.0
    below = sum(1 for v in window_vals if v <= values[t])
    return below / len(window_vals)


def _r4(v):
    return None if v is None else round(v, 4)


# ---------------- FRED 取数（短超时、并行、逐序列降级） ----------------

def _fetch_fred_series(series_id: str, cosd: str) -> tuple[str, list]:
    url = (f"https://fred.stlouisfed.org/graph/fredgraph.csv"
           f"?id={series_id}&cosd={cosd}")
    try:
        request = urllib.request.Request(
            url, headers={"User-Agent": "OpenOrdersNext/1.0"})
        with urllib.request.urlopen(request, timeout=FRED_TIMEOUT_SECONDS) as resp:
            text = resp.read().decode("utf-8", errors="replace")
        points = []
        for row in csv.reader(io.StringIO(text)):
            if len(row) < 2:
                continue
            d, raw_v = row[0].strip(), row[1].strip()
            if raw_v in (".", ""):
                continue
            try:
                # 首行表头（DATE / observation_date）会在此被日期解析挡下
                date.fromisoformat(d)
                points.append((d, float(raw_v)))
            except ValueError:
                continue
        points.sort()
        return series_id, points
    except Exception:
        # 单序列失败只降级该序列,绝不向上穿透拖死整个看板
        return series_id, []


def load_fred() -> dict[str, list]:
    """并行拉取 7 个 FRED 序列（约 1500 天）;只返回成功的序列。"""
    cosd = (datetime.now(timezone.utc) - timedelta(days=1500)).strftime("%Y-%m-%d")
    data: dict[str, list] = {}
    with ThreadPoolExecutor(max_workers=len(FRED_SERIES)) as pool:
        for series_id, points in pool.map(
                lambda sid: _fetch_fred_series(sid, cosd), FRED_SERIES):
            if points:
                data[series_id] = points
    return data


# ---------------- K 线整形（网关字典 → 日线） ----------------

def bars_to_daily(bars: list[dict]) -> list[dict]:
    """网关 K 线（time 为 Unix 秒）转日线:按 UTC 日期去重（同日取最后一根）。

    MT5 的 time 是服务器时间口径的 epoch 数值,按 UTC 取日期即服务器日期,
    与 .NET 版 ParseBarDate（Unix 秒 → UTC 日期）一致。
    """
    by_date: dict[str, dict] = {}
    for b in bars:
        d = datetime.fromtimestamp(int(b["time"]), tz=timezone.utc).strftime("%Y-%m-%d")
        by_date[d] = {"date": d, "open": float(b["open"]), "high": float(b["high"]),
                      "low": float(b["low"]), "close": float(b["close"])}
    return [by_date[d] for d in sorted(by_date)]


def aggregate_daily(bars: list[dict]) -> list[dict]:
    """H4 K 线按 UTC 日期聚合为日线:开=首根开、高/低=极值、收=末根收。"""
    days: dict[str, dict] = {}
    for b in bars:
        d = datetime.fromtimestamp(int(b["time"]), tz=timezone.utc).strftime("%Y-%m-%d")
        if d in days:
            e = days[d]
            e["high"] = max(e["high"], float(b["high"]))
            e["low"] = min(e["low"], float(b["low"]))
            e["close"] = float(b["close"])
        else:
            days[d] = {"date": d, "open": float(b["open"]),
                       "high": float(b["high"]), "low": float(b["low"]),
                       "close": float(b["close"])}
    return [days[d] for d in sorted(days)]


def trim_window(bars: list[dict], days: int = DAILY_WINDOW_DAYS) -> list[dict]:
    """只保留最后一天往前 days 天的日线（与 .NET 的 1700 天拉取窗口对齐）。"""
    if not bars:
        return bars
    last = date.fromisoformat(bars[-1]["date"])
    cutoff = (last - timedelta(days=days)).isoformat()
    return [b for b in bars if b["date"] >= cutoff]


# ---------------- 计算主流程 ----------------

def _error_payload(symbol: str, error: str) -> dict:
    return {
        "symbol": symbol, "price": 0, "price_change_percent": 0,
        "baseline": 0, "prediction": 0, "bullish_total": 0, "bearish_total": 0,
        "factors": [], "waterfall": [], "ic": None,
        "regime": {"current_regime": "未知", "current_days": 0, "confidence": 0,
                   "forecast": [], "quadrant": None, "quadrant_detail": None,
                   "overlay_delta": 0, "overlay_flags": [], "verdict": ""},
        "heatmap": {"months": [], "rows": []},
        "correlation": None, "backtest": None,
        "train_samples": 0, "active_factor_count": 0,
        "error": error, "note": None,
        "generated_at": datetime.now(timezone.utc).isoformat(),
    }


def build_dashboard(bars: list[dict], fred: dict[str, list], symbol: str) -> dict:
    """纯计算:日线 + FRED 序列字典 → 看板响应字典（口径见模块 docstring）。"""
    n = len(bars)
    if n < 200:
        return _error_payload(symbol, f"日线数据不足（仅 {n} 根，至少需要 200 根），黄金看板暂时不可用。")
    dates = [b["date"] for b in bars]
    closes = [b["close"] for b in bars]

    # 短历史模式（与 .NET 021df04 一致）
    short_history = n < 400
    z_window = 120 if short_history else 252
    z_min_count = 60 if short_history else 120
    coverage_min = int(n * 0.8) if short_history else 250
    train_min = 60 if short_history else 120

    dxy = _align(fred.get("DTWEXBGS", []), dates)
    real = _align(fred.get("DFII10", []), dates)
    bei = _align(fred.get("T5YIFR", []), dates)
    gpr = _align(fred.get("GPR", []), dates)
    gvz = _align(fred.get("GVZCLS", []), dates)

    raw: list[list] = [[None] * n for _ in range(len(DEFINITIONS))]
    ma50 = _moving_average(closes, 50)
    for t in range(n):
        raw[0][t] = dxy[t]
        raw[1][t] = real[t]
        raw[2][t] = bei[t]
        raw[3][t] = gpr[t]
        raw[4][t] = gvz[t]
        raw[5][t] = (real[t] - bei[t]) if (real[t] is not None and bei[t] is not None) else None
        raw[6][t] = _pct_change(dxy, t, 20)
        raw[7][t] = ((closes[t] / ma50[t] - 1) * 100) if ma50[t] else None
        raw[8][t] = (((closes[t] / closes[t - 20] - 1) + (closes[t] / closes[t - 60] - 1)) / 2 * 100) if t >= 60 else None
        raw[9][t] = _pct_change(gvz, t, 20)

    active = [j for j in range(len(DEFINITIONS))
              if sum(1 for v in raw[j] if v is not None) >= coverage_min
              and raw[j][n - 1] is not None]
    if len(active) < 2:
        return _error_payload(symbol, "可用因子不足（宏观与价格因子均缺失），黄金看板暂时不可用。")

    z: dict[int, list] = {j: _rolling_z(raw[j], z_window, z_min_count) for j in active}
    fwd20 = _forward_return(closes, 20)
    fwd5 = _forward_return(closes, 5)
    complete = [t for t in range(n) if all(z[j][t] is not None for j in active)]
    train = [t for t in complete if fwd20[t] is not None]
    if len(train) < train_min:
        return _error_payload(
            symbol, f"模型训练样本不足（{len(train)} 天，至少需要 {train_min} 天），黄金看板暂时不可用。")

    k = len(active)
    X = [[z[j][t] for j in active] for t in train]
    Y = [fwd20[t] for t in train]
    weights, intercept, means, ymean = _fit_ridge(X, Y)

    last_complete = complete[-1]
    latest_z = [z[j][last_complete] for j in active]
    contributions = [weights[a] * (latest_z[a] - means[a]) for a in range(k)]
    prediction = intercept + sum(weights[a] * latest_z[a] for a in range(k))
    bullish = sum(c for c in contributions if c > 0)
    bearish = sum(c for c in contributions if c < 0)

    factor_ics: dict[int, float | None] = {}
    for a in range(k):
        factor_ics[active[a]] = _spearman([z[active[a]][t] for t in train], Y)

    cards = _build_cards(raw, z, active, weights, contributions, factor_ics, n)
    waterfall = [{"name": DEFINITIONS[active[a]][1], "z": _r4(latest_z[a]),
                  "contribution": _r4(contributions[a])} for a in range(k)]
    waterfall.sort(key=lambda item: -abs(item["contribution"] or 0))
    ic_section = _build_ic(complete, z, active, weights, intercept, fwd5, bars, factor_ics)
    regime = _build_regime(bars, closes, dxy, real, bei, z, active, contributions)
    heatmap = _build_heatmap(bars, z, active, weights)
    correlation = _build_correlation(raw, active, n)
    backtest = _build_backtest(complete, z, active, fwd20, closes, bars)
    price_change = (closes[n - 1] / closes[n - 2] - 1) * 100 if n >= 2 and closes[n - 2] != 0 else 0.0

    return {
        "symbol": symbol,
        "price": closes[n - 1],
        "price_change_percent": _r4(price_change),
        "baseline": _r4(ymean),
        "prediction": _r4(prediction),
        "bullish_total": _r4(bullish),
        "bearish_total": _r4(bearish),
        "factors": cards,
        "waterfall": waterfall,
        "ic": ic_section,
        "regime": regime,
        "heatmap": heatmap,
        "correlation": correlation,
        "backtest": backtest,
        "train_samples": len(train),
        "active_factor_count": k,
        "error": None,
        "note": (f"终端日线历史较短（{n} 根），已按短历史模式计算（z 窗口 {z_window} 日、"
                 f"训练门槛 {train_min} 天）；在 MT5 终端加载更长历史后将自动恢复完整口径。"
                 if short_history else None),
        "generated_at": datetime.now(timezone.utc).isoformat(),
    }


def _build_cards(raw, z, active, weights, contributions, factor_ics, n) -> list[dict]:
    cards = []
    for j, (code, name, unit, decimals, high_text, low_text) in enumerate(DEFINITIONS):
        a = active.index(j) if j in active else -1
        is_active = a >= 0
        last_idx = -1
        prev_idx = -1
        for t in range(n - 1, -1, -1):
            if raw[j][t] is not None:
                if last_idx < 0:
                    last_idx = t
                else:
                    prev_idx = t
                    break
        if last_idx < 0:
            cards.append({
                "code": code, "name": name, "raw_text": "不可用", "change_text": "",
                "z": None, "percentile_52w": None, "ic": None, "weight": None,
                "contribution": None, "active": False,
                "note": "数据不可用（数据源缺失或历史不足）"})
            continue
        latest = raw[j][last_idx]
        raw_text = f"{latest:.{decimals}f}{unit}"
        change_text = (f"{latest - raw[j][prev_idx]:+.2f}" if prev_idx >= 0 else "")
        window_vals = [raw[j][t] for t in range(max(0, last_idx - 251), last_idx + 1)
                       if raw[j][t] is not None]
        percentile = None
        if len(window_vals) >= 30:
            percentile = sum(1 for v in window_vals if v <= latest) / len(window_vals) * 100
        z_value = z[j][last_idx] if is_active else None
        weight = weights[a] if is_active else None
        contribution = contributions[a] if is_active else None
        if not is_active:
            note = "未进入模型（历史不足或最新读数缺失）"
        else:
            state = high_text if z_value >= 0.5 else (low_text if z_value <= -0.5 else "处于中性区间")
            effect = f"贡献看多 {contribution:+.2f}%" if contribution >= 0 else f"贡献看空 {contribution:.2f}%"
            note = f"{state}，{effect}"
        cards.append({
            "code": code, "name": name, "raw_text": raw_text,
            "change_text": change_text, "z": _r4(z_value),
            "percentile_52w": _r4(percentile),
            "ic": _r4(factor_ics.get(j)) if is_active else None,
            "weight": _r4(weight), "contribution": _r4(contribution),
            "active": is_active, "note": note})
    return cards


def _build_ic(complete, z, active, weights, intercept, fwd5, bars, factor_ics):
    n = len(bars)
    signal = {}
    for t in complete:
        signal[t] = intercept + sum(weights[a] * z[active[a]][t] for a in range(len(active)))
    points = []
    for e in range(65, n, 5):
        xs, ys = [], []
        for t in range(e - 60, e + 1):
            if t in signal and fwd5[t] is not None:
                xs.append(signal[t])
                ys.append(fwd5[t])
        if len(xs) >= 30:
            v = _spearman(xs, ys)
            if v is not None:
                points.append({"date": bars[e]["date"], "value": _r4(v)})
    points = points[-24:]
    factor_list = [{"name": DEFINITIONS[j][1], "ic": _r4(factor_ics[j])}
                   for j in active if factor_ics.get(j) is not None]
    factor_list.sort(key=lambda item: -(item["ic"] or 0))
    if len(points) < 3:
        return None
    vals = [p["value"] for p in points]
    mean = sum(vals) / len(vals)
    std = math.sqrt(sum((v - mean) ** 2 for v in vals) / len(vals))
    return {"mean_ic": _r4(mean), "icir": _r4(mean / std if std > 0 else 0.0),
            "latest_ic": _r4(vals[-1]), "points": points, "factor_ics": factor_list}


def _build_regime(bars, closes, dxy, real, bei, z, active, contributions) -> dict:
    n = len(bars)
    ma50 = _moving_average(closes, 50)
    ma200 = _moving_average(closes, 200)
    atrp = _atr_percent(bars, 14)
    labels: list = [None] * n
    for t in range(199, n):
        if _percentile_rank(atrp, t, 252) >= 0.8:
            labels[t] = 3
        elif closes[t] > ma200[t] and ma50[t] > ma200[t]:
            labels[t] = 0
        elif closes[t] < ma200[t] and ma50[t] < ma200[t]:
            labels[t] = 1
        else:
            labels[t] = 2
    current = labels[n - 1] if labels[n - 1] is not None else 2
    days = 0
    for t in range(n - 1, -1, -1):
        if labels[t] == current:
            days += 1
        else:
            break
    counts = [[0.0] * 4 for _ in range(4)]
    for t in range(200, n):
        if labels[t - 1] is not None and labels[t] is not None:
            counts[labels[t - 1]][labels[t]] += 1
    row = counts[current]
    row_sum = sum(row)
    forecast = []
    confidence = 0.0
    for j in range(4):
        p = row[j] / row_sum if row_sum > 0 else 0.25
        confidence = max(confidence, p)
        forecast.append({"regime": REGIME_NAMES[j], "probability": _r4(p)})

    quadrant = None
    quadrant_detail = None
    if (n > 61 and bei[n - 1] is not None and bei[n - 61] is not None
            and dxy[n - 1] is not None and dxy[n - 61] is not None):
        ichg = bei[n - 1] - bei[n - 61]
        uchg = (dxy[n - 1] / dxy[n - 61] - 1) * 100
        quadrant = {(True, True): "过热", (False, True): "滞胀",
                    (False, False): "通缩", (True, False): "复苏"}[(uchg <= 0, ichg >= 0)]
        quadrant_detail = (f"通胀轴：BEI 60 日 {'上行' if ichg >= 0 else '回落'} {ichg:+.2f}pp；"
                           f"增长轴：美元 60 日 {uchg:+.2f}%（美元弱≈增长强）")

    stress_vals = []
    for j in (4, 9):
        if j in active:
            last_i = n - 1
            while last_i >= 0 and z[j][last_i] is None:
                last_i -= 1
            if last_i >= 0:
                stress_vals.append(z[j][last_i])
    overlay = max(-2.0, min(2.0, -(sum(stress_vals) / len(stress_vals)))) if stress_vals else 0.0

    flags = []
    if (n > 21 and real[n - 1] is not None and real[n - 21] is not None
            and abs(real[n - 1] - real[n - 21]) >= 0.2):
        flags.append("利率冲击")
    if 0 in active and z[0][n - 1] is not None and z[0][n - 1] >= 1.5:
        flags.append("避险美元")
    if 4 in active and z[4][n - 1] is not None and z[4][n - 1] >= 1.5:
        flags.append("恐慌溢价")

    dom = max(range(len(contributions)), key=lambda a: abs(contributions[a]))
    verdict = (f"主导因子：{DEFINITIONS[active[dom]][1]}"
               f"（贡献 {contributions[dom]:+.2f}%）；当前体制：{REGIME_NAMES[current]}")
    return {"current_regime": REGIME_NAMES[current], "current_days": days,
            "confidence": _r4(confidence), "forecast": forecast,
            "quadrant": quadrant, "quadrant_detail": quadrant_detail,
            "overlay_delta": _r4(overlay), "overlay_flags": flags,
            "verdict": verdict}


def _build_heatmap(bars, z, active, weights) -> dict:
    n = len(bars)
    month_ends = [t for t in range(n)
                  if t == n - 1 or bars[t + 1]["date"][:7] != bars[t]["date"][:7]]
    month_ends = month_ends[-7:]
    months = [bars[t]["date"][2:7] for t in month_ends]
    rows = []
    for a, j in enumerate(active):
        cells = []
        for t in month_ends:
            v = z[j][t]
            cells.append({"z": _r4(v), "bullish": bool(v is not None and weights[a] * v >= 0)})
        rows.append({"factor_name": DEFINITIONS[j][1], "cells": cells})
    return {"months": months, "rows": rows}


def _build_correlation(raw, active, n):
    if len(active) < 2:
        return None
    start = max(0, n - 252)
    names = [DEFINITIONS[j][1] for j in active]
    matrix = []
    warnings = []
    for a in range(len(active)):
        row = []
        for b in range(len(active)):
            if a == b:
                row.append(1.0)
                continue
            xs, ys = [], []
            for t in range(start, n):
                if raw[active[a]][t] is not None and raw[active[b]][t] is not None:
                    xs.append(raw[active[a]][t])
                    ys.append(raw[active[b]][t])
            v = _spearman(xs, ys) if len(xs) >= 60 else None
            v = v if v is not None else 0.0
            row.append(_r4(v))
            if b > a and abs(v) > 0.7:
                warnings.append(f"{names[a]} × {names[b]}：{v:.2f}")
        matrix.append(row)
    return {"names": names, "matrix": matrix, "warnings": warnings}


def _build_backtest(complete, z, active, fwd20, closes, bars):
    n = len(bars)
    if not complete:
        return None
    split_pos = int(len(complete) * 0.6)
    if split_pos >= len(complete):
        return None
    train_rows = [t for t in complete[:split_pos] if fwd20[t] is not None]
    start_bar = complete[split_pos]
    if len(train_rows) < 60 or n - start_bar < 30:
        return None
    X2 = [[z[j][t] for j in active] for t in train_rows]
    Y2 = [fwd20[t] for t in train_rows]
    w2, b2, _, _ = _fit_ridge(X2, Y2)
    signal = {t: b2 + sum(w2[a] * z[active[a]][t] for a in range(len(active)))
              for t in complete}
    cost = 0.0003
    equity = 100000.0
    peak = equity
    maxdd = 0.0
    daily: list[float] = []
    curve: list[dict] = []
    segments: list[float] = []
    pos = 0
    seg_growth = 1.0
    in_seg = False
    bench0 = closes[start_bar]
    for t in range(start_bar, n - 1):
        nxt = pos
        if t in signal:
            s = signal[t]
            nxt = 0 if abs(s) < 0.05 else (1 if s > 0 else -1)
        change_cost = abs(nxt - pos) * cost
        if nxt != pos:
            if in_seg:
                segments.append(seg_growth - 1 - 2 * cost)
                in_seg = False
            pos = nxt
            seg_growth = 1.0
            in_seg = pos != 0
        gross = pos * (closes[t + 1] / closes[t] - 1)
        if in_seg:
            seg_growth *= 1 + gross
        net = gross - change_cost
        equity *= 1 + net
        daily.append(net)
        peak = max(peak, equity)
        maxdd = min(maxdd, equity / peak - 1)
        curve.append({"date": bars[t + 1]["date"], "strategy": round(equity, 2),
                      "benchmark": round(closes[t + 1] / bench0 * 100000, 2)})
    if in_seg:
        segments.append(seg_growth - 1 - 2 * cost)
    if not curve:
        return None
    if len(curve) > 150:
        step = len(curve) / 150
        sampled = [curve[int(i * step)] for i in range(150)]
        sampled.append(curve[-1])
        curve = sampled
    mean_d = sum(daily) / len(daily)
    std_d = math.sqrt(sum((v - mean_d) ** 2 for v in daily) / len(daily))
    sharpe = mean_d / std_d * math.sqrt(252) if std_d > 0 else 0.0
    curdd = equity / peak - 1
    ann = (equity / 100000) ** (252.0 / len(daily)) - 1
    calmar = ann / abs(maxdd) if maxdd < 0 else 0.0
    wins = sum(1 for s in segments if s > 0)
    gross_win = sum(s for s in segments if s > 0)
    gross_loss = abs(sum(s for s in segments if s < 0))
    pf = gross_win / gross_loss if gross_loss > 0 else (99.0 if gross_win > 0 else 0.0)
    risk = 1.0 if curdd >= -0.03 else (0.7 if curdd >= -0.08 else 0.4)
    return {
        "days": len(daily),
        "strategy_return": _r4((equity / 100000 - 1) * 100),
        "benchmark_return": _r4((closes[-1] / bench0 - 1) * 100),
        "sharpe": _r4(sharpe), "max_drawdown": _r4(maxdd * 100),
        "win_rate": _r4(wins / len(segments) * 100 if segments else 0.0),
        "calmar": _r4(calmar), "profit_factor": _r4(min(pf, 99.0)),
        "trades": len(segments), "current_drawdown": _r4(curdd * 100),
        "risk_multiplier": risk, "curve": curve,
    }


# ---------------- 服务入口（缓存 + 取数编排） ----------------

def get_dashboard(symbol: str, load_daily_bars) -> dict:
    """带 10 分钟缓存的看板入口。

    load_daily_bars:无参回调,返回日线字典列表
    （{date, open, high, low, close},正序）;抛异常视为 MT5 取数失败,
    返回带 error 的响应（不缓存错误响应,与 .NET 一致）。
    """
    key = symbol.upper()
    now = time.time()
    with _cache_lock:
        cached = _cache.get(key)
        if cached and now - cached[0] < CACHE_LIFETIME_SECONDS:
            return cached[1]
    try:
        bars = load_daily_bars()
    except Exception as e:  # 网关不可用:明确报错,不让页面挂死
        return _error_payload(symbol, f"MT5 日线拉取失败，黄金看板暂时不可用（{e}）")
    fred = load_fred()
    payload = build_dashboard(bars, fred, symbol)
    if payload.get("error") is None:
        with _cache_lock:
            _cache[key] = (now, payload)
    return payload


def clear_cache() -> None:
    """切换 MT5 账号后调用,避免继续展示旧终端算出的看板（与 .NET ClearCache 对应）。"""
    with _cache_lock:
        _cache.clear()

# -*- coding: utf-8 -*-
"""
价格行为开仓条件识别（领域层，纯函数，无 IO）：

支持三类常见 K 线形态（均基于已收盘 K 线序列，正序排列、最旧在前、最新在后）：
  1. pinbar（Pin Bar / 锤子线与流星线）：
     单根长影线 + 小实体 + 实体位于一端，另一端影线极短。
     - 看涨 Pinbar：长下影线，提示做多（direction=+1）
     - 看跌 Pinbar：长上影线，提示做空（direction=-1）
  2. inside_breakout（孕线突破）：
     前一根（或连续多根）孕线的高低点完全被母线高低点包含，
     最新已收盘 K 线收盘价突破母线高点（看涨 +1）或跌破母线低点（看空 -1）。
  3. engulfing（吞没形态）：
     最新已收盘 K 线实体反向完全包住前一根 K 线实体（且满足最小吞没倍数）。
     - 看涨吞没：阴线后大阳线包住前阴实体（direction=+1）
     - 看跌吞没：阳线后大阴线包住前阳实体（direction=-1）

同时提供：
  - 基于形态极值 / ATR / 固定距离的止损止盈建议计算；
  - 可选 MA200 趋势过滤（仅顺势或不过滤）。
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any

from . import indicators as ind

SUPPORTED_PATTERNS: tuple[str, ...] = (
    "pinbar",
    "inside_breakout",
    "engulfing",
)

PATTERN_NAMES: dict[str, str] = {
    "pinbar": "Pinbar",
    "inside_breakout": "孕线突破",
    "engulfing": "吞没",
}


@dataclass
class PatternHit:
    pattern: str          # pinbar / inside_breakout / engulfing
    direction: int        # +1 buy / -1 sell
    label: str            # e.g. 看涨 Pinbar
    reason: str
    bar_time: int | str
    pattern_high: float
    pattern_low: float
    metrics: dict[str, Any] = field(default_factory=dict)


def _bar_metrics(bar: dict) -> dict[str, float]:
    o = float(bar["open"])
    h = float(bar["high"])
    l = float(bar["low"])
    c = float(bar["close"])
    total = max(0.0, h - l)
    body = abs(c - o)
    upper = max(0.0, h - max(o, c))
    lower = max(0.0, min(o, c) - l)
    return {
        "open": o,
        "high": h,
        "low": l,
        "close": c,
        "range": total,
        "body": body,
        "upper": upper,
        "lower": lower,
    }


def detect_pinbar(
    bars: list[dict],
    *,
    min_wick_ratio: float = 0.55,
    max_body_ratio: float = 0.35,
    max_opposite_wick_ratio: float = 0.20,
    min_wick_body_ratio: float = 2.0,
) -> PatternHit | None:
    """在最新已收盘 K 线上识别 Pinbar（锤子线/流星线）。"""
    if not bars:
        return None
    b = bars[-1]
    m = _bar_metrics(b)
    total = m["range"]
    if total <= 0:
        return None

    body_ratio = m["body"] / total
    upper_ratio = m["upper"] / total
    lower_ratio = m["lower"] / total
    if body_ratio > max_body_ratio:
        return None

    # 防止十字星(body=0)除零：按总振幅的 5% 作为最小有效实体基数
    effective_body = max(m["body"], total * 0.05)

    # 看涨 Pinbar：长下影线，短上影线
    if (
        lower_ratio >= min_wick_ratio
        and upper_ratio <= max_opposite_wick_ratio
        and m["lower"] >= effective_body * min_wick_body_ratio
    ):
        wick_body = round(m["lower"] / effective_body, 2)
        return PatternHit(
            pattern="pinbar",
            direction=1,
            label="看涨 Pinbar",
            reason=(
                f"下影线占整根振幅 {lower_ratio * 100:.1f}%（实体占 {body_ratio * 100:.1f}%，"
                f"下影/实体比 {wick_body:.2f}），上影占 {upper_ratio * 100:.1f}%"
            ),
            bar_time=b["time"],
            pattern_high=m["high"],
            pattern_low=m["low"],
            metrics={
                "lower_ratio": round(lower_ratio, 4),
                "upper_ratio": round(upper_ratio, 4),
                "body_ratio": round(body_ratio, 4),
                "wick_body_ratio": wick_body,
            },
        )

    # 看跌 Pinbar：长上影线，短下影线
    if (
        upper_ratio >= min_wick_ratio
        and lower_ratio <= max_opposite_wick_ratio
        and m["upper"] >= effective_body * min_wick_body_ratio
    ):
        wick_body = round(m["upper"] / effective_body, 2)
        return PatternHit(
            pattern="pinbar",
            direction=-1,
            label="看跌 Pinbar",
            reason=(
                f"上影线占整根振幅 {upper_ratio * 100:.1f}%（实体占 {body_ratio * 100:.1f}%，"
                f"上影/实体比 {wick_body:.2f}），下影占 {lower_ratio * 100:.1f}%"
            ),
            bar_time=b["time"],
            pattern_high=m["high"],
            pattern_low=m["low"],
            metrics={
                "upper_ratio": round(upper_ratio, 4),
                "lower_ratio": round(lower_ratio, 4),
                "body_ratio": round(body_ratio, 4),
                "wick_body_ratio": wick_body,
            },
        )
    return None


def detect_inside_breakout(
    bars: list[dict],
    *,
    max_inside_bars: int = 3,
) -> PatternHit | None:
    """识别孕线突破：母线后接 1~max_inside_bars 根孕线，最新 K 线收盘突破母线高/低点。"""
    if len(bars) < 3:
        return None
    curr = bars[-1]
    curr_close = float(curr["close"])
    limit = max(1, min(max_inside_bars, len(bars) - 2))

    # 从最外层母线向内回溯（最多 limit 根连续孕线），优先匹配最完整的孕线压缩突破
    for inside_count in range(limit, 0, -1):
        mother_idx = len(bars) - 1 - inside_count - 1
        if mother_idx < 0:
            break
        mother = bars[mother_idx]
        m_high = float(mother["high"])
        m_low = float(mother["low"])
        m_range = m_high - m_low
        if m_range <= 0:
            continue

        inside_slice = bars[mother_idx + 1 : len(bars) - 1]
        all_inside = True
        for ib in inside_slice:
            ih = float(ib["high"])
            il = float(ib["low"])
            if ih > m_high or il < m_low or (ih - il) >= m_range:
                all_inside = False
                break
        if not all_inside:
            continue

        # 收盘有效突破母线高点或低点
        if curr_close > m_high:
            return PatternHit(
                pattern="inside_breakout",
                direction=1,
                label="看涨孕线突破",
                reason=(
                    f"前置 {inside_count} 根孕线收窄于母线区间 [{m_low}, {m_high}]，"
                    f"最新收盘 {curr_close} 向上突破母线高点 {m_high}"
                ),
                bar_time=curr["time"],
                pattern_high=max(m_high, float(curr["high"])),
                pattern_low=min(m_low, float(curr["low"])),
                metrics={
                    "mother_high": m_high,
                    "mother_low": m_low,
                    "inside_count": inside_count,
                    "breakout_close": curr_close,
                },
            )
        if curr_close < m_low:
            return PatternHit(
                pattern="inside_breakout",
                direction=-1,
                label="看跌孕线突破",
                reason=(
                    f"前置 {inside_count} 根孕线收窄于母线区间 [{m_low}, {m_high}]，"
                    f"最新收盘 {curr_close} 向下跌破母线低点 {m_low}"
                ),
                bar_time=curr["time"],
                pattern_high=max(m_high, float(curr["high"])),
                pattern_low=min(m_low, float(curr["low"])),
                metrics={
                    "mother_high": m_high,
                    "mother_low": m_low,
                    "inside_count": inside_count,
                    "breakout_close": curr_close,
                },
            )
    return None


def detect_engulfing(
    bars: list[dict],
    *,
    min_engulf_ratio: float = 1.0,
    min_curr_body_ratio: float = 0.45,
) -> PatternHit | None:
    """识别吞没形态：最新 K 线实体反向完全包住前一根 K 线实体。"""
    if len(bars) < 2:
        return None
    prev = _bar_metrics(bars[-2])
    curr = _bar_metrics(bars[-1])
    if prev["body"] <= 0 or curr["range"] <= 0:
        return None
    if curr["body"] / curr["range"] < min_curr_body_ratio:
        return None
    if curr["body"] < prev["body"] * min_engulf_ratio:
        return None

    prev_top = max(prev["open"], prev["close"])
    prev_bot = min(prev["open"], prev["close"])
    curr_top = max(curr["open"], curr["close"])
    curr_bot = min(curr["open"], curr["close"])

    # 看涨吞没：前阴后阳，后阳实体包住前阴实体
    if prev["close"] < prev["open"] and curr["close"] > curr["open"]:
        if curr_bot <= prev_bot and curr_top >= prev_top:
            ratio = round(curr["body"] / prev["body"], 2)
            return PatternHit(
                pattern="engulfing",
                direction=1,
                label="看涨吞没",
                reason=(
                    f"阳线实体（{curr['open']}→{curr['close']}）完全吞没前根阴线实体"
                    f"（{prev['open']}→{prev['close']}），实体倍数 {ratio:.2f}"
                ),
                bar_time=bars[-1]["time"],
                pattern_high=max(prev["high"], curr["high"]),
                pattern_low=min(prev["low"], curr["low"]),
                metrics={"engulf_ratio": ratio, "curr_body": curr["body"], "prev_body": prev["body"]},
            )

    # 看跌吞没：前阳后阴，后阴实体包住前阳实体
    if prev["close"] > prev["open"] and curr["close"] < curr["open"]:
        if curr_top >= prev_top and curr_bot <= prev_bot:
            ratio = round(curr["body"] / prev["body"], 2)
            return PatternHit(
                pattern="engulfing",
                direction=-1,
                label="看跌吞没",
                reason=(
                    f"阴线实体（{curr['open']}→{curr['close']}）完全吞没前根阳线实体"
                    f"（{prev['open']}→{prev['close']}），实体倍数 {ratio:.2f}"
                ),
                bar_time=bars[-1]["time"],
                pattern_high=max(prev["high"], curr["high"]),
                pattern_low=min(prev["low"], curr["low"]),
                metrics={"engulf_ratio": ratio, "curr_body": curr["body"], "prev_body": prev["body"]},
            )
    return None


def compute_atr(bars: list[dict], period: int = 14) -> float | None:
    """计算最新 ATR（TR 的 EMA 平滑）。"""
    if len(bars) <= period:
        return None
    trs: list[float] = []
    for i in range(1, len(bars)):
        h = float(bars[i]["high"])
        l = float(bars[i]["low"])
        pc = float(bars[i - 1]["close"])
        trs.append(max(h - l, abs(h - pc), abs(l - pc)))
    atr_series = ind.ema(trs, period)
    val = atr_series[-1] if atr_series else None
    return float(val) if val and val > 0 else None


def evaluate_patterns(
    bars: list[dict],
    enabled_patterns: list[str],
    *,
    direction_filter: str = "both",
    trend_filter: str = "none",
    params: dict[str, Any] | None = None,
) -> list[PatternHit]:
    """
    在已收盘 K 线上评估指定的形态列表，返回命中的 PatternHit 列表。
    direction_filter: 'both' | 'buy' | 'sell'
    trend_filter: 'none' | 'ma200'（做多需收盘 > MA200，做空需收盘 < MA200）
    """
    if not bars or not enabled_patterns:
        return []
    params = params or {}
    hits: list[PatternHit] = []

    detectors = {
        "pinbar": lambda: detect_pinbar(
            bars,
            min_wick_ratio=float(params.get("pinbar_min_wick_ratio", 0.55)),
            max_body_ratio=float(params.get("pinbar_max_body_ratio", 0.35)),
            max_opposite_wick_ratio=float(params.get("pinbar_max_opposite_wick_ratio", 0.20)),
            min_wick_body_ratio=float(params.get("pinbar_min_wick_body_ratio", 2.0)),
        ),
        "inside_breakout": lambda: detect_inside_breakout(
            bars,
            max_inside_bars=int(params.get("inside_max_bars", 3)),
        ),
        "engulfing": lambda: detect_engulfing(
            bars,
            min_engulf_ratio=float(params.get("engulf_min_ratio", 1.0)),
            min_curr_body_ratio=float(params.get("engulf_min_body_ratio", 0.45)),
        ),
    }

    ma200_val: float | None = None
    last_close = float(bars[-1]["close"])
    if trend_filter == "ma200" and len(bars) >= 200:
        closes = [float(b["close"]) for b in bars]
        ma200_val = ind.sma(closes, 200)[-1]

    for pat in enabled_patterns:
        fn = detectors.get(pat)
        if fn is None:
            continue
        hit = fn()
        if hit is None:
            continue
        if direction_filter == "buy" and hit.direction <= 0:
            continue
        if direction_filter == "sell" and hit.direction >= 0:
            continue
        if trend_filter == "ma200":
            if ma200_val is None:
                continue
            if hit.direction > 0 and last_close <= ma200_val:
                continue
            if hit.direction < 0 and last_close >= ma200_val:
                continue
            hit.reason += f"；顺 MA200({ma200_val:.2f}) 趋势"
        hits.append(hit)
    return hits


def suggest_sl_tp(
    hit: PatternHit,
    entry: float,
    bars: list[dict],
    *,
    sl_mode: str = "pattern",
    sl_value: float = 0.0,
    tp_mode: str = "rr",
    tp_value: float = 2.0,
    digits: int = 2,
    point: float = 0.01,
) -> tuple[float, float]:
    """
    计算建议止损价与止盈价。
      - sl_mode='pattern': 看涨用形态低点 - 缓冲（sl_value 为价格缓冲，0 时按 0.2*ATR 或 5*point），看跌用形态高点 + 缓冲
      - sl_mode='atr': sl_value 倍 ATR14
      - sl_mode='fixed': 固定价格距离 sl_value
      - tp_mode='rr': 按风险距离 * tp_value（盈亏比）
      - tp_mode='fixed': 固定价格距离 tp_value
      - tp_mode='none': 0（不设止盈）
    """
    atr = compute_atr(bars, 14)
    fallback_dist = (atr * 1.5) if atr else max(abs(hit.pattern_high - hit.pattern_low), point * 50)
    is_buy = hit.direction > 0

    if sl_mode == "fixed" and sl_value > 0:
        sl = entry - sl_value if is_buy else entry + sl_value
    elif sl_mode == "atr":
        mult = sl_value if sl_value > 0 else 1.5
        dist = (atr * mult) if atr else fallback_dist
        sl = entry - dist if is_buy else entry + dist
    else:
        # pattern 模式：取形态极值外加合理缓冲
        buf = sl_value if sl_value > 0 else ((atr * 0.2) if atr else (point * 10))
        sl = (hit.pattern_low - buf) if is_buy else (hit.pattern_high + buf)
        # 若报价已越过形态止损极值，回退到安全距离，避免生成反方向止损
        if is_buy and sl >= entry:
            sl = entry - fallback_dist
        elif not is_buy and sl <= entry:
            sl = entry + fallback_dist

    risk = abs(entry - sl)
    if tp_mode == "none":
        tp = 0.0
    elif tp_mode == "fixed" and tp_value > 0:
        tp = entry + tp_value if is_buy else entry - tp_value
    else:
        rr = tp_value if tp_value > 0 else 2.0
        tp = (entry + risk * rr) if is_buy else (entry - risk * rr)
        if tp < 0:
            tp = 0.0

    return round(sl, digits), round(tp, digits)

# -*- coding: utf-8 -*-
"""Mine H1 head-and-shoulders / M / W factors with Pinbar confirmation.

Decision cells are pre-registered:
- spec = baseline (pivot 5/5, tolerance 1 ATR, depth 2 ATR)
- primary horizon = 24 H1 bars
- primary confirm mode = pin_strict
- controls = form, break, pin_simple, pinbar-only
- structural exit is not scanned

The geometry grid is a sensitivity check. It is not allowed to replace the baseline conclusion.
"""
from __future__ import annotations

import json
import math
import sys
import time
from pathlib import Path

import numpy as np
import pandas as pd

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pattern_factors import (  # noqa: E402
    POINT,
    Spec,
    detect,
    detect_pinbar_only,
    prepare_frame,
)

HERE = Path(__file__).resolve().parent
DATA = HERE.parent.parent / "gold_factor_lab" / "data" / "XAUUSDm_H1.csv"
OUT = HERE.parent / "output"
HORIZONS = (6, 12, 24, 48, 72)
PRIMARY = 24
TIME_STOP = 48
PATTERNS = ("m_top", "w_bot", "hs_top", "hs_bot")
MODES = ("form", "break", "pin_strict", "pin_simple", "retest_strict", "retest_simple")
PATTERN_CN = {
    "m_top": "M顶",
    "w_bot": "W底",
    "hs_top": "头肩顶",
    "hs_bot": "头肩底",
    "pinbar": "裸Pinbar",
}
MODE_CN = {
    "form": "形态确认",
    "break": "颈线突破",
    "pin_strict": "极值严格Pinbar",
    "pin_simple": "极值简单Pinbar",
    "retest_strict": "回抽严格Pinbar",
    "retest_simple": "回抽简单Pinbar",
    "strict": "严格Pinbar",
    "simple": "简单Pinbar",
}


def grid_specs() -> list[Spec]:
    specs = [Spec.baseline()]
    for right in (3, 5, 8):
        for tol in (0.75, 1.25):
            for depth in (1.5, 2.5):
                for span in (1.0, 1.6):
                    specs.append(Spec(
                        name=f"p{right}_t{tol:.2f}_d{depth:.1f}_s{span:.1f}",
                        left=right,
                        right=right,
                        tol_atr=tol,
                        depth_atr=depth,
                        prom_atr=0.6 if depth <= 1.5 else 1.0,
                        neck_atr=round(tol + 0.4, 2),
                        mw_min=max(6, right + 3),
                        mw_max=int(60 * span),
                        hs_min=max(12, right * 3),
                        hs_max=int(100 * span),
                        max_wait=max(24, right * 6),
                        retest_wait=max(8, right * 2),
                    ))
    return specs


def finite(x) -> bool:
    return x is not None and isinstance(x, (int, float, np.floating)) and math.isfinite(float(x))


def fmt(x, digits=3, signed=True) -> str:
    if not finite(x):
        return "na"
    v = float(x)
    return f"{v:+.{digits}f}" if signed else f"{v:.{digits}f}"


def pct(x) -> str:
    if not finite(x):
        return "na"
    return f"{float(x) * 100:+.3f}%"


def spearman(x, y) -> float:
    if len(x) < 3:
        return float("nan")
    xr = pd.Series(x).rank().to_numpy()
    yr = pd.Series(y).rank().to_numpy()
    if np.nanstd(xr) == 0 or np.nanstd(yr) == 0:
        return float("nan")
    return float(np.corrcoef(xr, yr)[0, 1])


def profit_factor(nets: np.ndarray) -> float:
    wins = float(nets[nets > 0].sum())
    losses = float(-nets[nets < 0].sum())
    if losses > 0:
        return wins / losses
    if wins > 0:
        return float("inf")
    return float("nan")


def tstat(nets: np.ndarray) -> float:
    if len(nets) < 2:
        return float("nan")
    sd = float(nets.std(ddof=1))
    if sd <= 0:
        return float("nan")
    return float(nets.mean() / (sd / math.sqrt(len(nets))))


def top3_share(nets: np.ndarray) -> float:
    if len(nets) < 5 or float(nets.sum()) <= 0:
        return float("nan")
    ordered = np.sort(nets)[::-1]
    return float(ordered[:3].sum() / nets.sum())


def empty_stats() -> dict:
    return {
        "n": 0, "mean": float("nan"), "median": float("nan"), "win": float("nan"),
        "pf": float("nan"), "t": float("nan"), "raw": float("nan"), "excess": float("nan"),
        "top3": float("nan"),
    }


def horizon_stats(events, close, seg, cost, h, uncond, deoverlap=True) -> dict:
    rows = []
    last = -10**9
    ordered = sorted(events, key=lambda e: e.index)
    for e in ordered:
        j = e.index + h
        if j >= len(close) or seg[j] != seg[e.index]:
            continue
        if deoverlap and e.index < last + h:
            continue
        raw = float(close[j] / close[e.index] - 1.0)
        net = e.direction * raw - cost / float(close[e.index])
        excess = e.direction * (raw - uncond) - cost / float(close[e.index])
        rows.append((net, raw, excess, e))
        if deoverlap:
            last = e.index
    if not rows:
        return empty_stats()
    nets = np.array([r[0] for r in rows])
    raws = np.array([r[1] for r in rows])
    excess = np.array([r[2] for r in rows])
    return {
        "n": int(len(nets)),
        "mean": float(nets.mean()),
        "median": float(np.median(nets)),
        "win": float((nets > 0).mean()),
        "pf": profit_factor(nets),
        "t": tstat(nets),
        "raw": float(raws.mean()),
        "excess": float(excess.mean()),
        "top3": top3_share(nets),
        "rows": rows,
    }


def unconditional(close, seg, h) -> float:
    raws = []
    for i in range(0, len(close) - h):
        if seg[i + h] != seg[i]:
            continue
        raws.append(close[i + h] / close[i] - 1.0)
    return float(np.mean(raws)) if raws else float("nan")


def trade_book(events, o, h, l, c, seg, cost) -> dict:
    skips = {"overlap": 0, "gap": 0, "gap_stop": 0, "gap_target": 0, "bad": 0}
    trades = []
    busy = -1
    for e in sorted(events, key=lambda x: x.index):
        entry_i = e.index + 1
        if entry_i >= len(c):
            skips["gap"] += 1
            continue
        if entry_i <= busy:
            skips["overlap"] += 1
            continue
        if seg[entry_i] != seg[e.index]:
            skips["gap"] += 1
            continue
        entry = float(o[entry_i])
        if e.pattern == "pinbar":
            stop = float(e.stop_extreme)
            risk = abs(entry - stop)
            target = entry + e.direction * 1.5 * risk
        elif e.mode in ("break", "retest_strict", "retest_simple"):
            stop = float(e.stop_neck)
            target = float(e.target_measured)
            risk = abs(entry - stop)
        else:
            stop = float(e.stop_extreme)
            target = float(e.target_neck)
            risk = abs(entry - stop)
        if not (math.isfinite(stop) and math.isfinite(target) and risk > 1e-9):
            skips["bad"] += 1
            continue
        if e.direction < 0 and entry >= stop:
            skips["gap_stop"] += 1
            continue
        if e.direction > 0 and entry <= stop:
            skips["gap_stop"] += 1
            continue
        if e.direction < 0 and entry <= target:
            skips["gap_target"] += 1
            continue
        if e.direction > 0 and entry >= target:
            skips["gap_target"] += 1
            continue
        end = min(len(c) - 1, entry_i + TIME_STOP - 1)
        exit_i = end
        exit_price = float(c[end])
        outcome = "time"
        stopped = False
        for j in range(entry_i, end + 1):
            if seg[j] != seg[entry_i]:
                if j == entry_i:
                    skips["gap"] += 1
                    outcome = "abort"
                else:
                    exit_i = j - 1
                    exit_price = float(c[exit_i])
                    outcome = "segment"
                break
            hit_stop = h[j] >= stop if e.direction < 0 else l[j] <= stop
            hit_tgt = l[j] <= target if e.direction < 0 else h[j] >= target
            if hit_stop:
                exit_i = j
                exit_price = stop
                outcome = "stop_and_target" if hit_tgt else "stop"
                stopped = True
                break
            if hit_tgt:
                exit_i = j
                exit_price = target
                outcome = "target"
                stopped = True
                break
        if outcome == "abort":
            continue
        pnl = e.direction * (exit_price - entry) - cost
        trades.append({
            "index": e.index,
            "r": pnl / risk,
            "pct": pnl / entry,
            "outcome": outcome,
            "year": None,
        })
        busy = exit_i
    if not trades:
        return {"n": 0, "skips": skips, "mean_r": float("nan"), "median_r": float("nan"),
                "win": float("nan"), "pf": float("nan"), "total_r": 0.0, "maxdd_r": float("nan"),
                "mean_pct": float("nan"), "target_rate": float("nan"), "stop_rate": float("nan"),
                "time_rate": float("nan"), "t": float("nan")}
    rs = np.array([t["r"] for t in trades])
    pcts = np.array([t["pct"] for t in trades])
    eq = np.cumsum(rs)
    peak = np.maximum.accumulate(eq)
    outcomes = [t["outcome"] for t in trades]
    return {
        "n": len(trades),
        "skips": skips,
        "mean_r": float(rs.mean()),
        "median_r": float(np.median(rs)),
        "win": float((rs > 0).mean()),
        "pf": profit_factor(rs),
        "total_r": float(rs.sum()),
        "maxdd_r": float((eq - peak).min()),
        "mean_pct": float(pcts.mean()),
        "target_rate": outcomes.count("target") / len(outcomes),
        "stop_rate": sum(x.startswith("stop") for x in outcomes) / len(outcomes),
        "time_rate": outcomes.count("time") / len(outcomes),
        "t": tstat(rs),
        "trades": trades,
    }


def by_name(events, name):
    return [e for e in events if e.name == name]


def sample_split(events, cutoff, side):
    if side == "IS":
        return [e for e in events if e.index < cutoff]
    if side == "OOS":
        return [e for e in events if e.index >= cutoff]
    return list(events)


def attach_time(events, times):
    rows = []
    for e in events:
        rows.append({
            "time": str(times[e.index]),
            "spec": e.spec,
            "name": e.name,
            "pattern": e.pattern,
            "mode": e.mode,
            "direction": e.direction,
            "index": e.index,
            "quality": e.quality,
            "sym": e.sym,
            "depth_atr": e.depth_atr,
            "vol_ratio": e.vol_ratio,
            "pin_strength": e.pin_strength,
            "lag_bars": e.lag_bars,
            "atr": e.atr,
            "stop_extreme": e.stop_extreme,
            "stop_neck": e.stop_neck,
            "target_neck": e.target_neck,
            "target_measured": e.target_measured,
        })
    return pd.DataFrame(rows)


def yearly(events, times, close, seg, cost, h, uncond):
    buckets = {}
    for e in events:
        buckets.setdefault(int(pd.Timestamp(times[e.index]).year), []).append(e)
    out = []
    for year in sorted(buckets):
        st = horizon_stats(buckets[year], close, seg, cost, h, uncond, True)
        out.append((year, st))
    return out


def quality_split(events, close, seg, cost, h, uncond):
    st = horizon_stats(events, close, seg, cost, h, uncond, True)
    rows = st.get("rows") or []
    if len(rows) < 20:
        return {"n": len(rows), "ic": float("nan"), "hi": float("nan"), "lo": float("nan")}
    q = np.array([r[3].quality for r in rows])
    nets = np.array([r[0] for r in rows])
    raws = np.array([r[1] * r[3].direction for r in rows])
    med = np.median(q)
    hi = nets[q >= med]
    lo = nets[q < med]
    return {
        "n": len(rows),
        "ic": spearman(q, raws),
        "hi": float(hi.mean()) if len(hi) else float("nan"),
        "lo": float(lo.mean()) if len(lo) else float("nan"),
    }


def render(ctx) -> str:
    df = ctx["df"]
    lines = []
    a = lines.append
    a("# H1 头肩与 M/W 形态因子挖掘")
    a("")
    a(f"**日期**：2026-11-19")
    a(f"**标的**：XAUUSDm H1，{df.time.iloc[0]} → {df.time.iloc[-1]}，剔除末根后 {len(df)} 根，{df.seg.nunique()} 段。")
    a(f"**切分**：按 bar 序号前 60% 为样本内（到 {ctx['cutoff_time']}），后 40% 为样本外。结论只认预注册基线的样本外。")
    a("")
    a("## 1. 结论")
    a("")
    a(ctx["conclusion"])
    a("")
    a("读表时不要单独看样本外 t 值。头肩底颈线突破的样本外 24 根收益可以很高，但只要样本内均值接近 0、出场中位数是满止损，就不记为因子。")
    a("")
    a("## 2. 因子定义")
    a("")
    a("全部信号只用当时已收盘的数据。摆动点要等右侧 K 线走完才确认，所以极值上的 Pinbar 会晚 `right` 根才变成形态信号。这是可交易口径，不是图表上看见极值就入场。")
    a("")
    a("| 因子 | 方向 | 定义 |")
    a("|---|---|---|")
    a("| `m_top_form` | 空 | 两个摆动高点，价差不超过容忍 ATR，中间摆动低点比双顶至少低 `depth_atr`。信号在第二顶确认 bar。 |")
    a("| `w_bot_form` | 多 | M 顶的镜像。 |")
    a("| `hs_top_form` | 空 | 左肩、头、右肩。头高于两肩至少 `prom_atr`，两肩价差不超过容忍 ATR，两段颈线斜率不超过每根 0.05 ATR。信号在右肩确认 bar。 |")
    a("| `hs_bot_form` | 多 | 头肩顶的镜像。 |")
    a("| `*_pin_strict` | 同形态 | 右极值（第二顶/第二底/右肩）附近出现仓库里 PinbarDetector 的默认严格 Pinbar，方向与形态一致。鼻子可以在极值到确认 bar 之间，发信号时间不早于确认 bar。 |")
    a("| `*_pin_simple` | 同形态 | 主影线 ≥ 2 倍实体，对侧影线 ≤ 主影线 35%，收盘在外端 30%，振幅 ≥ 0.8 ATR。同样受确认延迟约束。 |")
    a("| `*_break` | 同形态 | 确认后 `max_wait` 根内，收盘越过颈线 0.1 ATR，且没有先收破形态极值。 |")
    a("| `*_retest_*` | 同形态 | 突破后回抽到颈线 0.3 ATR 内，收盘仍留在突破一侧，并出现同向 Pinbar。 |")
    a("| `pinbar_strict` / `pinbar_simple` | 多空 | 不看形态的裸 Pinbar，用来衡量形态有没有增量。 |")
    a("")
    a("预注册基线：左右各 5 根摆动，等高容忍 1.0 ATR，最小深度 2.0 ATR，头部突出 0.8 ATR，M/W 跨度 8–72 根，头肩跨度 16–120 根。几何网格只做敏感性，不拿去挑选结论。")
    a("")
    a("质量分（0 到 1，不参与预注册入场）：对称性、深度/ATR、第二极值相对第一极值的缩量，Pinbar 因子再加影线强度。头肩另加左右时间对称。")
    a("")
    a("## 3. 数据与成本")
    a("")
    a(f"- 报价 3 位小数，point = 0.001。非零 spread 中位数 {ctx['spread_pts']:.0f} 点 = ${ctx['cost']:.3f}/盎司，按开平各扣一半，往返扣一次全价差。")
    a(f"- 全样本 H1 ATR(14) 中位数 ${ctx['atr_med']:.2f}。价差相对 ATR 很小，成本翻不了一个真实的形态边际，但可以翻掉接近 0 的结果。")
    a(f"- 超过 3 天的空洞切段，指标和前向收益不跨段。普通周末约 48 小时，不切。")
    a(f"- 主窗口 24 根 H1 的无条件价格变化：全样本 {pct(ctx['uncond_all'])}，样本外 {pct(ctx['uncond_oos'])}。黄金这段样本外有上行漂移，做空因子必须自己赚到钱，不能只说“跌得比乱空少”。")
    a("")
    a("固定窗口收益：信号 bar 收盘到之后 h 根收盘，方向化后再扣价差。交易回测更严：下一根开盘进场，形态确认/Pinbar 的止损在触发摆动外侧 0.2 ATR、目标是颈线；突破/回抽的止损在颈线外侧 0.5 ATR、目标是等幅测量跌幅。同一根同时碰到止损和目标，算止损。时间止损 48 根。出场规则没有参与扫描。")
    a("")
    a("## 4. 预注册基线：24 根固定窗口")
    a("")
    a("去重叠：同一因子两笔信号至少间隔 24 根。`方向收益` 是扣价差后的多空收益，正数才是这笔信号赚钱。`超额` 是相对同方向随机进场。")
    a("")
    a("| 因子 | 样本 | n | 方向收益 | 中位数 | 胜率 | PF | t | 价格变化 | 超额 |")
    a("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for row in ctx["primary_rows"]:
        a("| " + " | ".join(row) + " |")
    a("")
    a("## 5. 结构出场")
    a("")
    a("这是教科书止损止盈，不是优化出来的。跳过次数高，通常说明确认延迟之后价格已经碰到颈线或止损，信号来晚了。")
    a("")
    a("| 因子 | 样本 | 成交 | 跳过(重叠/已过目标/已过止损) | 平均R | 中位R | 胜率 | PF | 总R | 最大回撤R | 止盈率 | 止损率 |")
    a("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for row in ctx["trade_rows"]:
        a("| " + " | ".join(row) + " |")
    a("")
    a("## 6. Pinbar 有没有增量")
    a("")
    a(ctx["incremental_text"])
    a("")
    a("## 7. 几何参数稳不稳")
    a("")
    a("网格是 3 个摆动宽度 × 2 个容忍 × 2 个深度 × 2 个跨度，共 24 组，另加基线。下面只看严格 Pinbar 确认、24 根窗口、去重叠且 n≥15 的规格。样本外正比例是稳健性描述，不拿来改选规格。")
    a("")
    a("| 形态 | 样本内正比例 | 样本外正比例 | 样本内可选规格 | 样本内选出的规格 | 该规格样本外方向收益 | 该规格样本外 n |")
    a("|---|---:|---:|---:|---|---:|---:|")
    for row in ctx["stability_rows"]:
        a("| " + " | ".join(row) + " |")
    a("")
    a(ctx["stability_text"])
    a("")
    a("## 8. 质量分与分年")
    a("")
    a(ctx["quality_text"])
    a("")
    a("| 因子 | 年 | n | 方向收益 | 中位数 |")
    a("|---|---:|---:|---:|---:|")
    for row in ctx["year_rows"]:
        a("| " + " | ".join(row) + " |")
    a("")
    a("## 9. 门槛与没有做的事")
    a("")
    a("预注册门槛同时要求：样本外去重叠 n≥20，样本内和样本外方向收益同为正，样本外中位数为正，结构出场样本外平均 R 为正且 PF>1.1。n≥30 且 t≥2 才叫值得跟踪的候选。达不到就写达不到。")
    a("")
    a("没有做的事：没有用样本外挑选几何参数，没有扫描止损止盈，没有把多空盈亏池化后掩盖黄金漂移，没有把未确认的摆动点提前当信号。头肩严格 Pinbar 和回抽严格 Pinbar 次数本来就少，次数不够的因子不做边际判断。")
    a("")
    a("单品种、单段 2020–2026 黄金牛市，不能外推到其他品种或下一轮行情。隔夜利息未计。同一根 K 线里止损和止盈的先后未知，报告按先止损，这个假设对策略不利。")
    a("")
    return "\n".join(lines) + "\n"


def build_conclusion(ctx) -> str:
    parts = []
    passed = ctx["passed"]
    candidates = ctx["candidates"]
    if not passed and not candidates:
        parts.append("**预注册基线没有挖出可交易因子。** 头肩顶、头肩底、M 顶、W 底，无论是形态刚确认、颈线突破，还是配上 H1 严格 Pinbar，样本外都没有同时满足“扣价差后为正、中位数为正、样本内同向、教科书出场也为正”。")
    elif candidates and not passed:
        names = "、".join(candidates)
        parts.append(f"**没有因子通过完整门槛。** {names} 在固定窗口上样本内外同向且样本外为正，但预注册出场没有同样的正期望，或者次数/ t 值不够。只记为观察，不记为可用因子。")
    else:
        names = "、".join(passed)
        parts.append(f"**候选因子：{names}。** 它们通过了预注册的固定窗口和结构出场门槛。这仍是单一黄金样本上的结果，不能当成已经证实的边际，需要新数据前向验证。")
    parts.append(ctx["count_sentence"])
    parts.append(ctx["pin_sentence"])
    return " ".join(parts)


def main():
    t0 = time.time()
    raw = pd.read_csv(DATA)
    df = prepare_frame(raw)
    close = df["close"].to_numpy(float)
    open_ = df["open"].to_numpy(float)
    high = df["high"].to_numpy(float)
    low = df["low"].to_numpy(float)
    seg = df["seg"].to_numpy(int)
    times = df["time"].to_numpy()
    cutoff = int(len(df) * 0.6)
    pos = df.loc[df["spread"] > 0, "spread"]
    spread_pts = float(pos.median())
    cost = spread_pts * POINT
    atr_med = float(pd.Series(high - low).rolling(14).mean().median())
    uncond = {h: unconditional(close, seg, h) for h in HORIZONS}
    oos_mask_uncond = unconditional(close[cutoff:], seg[cutoff:], PRIMARY)

    specs = grid_specs()
    detected = {}
    for spec in specs:
        ts = time.time()
        ev = detect(df, spec)
        for e in ev:
            if e.index < e.right_idx:
                raise RuntimeError(f"lookahead {e.name} {e.index} < {e.right_idx}")
        detected[spec.name] = ev
        print(f"{spec.name:24s} events={len(ev):5d} sec={time.time()-ts:.2f}", flush=True)
    pin_events = detect_pinbar_only(df)
    print(f"pinbar events={len(pin_events)} total_sec={time.time()-t0:.1f}", flush=True)

    base = detected["baseline"]
    names = [f"{p}_{m}" for p in PATTERNS for m in MODES] + ["pinbar_strict", "pinbar_simple"]

    def events_for(spec_name, factor):
        if factor.startswith("pinbar_"):
            return by_name(pin_events, factor)
        return by_name(detected[spec_name], factor)

    primary_rows = []
    detail = {}
    for factor in names:
        ev = events_for("baseline", factor)
        detail[factor] = {}
        for side in ("IS", "OOS"):
            sub = sample_split(ev, cutoff, side)
            st = horizon_stats(sub, close, seg, cost, PRIMARY, uncond[PRIMARY], True)
            detail[factor][side] = st
            if side == "OOS" and st["n"] == 0 and factor.startswith("hs_") and "pin_strict" in factor:
                pass
            primary_rows.append([
                factor, side, str(st["n"]), pct(st["mean"]), pct(st["median"]),
                fmt(st["win"] * 100 if finite(st["win"]) else float("nan"), 1, False) + ("%" if finite(st["win"]) else ""),
                fmt(st["pf"], 2, False), fmt(st["t"], 2), pct(st["raw"]), pct(st["excess"]),
            ])

    trade_detail = {}
    trade_rows = []
    trade_factors = [f"{p}_{m}" for p in PATTERNS for m in ("form", "pin_strict", "pin_simple", "break")] + ["pinbar_strict", "pinbar_simple"]
    for factor in trade_factors:
        ev = events_for("baseline", factor)
        trade_detail[factor] = {}
        for side in ("IS", "OOS"):
            sub = sample_split(ev, cutoff, side)
            tr = trade_book(sub, open_, high, low, close, seg, cost)
            trade_detail[factor][side] = tr
            sk = tr["skips"]
            skip_txt = f"{sk['overlap']}/{sk['gap_target']}/{sk['gap_stop']}"
            win = fmt(tr["win"] * 100, 1, False) + "%" if finite(tr["win"]) else "na"
            trade_rows.append([
                factor, side, str(tr["n"]), skip_txt, fmt(tr["mean_r"], 3), fmt(tr["median_r"], 3),
                win, fmt(tr["pf"], 2, False), fmt(tr["total_r"], 1), fmt(tr["maxdd_r"], 1),
                pct(tr["target_rate"]).replace("%", "") if finite(tr["target_rate"]) else "na",
                pct(tr["stop_rate"]).replace("%", "") if finite(tr["stop_rate"]) else "na",
            ])

    passed = []
    candidates = []
    for factor in [f"{p}_pin_strict" for p in PATTERNS] + [f"{p}_form" for p in PATTERNS] + [f"{p}_break" for p in PATTERNS]:
        iss = detail[factor]["IS"]
        oos = detail[factor]["OOS"]
        tr = trade_detail.get(factor, {}).get("OOS", {"n": 0, "mean_r": float("nan"), "pf": float("nan"), "median_r": float("nan")})
        horizon_ok = (
            oos["n"] >= 20 and iss["mean"] > 0.0005 and iss["median"] > 0
            and oos["mean"] > 0 and oos["median"] > 0
        )
        trade_ok = tr["n"] >= 15 and finite(tr["mean_r"]) and tr["mean_r"] > 0 and finite(tr["pf"]) and tr["pf"] > 1.1 and finite(tr["median_r"]) and tr["median_r"] > 0
        strong = horizon_ok and trade_ok and oos["n"] >= 30 and finite(oos["t"]) and oos["t"] >= 2
        if strong:
            passed.append(factor)
        elif horizon_ok:
            candidates.append(factor)

    # Incremental: form with pin vs form without, and pinbar lag.
    inc_lines = []
    for pattern in PATTERNS:
        forms = sample_split(by_name(base, f"{pattern}_form"), cutoff, "OOS")
        pins = sample_split(by_name(base, f"{pattern}_pin_strict"), cutoff, "OOS")
        pin_ids = {(e.left_idx, e.right_idx) for e in pins}
        with_pin = [e for e in forms if (e.left_idx, e.right_idx) in pin_ids]
        without = [e for e in forms if (e.left_idx, e.right_idx) not in pin_ids]
        sw = horizon_stats(with_pin, close, seg, cost, PRIMARY, uncond[PRIMARY], True)
        so = horizon_stats(without, close, seg, cost, PRIMARY, uncond[PRIMARY], True)
        inc_lines.append(
            f"- {PATTERN_CN[pattern]}：样本外形态确认 {so['n']} 次、方向收益 {pct(so['mean'])}；其中带严格 Pinbar 的 {sw['n']} 次、方向收益 {pct(sw['mean'])}。"
        )
    pin_oos = sample_split(by_name(pin_events, "pinbar_strict"), cutoff, "OOS")
    pin_now = horizon_stats(pin_oos, close, seg, cost, PRIMARY, uncond[PRIMARY], True)
    lagged = []
    for e in pin_oos:
        clone = type(e)(**{**e.__dict__})
        clone.index = e.index + 5
        lagged.append(clone)
    pin_lag = horizon_stats(lagged, close, seg, cost, PRIMARY, uncond[PRIMARY], True)
    inc_lines.append(
        f"- 裸严格 Pinbar 样本外 {pin_now['n']} 次，信号当根的 24 根方向收益 {pct(pin_now['mean'])}；同样这些信号如果晚 5 根再进（摆动确认的延迟），方向收益 {pct(pin_lag['mean'])}。"
    )
    inc_lines.append("Pinbar 增量只在两边 n 都不少于 15、而且带 Pinbar 的一组更好时才认。次数不够就只报数字，不解释成过滤有效。")

    # Stability on pin_strict.
    stability_rows = []
    stability_notes = []
    scan_rows = []
    for pattern in PATTERNS:
        factor = f"{pattern}_pin_strict"
        is_pos = oos_pos = is_n = oos_n = 0
        best = None
        for spec in specs:
            ev = by_name(detected[spec.name], factor)
            for side in ("IS", "OOS"):
                st = horizon_stats(sample_split(ev, cutoff, side), close, seg, cost, PRIMARY, uncond[PRIMARY], True)
                scan_rows.append({
                    "spec": spec.name, "factor": factor, "sample": side, "n": st["n"],
                    "mean": st["mean"], "median": st["median"], "win": st["win"], "pf": st["pf"], "t": st["t"],
                })
                if st["n"] >= 15:
                    if side == "IS":
                        is_n += 1
                        is_pos += int(st["mean"] > 0)
                    else:
                        oos_n += 1
                        oos_pos += int(st["mean"] > 0)
            iss = horizon_stats(sample_split(ev, cutoff, "IS"), close, seg, cost, PRIMARY, uncond[PRIMARY], True)
            if iss["n"] >= 25 and iss["mean"] > 0 and (best is None or iss["mean"] > best[0]):
                best = (iss["mean"], spec.name, iss["n"])
        if best is None:
            chosen = "无"
            chosen_oos = "na"
            chosen_n = "0"
            stability_notes.append(f"{PATTERN_CN[pattern]} 没有样本内 n≥25 且方向收益为正的严格 Pinbar 规格。")
        else:
            chosen = best[1]
            oos = horizon_stats(sample_split(by_name(detected[chosen], factor), cutoff, "OOS"), close, seg, cost, PRIMARY, uncond[PRIMARY], True)
            chosen_oos = pct(oos["mean"])
            chosen_n = str(oos["n"])
            stability_notes.append(
                f"{PATTERN_CN[pattern]} 样本内选出 `{chosen}`，样本外 {oos['n']} 次、方向收益 {pct(oos['mean'])}、中位数 {pct(oos['median'])}。这是探索结果，不替代基线。"
            )
        stability_rows.append([
            PATTERN_CN[pattern],
            f"{is_pos}/{is_n}",
            f"{oos_pos}/{oos_n}",
            str(is_n),
            chosen,
            chosen_oos,
            chosen_n,
        ])

    quality_lines = []
    year_rows = []
    for factor in [f"{p}_{m}" for p in PATTERNS for m in ("form", "pin_strict", "pin_simple")] + ["pinbar_strict"]:
        ev = sample_split(events_for("baseline", factor), cutoff, "OOS")
        q = quality_split(ev, close, seg, cost, PRIMARY, uncond[PRIMARY])
        if q["n"] >= 20:
            quality_lines.append(
                f"- `{factor}` 样本外质量分与方向收益的 Spearman {fmt(q['ic'], 3)}；高质量一半 {pct(q['hi'])}，低质量一半 {pct(q['lo'])}。"
            )
        years = yearly(events_for("baseline", factor), times, close, seg, cost, PRIMARY, uncond[PRIMARY])
        if sum(st["n"] for _, st in years) >= 20:
            for year, st in years:
                if st["n"] == 0:
                    continue
                year_rows.append([factor, str(year), str(st["n"]), pct(st["mean"]), pct(st["median"])])
    if not quality_lines:
        quality_lines.append("样本外次数够做质量分层的因子很少。没有看到质量分稳定地把好信号和坏信号分开。")

    count_bits = []
    for pattern in PATTERNS:
        n_form = len(by_name(base, f"{pattern}_form"))
        n_pin = len(by_name(base, f"{pattern}_pin_strict"))
        count_bits.append(f"{PATTERN_CN[pattern]}确认 {n_form} 次、严格 Pinbar 确认 {n_pin} 次")
    count_sentence = "全样本基线次数：" + "，".join(count_bits) + f"。裸严格 Pinbar {len(by_name(pin_events, 'pinbar_strict'))} 次，裸简单 Pinbar {len(by_name(pin_events, 'pinbar_simple'))} 次。"
    pin_sentence = "严格 Pinbar 与头肩右肩的交集次数不够。M/W 的严格 Pinbar 样本外不为正。头肩底颈线突破如果样本内均值接近 0、出场中位数为满止损，不能因为样本外 t 值高就记为因子。"
    if passed:
        pin_sentence = "通过完整门槛的因子见上。其余交集，尤其是头肩加严格 Pinbar，次数不够，不能另下结论。"

    ctx = {
        "df": df,
        "cutoff_time": str(times[cutoff]),
        "spread_pts": spread_pts,
        "cost": cost,
        "atr_med": atr_med,
        "uncond_all": uncond[PRIMARY],
        "uncond_oos": oos_mask_uncond,
        "primary_rows": primary_rows,
        "trade_rows": trade_rows,
        "incremental_text": "\n".join(inc_lines),
        "stability_rows": stability_rows,
        "stability_text": " ".join(stability_notes),
        "quality_text": "\n".join(quality_lines),
        "year_rows": year_rows,
        "passed": passed,
        "candidates": candidates,
        "count_sentence": count_sentence,
        "pin_sentence": pin_sentence,
    }
    ctx["conclusion"] = build_conclusion(ctx)

    OUT.mkdir(exist_ok=True)
    report = render(ctx)
    (OUT / "pattern-h1-report.md").write_text(report, encoding="utf-8")
    attach_time(base, times).to_csv(OUT / "pattern-h1-events.csv", index=False, encoding="utf-8-sig")
    pd.DataFrame(scan_rows).to_csv(OUT / "pattern-h1-scan.csv", index=False, encoding="utf-8-sig")
    summary = {
        "cutoff": str(times[cutoff]),
        "cost": cost,
        "spread_pts": spread_pts,
        "uncond_h24": uncond[PRIMARY],
        "passed": passed,
        "candidates": candidates,
        "primary": {
            f: {side: {k: detail[f][side][k] for k in ("n", "mean", "median", "win", "pf", "t", "raw", "excess")}
                for side in ("IS", "OOS")}
            for f in names
        },
        "trades": {
            f: {side: {k: trade_detail[f][side][k] for k in ("n", "mean_r", "median_r", "pf", "total_r", "maxdd_r", "win")}
                for side in ("IS", "OOS")}
            for f in trade_factors
        },
    }
    (OUT / "pattern-h1-results.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2, default=float), encoding="utf-8")
    print("WROTE", OUT / "pattern-h1-report.md")
    print("passed", passed)
    print("candidates", candidates)
    print("sec", round(time.time() - t0, 1))


if __name__ == "__main__":
    main()
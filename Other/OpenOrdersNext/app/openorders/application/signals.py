# -*- coding: utf-8 -*-
"""
AI 信号:生成(因子面板 -> 大模型 -> 硬闸门 -> 入台账)、回验、统计。

闸门(模型外硬规则,来自 2026-11-20 信号模式设计稿):
  - confidence < 0.60 -> rejected
  - 盈亏比 < 1.5 -> rejected
  - quality < 2 -> rejected
被拒信号也入台账(状态 rejected),但不计入胜率统计。

回验口径:信号产生后的 K 线逐根走,先触止损判 loss、先触止盈判 win
(同一根同时触及按 loss 的保守口径);超过 expiry_bars 根未触及判 expired。
胜率按 confidence 分桶统计(0.6-0.7 / 0.7-0.8 / 0.8-0.9 / 0.9-1.0)。
"""

from __future__ import annotations

import json

from ..infrastructure import llm_client as llm
from ..infrastructure.persistence import db, sidecar
from .factors import factor_panel

MIN_CONFIDENCE = 0.60
MIN_RR = 1.5
MIN_QUALITY = 2
EXPIRY_BARS = 50


def _insert_signal(conn, fields: dict) -> int:
    cur = conn.execute(
        "INSERT INTO signals (created_at, symbol, timeframe, bar_time, direction,"
        " entry, stop_loss, take_profit, confidence, regime, quality, reason,"
        " factors_json, source, status) VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
        (db.now_str(), fields["symbol"], fields["timeframe"], fields.get("bar_time", ""),
         fields["direction"], fields["entry"], fields["stop_loss"],
         fields["take_profit"], fields.get("confidence", 0.0),
         fields.get("regime", ""), fields.get("quality", 0),
         fields.get("reason", ""), fields.get("factors_json", "{}"),
         fields.get("source", ""), fields.get("status", "pending")))
    conn.commit()
    return int(cur.lastrowid)


def create_signal(symbol: str, timeframe: str, bar_time: str, direction: int,
                  entry: float, stop_loss: float, take_profit: float,
                  confidence: float = 0.0, regime: str = "", quality: int = 0,
                  reason: str = "", factors: dict | None = None,
                  source: str = "manual") -> dict:
    """手动录入一条信号(不过闸门,直接 pending),返回台账行。"""
    conn = sidecar.connect()
    try:
        sid = _insert_signal(conn, {
            "symbol": symbol, "timeframe": timeframe, "bar_time": bar_time,
            "direction": direction, "entry": entry, "stop_loss": stop_loss,
            "take_profit": take_profit, "confidence": confidence,
            "regime": regime, "quality": quality, "reason": reason,
            "factors_json": json.dumps(factors or {}, ensure_ascii=False),
            "source": source, "status": "pending",
        })
        row = conn.execute("SELECT * FROM signals WHERE id=?", (sid,)).fetchone()
        return dict(row)
    finally:
        conn.close()


def generate(symbol: str, timeframe: str, bars: list[dict],
             provider: dict | None, source: str) -> dict:
    """
    bars 为已收盘 K 线(正序,含 time 字段)。
    provider 为 None 时只返回因子面板(不生成信号)。
    """
    panel = factor_panel(bars)
    bar_time = str(bars[-1]["time"]) if bars else ""
    if provider is None:
        return {"panel": panel, "signal": None,
                "note": "未配置 AI 供应方,只返回因子面板"}

    recent = bars[-20:]
    bars_text = "\n".join(
        f"{b['time']} O{b['open']} H{b['high']} L{b['low']} C{b['close']}"
        for b in recent)
    user_prompt = (
        f"品种:{symbol} 周期:{timeframe}\n"
        f"因子面板:{json.dumps(panel, ensure_ascii=False)}\n"
        f"最近20根已收盘K线:\n{bars_text}\n"
        "请按系统提示的 JSON 结构输出信号。")
    raw = llm.chat(provider["base_url"], provider["api_key"], provider["model"],
                   llm.SIGNAL_SYSTEM_PROMPT, user_prompt)
    parsed = llm.parse_signal_json(raw)

    direction_text = str(parsed.get("direction", "none")).lower()
    direction = {"long": 1, "short": -1}.get(direction_text, 0)
    entry = float(parsed.get("entry") or panel["last_close"])
    stop_loss = float(parsed.get("stop_loss") or 0)
    take_profit = float(parsed.get("take_profit") or 0)
    confidence = float(parsed.get("confidence") or 0)
    quality = int(parsed.get("quality") or 0)
    regime = str(parsed.get("regime") or "")
    reason = str(parsed.get("reason") or "")

    status = "pending"
    gate_notes: list[str] = []
    if direction == 0 or stop_loss <= 0 or take_profit <= 0:
        status = "rejected"
        gate_notes.append("模型未给出有效方向/止损/止盈")
    else:
        risk = abs(entry - stop_loss)
        reward = abs(take_profit - entry)
        rr = reward / risk if risk > 0 else 0.0
        if confidence < MIN_CONFIDENCE:
            status = "rejected"
            gate_notes.append(f"置信度 {confidence:.2f} < {MIN_CONFIDENCE}")
        if rr < MIN_RR:
            status = "rejected"
            gate_notes.append(f"盈亏比 {rr:.2f} < {MIN_RR}")
        if quality < MIN_QUALITY:
            status = "rejected"
            gate_notes.append(f"质量 {quality} < {MIN_QUALITY}")
    if gate_notes:
        reason = (reason + " | 闸门:" + ";".join(gate_notes))[:500]

    conn = sidecar.connect()
    try:
        sid = _insert_signal(conn, {
            "symbol": symbol, "timeframe": timeframe, "bar_time": bar_time,
            "direction": direction if direction != 0 else 1,
            "entry": entry, "stop_loss": stop_loss, "take_profit": take_profit,
            "confidence": confidence, "regime": regime, "quality": quality,
            "reason": reason,
            "factors_json": json.dumps(panel, ensure_ascii=False),
            "source": source, "status": status,
        })
        row = conn.execute("SELECT * FROM signals WHERE id=?", (sid,)).fetchone()
        return {"panel": panel, "signal": dict(row), "raw": raw}
    finally:
        conn.close()


def run_verdicts(symbol: str, bars: list[dict],
                 expiry_bars: int = EXPIRY_BARS) -> dict:
    """对某品种所有 pending 信号做回验。bars 正序且 time 为字符串可比较。"""
    conn = sidecar.connect()
    updated = 0
    try:
        rows = conn.execute(
            "SELECT * FROM signals WHERE symbol=? AND status='pending'",
            (symbol,)).fetchall()
        times = [str(b["time"]) for b in bars]
        for row in rows:
            start = next((i for i, t in enumerate(times) if t > row["bar_time"]),
                         None)
            if start is None:
                continue
            direction = row["direction"]
            entry, sl, tp = row["entry"], row["stop_loss"], row["take_profit"]
            outcome, exit_price = None, None
            window = bars[start:start + expiry_bars]
            for b in window:
                if direction > 0:
                    if b["low"] <= sl:
                        outcome, exit_price = "loss", sl
                        break
                    if b["high"] >= tp:
                        outcome, exit_price = "win", tp
                        break
                else:
                    if b["high"] >= sl:
                        outcome, exit_price = "loss", sl
                        break
                    if b["low"] <= tp:
                        outcome, exit_price = "win", tp
                        break
            if outcome is None:
                if len(window) >= expiry_bars:
                    outcome = "expired"
                    exit_price = window[-1]["close"]
                else:
                    continue
            risk = abs(entry - sl)
            r_mult = ((exit_price - entry) * direction / risk) if risk > 0 else 0.0
            conn.execute(
                "UPDATE signals SET status=?, exit_price=?, r_multiple=?,"
                " verdict_at=? WHERE id=?",
                (outcome, exit_price, round(r_mult, 3), db.now_str(), row["id"]))
            updated += 1
        conn.commit()
        return {"checked": len(rows), "updated": updated}
    finally:
        conn.close()


def stats() -> dict:
    conn = sidecar.connect()
    try:
        rows = conn.execute(
            "SELECT confidence, status, r_multiple FROM signals"
            " WHERE status IN ('win','loss')").fetchall()
    finally:
        conn.close()
    buckets: dict[str, dict] = {}
    for lo, hi in [(0.6, 0.7), (0.7, 0.8), (0.8, 0.9), (0.9, 1.01)]:
        key = f"{lo:.1f}-{min(hi, 1.0):.1f}"
        in_bucket = [r for r in rows if lo <= r["confidence"] < hi]
        wins = [r for r in in_bucket if r["status"] == "win"]
        buckets[key] = {
            "n": len(in_bucket),
            "wins": len(wins),
            "win_rate": round(len(wins) / len(in_bucket), 4) if in_bucket else None,
            "avg_r": round(sum(r["r_multiple"] or 0 for r in in_bucket)
                           / len(in_bucket), 3) if in_bucket else None,
        }
    return buckets

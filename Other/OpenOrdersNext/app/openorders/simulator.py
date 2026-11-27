# -*- coding: utf-8 -*-
"""
离线模拟 —— 用历史 K 线(CSV)逐根回放策略引擎,验证逻辑与参数。

口径(写明,避免误读):
  - 信号在 K 线收盘时判定(只用已收盘数据),下一根 K 线开盘价成交。
  - 所有条件都用 CSV 本身周期的 K 线判定;实盘时各条件用各自周期,
    混周期策略的模拟结果只是近似。
  - 同一根 K 线内同时触及止损和止盈时,按先止损的保守口径出场。
  - 开移动止损时:先用本根最高/最低价更新最优价与止损,再判是否触及,
    根内顺序仍是近似 —— 精确结论必须用 tick 数据(见 trailing demo 说明)。
  - 逆势加仓:收盘价逆向达到 StartPoint 后启动,之后每再逆向 Interval
    点加一笔,最多 MaxAddPositionCount 笔;每笔独立止损止盈。
  - CloseReverseOrder:策略触发时先平掉所有反方向持仓再开仓。

CSV 格式:表头 time,open,high,low,close(可带 tick_volume/spread,忽略)。
盈亏按 XAUUSD 合约规模 100 盎司/手计算;点值 point=0.01。
"""

from __future__ import annotations

import csv
import json
from dataclasses import dataclass, field

from .domain.engine import Engine, compute_lots, sl_tp_prices
from .domain.models import StrategySummary
from .domain.trailing import TrailingStop

POINT = 0.01
CONTRACT_SIZE = 100.0


def load_csv(path: str) -> list[dict]:
    bars: list[dict] = []
    with open(path, "r", encoding="utf-8-sig") as f:
        reader = csv.DictReader(f)
        for row in reader:
            bars.append({
                "time": row["time"],
                "open": float(row["open"]),
                "high": float(row["high"]),
                "low": float(row["low"]),
                "close": float(row["close"]),
            })
    bars.sort(key=lambda b: b["time"])
    return bars


@dataclass
class SimPosition:
    strategy_id: int
    direction: int
    entry: float
    lots: float
    sl: float
    tp: float
    open_time: str
    trailing: TrailingStop | None = None
    adds_done: int = 0
    last_add_price: float = 0.0


@dataclass
class Trade:
    strategy_id: int
    direction: int
    entry: float
    exit: float
    lots: float
    pnl: float
    open_time: str
    close_time: str
    reason: str


@dataclass
class SimResult:
    trades: list[Trade] = field(default_factory=list)
    final_balance: float = 0.0
    equity_curve: list[float] = field(default_factory=list)

    def summary(self) -> dict:
        wins = [t for t in self.trades if t.pnl > 0]
        losses = [t for t in self.trades if t.pnl <= 0]
        gross_win = sum(t.pnl for t in wins)
        gross_loss = -sum(t.pnl for t in losses)
        peak = -1e18
        max_dd = 0.0
        for v in self.equity_curve:
            peak = max(peak, v)
            max_dd = min(max_dd, v - peak)
        return {
            "trades": len(self.trades),
            "wins": len(wins),
            "win_rate": round(len(wins) / len(self.trades), 4) if self.trades else 0.0,
            "profit_factor": round(gross_win / gross_loss, 3) if gross_loss > 0 else None,
            "net_pnl": round(sum(t.pnl for t in self.trades), 2),
            "max_drawdown": round(max_dd, 2),
            "final_balance": round(self.final_balance, 2),
        }


def run_simulation(summary: StrategySummary, bars: list[dict],
                   start_balance: float = 10000.0,
                   use_trailing: bool = False,
                   warmup: int = 60) -> SimResult:
    engine = Engine(summary)
    balance = start_balance
    result = SimResult(final_balance=start_balance)
    positions: list[SimPosition] = []
    strategies = {s.id: s for s in summary.strategies}

    def close(pos: SimPosition, price: float, when: str, reason: str) -> None:
        nonlocal balance
        pnl = (price - pos.entry) * pos.direction * pos.lots * CONTRACT_SIZE
        balance += pnl
        result.trades.append(Trade(pos.strategy_id, pos.direction, pos.entry,
                                   price, pos.lots, round(pnl, 2),
                                   pos.open_time, when, reason))

    for i in range(warmup, len(bars) - 1):
        bar = bars[i]
        nxt = bars[i + 1]

        # ---- 持仓管理:止损/止盈/移动止损 ----
        for pos in list(positions):
            exit_price = None
            reason = ""
            if use_trailing and pos.trailing is not None:
                extreme = bar["high"] if pos.direction > 0 else bar["low"]
                _, new_sl = pos.trailing.on_price(extreme)
                if new_sl is not None:
                    pos.sl = new_sl
            if pos.direction > 0:
                if pos.sl and bar["low"] <= pos.sl:
                    exit_price, reason = pos.sl, "sl"
                elif pos.tp and bar["high"] >= pos.tp:
                    exit_price, reason = pos.tp, "tp"
            else:
                if pos.sl and bar["high"] >= pos.sl:
                    exit_price, reason = pos.sl, "sl"
                elif pos.tp and bar["low"] <= pos.tp:
                    exit_price, reason = pos.tp, "tp"
            if exit_price is not None:
                close(pos, exit_price, str(bar["time"]), reason)
                positions.remove(pos)

        # ---- 逆势加仓(收盘判定,下一根开盘执行) ----
        for pos in list(positions):
            strategy = strategies.get(pos.strategy_id)
            if strategy is None:
                continue
            rule = strategy.position_against_trend
            if not rule.is_active:
                rule = summary.add_position_against_trend
            if not rule.is_active or pos.adds_done >= rule.max_count:
                continue
            adverse = (pos.entry - bar["close"]) * pos.direction / POINT
            base_price = pos.last_add_price or pos.entry
            step_adverse = (base_price - bar["close"]) * pos.direction / POINT
            if adverse >= rule.start_point and step_adverse >= (
                    rule.interval if pos.adds_done else 0):
                sl, tp = sl_tp_prices(pos.direction, nxt["open"],
                                      summary.stop_loss_point,
                                      summary.profit_point, POINT)
                add = SimPosition(pos.strategy_id, pos.direction, nxt["open"],
                                  pos.lots, sl, tp, str(nxt["time"]),
                                  TrailingStop(nxt["open"], pos.direction)
                                  if use_trailing else None,
                                  adds_done=pos.adds_done + 1,
                                  last_add_price=nxt["open"])
                positions.append(add)
                pos.adds_done += 1
                pos.last_add_price = nxt["open"]

        # ---- 信号判定(最近 300 根已收盘 K 线;指标在窗口内收敛,
        # 与实盘 runner 拉 500 根同理,避免全量重算的 O(n^2) 开销) ----
        closed = bars[max(0, i + 1 - 300): i + 1]
        bars_by_tf: dict[int, list[dict]] = {}
        for s in summary.strategies:
            for group in (s.macd_cross, s.macd_zero, s.rsi_break,
                          s.ma_cross, s.ma_arrange):
                for c in group:
                    bars_by_tf[c.timeframe] = closed
        for sig in engine.evaluate(bars_by_tf):
            strategy = strategies[sig.strategy_id]
            # 同策略同时只持一仓
            if any(p.strategy_id == sig.strategy_id for p in positions):
                continue
            if strategy.close_reverse_order:
                for pos in list(positions):
                    if pos.direction != sig.direction:
                        close(pos, nxt["open"], str(nxt["time"]), "reverse")
                        positions.remove(pos)
            sl_dist = summary.stop_loss_point * POINT
            lots = compute_lots(strategy.position_set, balance,
                                sl_dist, CONTRACT_SIZE)
            sl, tp = sl_tp_prices(sig.direction, nxt["open"],
                                  summary.stop_loss_point,
                                  summary.profit_point, POINT)
            positions.append(SimPosition(
                sig.strategy_id, sig.direction, nxt["open"], lots, sl, tp,
                str(nxt["time"]),
                TrailingStop(nxt["open"], sig.direction) if use_trailing else None))

        # 权益曲线(按收盘价盯市)
        equity = balance + sum(
            (bar["close"] - p.entry) * p.direction * p.lots * CONTRACT_SIZE
            for p in positions)
        result.equity_curve.append(equity)

    # 收尾:未平仓按最后收盘价平掉
    if bars:
        last = bars[-1]
        for pos in list(positions):
            close(pos, last["close"], str(last["time"]), "end")
    result.final_balance = balance
    return result


def main() -> None:
    import argparse

    parser = argparse.ArgumentParser(description="openorders 离线模拟")
    parser.add_argument("--config", required=True, help="策略配置 JSON(旧格式)")
    parser.add_argument("--csv", required=True, help="历史 K 线 CSV")
    parser.add_argument("--balance", type=float, default=10000.0)
    parser.add_argument("--trailing", action="store_true", help="启用四档移动止损")
    parser.add_argument("--out", default="", help="把交易明细写到这个 JSON 文件")
    args = parser.parse_args()

    summary = StrategySummary.load(args.config)
    bars = load_csv(args.csv)
    result = run_simulation(summary, bars, args.balance, args.trailing)
    print(json.dumps(result.summary(), ensure_ascii=False, indent=2))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as f:
            json.dump([t.__dict__ for t in result.trades], f,
                      ensure_ascii=False, indent=2)
        print(f"交易明细已写入 {args.out}")


if __name__ == "__main__":
    main()

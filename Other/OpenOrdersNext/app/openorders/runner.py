# -*- coding: utf-8 -*-
"""
实盘/前向主循环(Windows + MT5 终端;默认 dry-run,只打印不下单)。

流程:
  - 每 poll 秒轮询一次;任一相关周期出现新的已收盘 K 线时,拉取各周期
    K 线跑策略引擎,命中的信号按"同策略只持一仓"规则开仓。
  - CloseReverseOrder 的策略触发时,先平掉本系统 magic 的反方向持仓。
  - --trailing 时,每轮用最新价喂移动止损引擎,有更优止损就改单。
  - 逆势加仓规则启用时,按 StartPoint/Interval/MaxCount 逐笔加仓。
  - 本系统持仓用 magic = magic_base + 策略 Id 标记,与手动单/其他 EA 隔离。

注意:移动止损与加仓的运行状态只在内存中;进程重启后移动止损按持仓
开仓价重建(最优价从当前价重新累计,偏保守),不会把已有止损改差。

用法:
  python -m openorders.runner --config XAUUSDConfig.json --symbol XAUUSD
  python -m openorders.runner --config XAUUSDConfig.json --symbol XAUUSD --send --trailing
"""

from __future__ import annotations

import argparse
import time
from datetime import datetime

from .domain.engine import Engine, compute_lots, sl_tp_prices
from .infrastructure.mt5_gateway import Mt5Gateway
from .domain.models import StrategySummary
from .domain.trailing import TrailingStop

MAGIC_BASE = 881000
BARS_TO_FETCH = 500


def log(msg: str) -> None:
    print(f"[{datetime.now().strftime('%Y-%m-%d %H:%M:%S')}] {msg}", flush=True)


class Runner:
    def __init__(self, summary: StrategySummary, gateway: Mt5Gateway,
                 send: bool, use_trailing: bool, magic_base: int = MAGIC_BASE):
        self.summary = summary
        self.engine = Engine(summary)
        self.gw = gateway
        self.send = send
        self.use_trailing = use_trailing
        self.magic_base = magic_base
        self.last_bar_time: dict[int, int] = {}
        self.trailing_states: dict[int, TrailingStop] = {}
        self.add_state: dict[int, dict] = {}  # strategy_id -> {count,last_price}
        self.timeframes = self._collect_timeframes()
        self.strategies = {s.id: s for s in summary.strategies}

    def _collect_timeframes(self) -> set[int]:
        tfs: set[int] = set()
        for s in self.summary.strategies:
            if not s.is_active:
                continue
            for group in (s.macd_cross, s.macd_zero, s.rsi_break,
                          s.ma_cross, s.ma_arrange):
                for c in group:
                    if c.is_active:
                        tfs.add(c.timeframe)
        return tfs or {16385}

    def magic_of(self, strategy_id: int) -> int:
        return self.magic_base + strategy_id

    def our_positions(self) -> list[dict]:
        base = self.magic_base
        return [p for p in self.gw.positions()
                if base <= p["magic"] < base + 10000]

    # ---------------- 信号执行 ----------------

    def act_on_signal(self, sig, info: dict, balance: float) -> None:
        strategy = self.strategies[sig.strategy_id]
        magic = self.magic_of(sig.strategy_id)
        ours = self.our_positions()
        if any(p["magic"] == magic for p in ours):
            log(f"策略 {sig.strategy_id} 已有持仓,跳过信号")
            return
        if strategy.close_reverse_order:
            for p in ours:
                if p["direction"] != sig.direction:
                    log(f"反向平仓 ticket {p['ticket']} @ {p['price_current']}")
                    if self.send:
                        log(f"  平仓结果:{self.gw.close_position(p['ticket'])}")
        tick = self.gw.tick()
        entry = tick["ask"] if sig.direction > 0 else tick["bid"]
        point = info["point"]
        lots = compute_lots(strategy.position_set, balance,
                            self.summary.stop_loss_point * point,
                            info["contract_size"])
        # 按品种步长/上下限修正手数
        step = info["volume_step"] or 0.01
        lots = max(info["volume_min"], min(info["volume_max"],
                                            round(lots / step) * step))
        sl, tp = sl_tp_prices(sig.direction, entry,
                              self.summary.stop_loss_point,
                              self.summary.profit_point, point)
        digits = info["digits"]
        log(f"信号 策略{sig.strategy_id}「{sig.strategy_name}」 "
            f"{'多' if sig.direction > 0 else '空'} {lots:.2f}手 "
            f"@ {entry:.2f} SL {sl:.2f} TP {tp:.2f} 命中:{';'.join(sig.reasons)}")
        if self.send:
            r = self.gw.market_order(sig.direction, lots, round(sl, digits),
                                     round(tp, digits), magic=magic,
                                     comment=f"openorders:{sig.strategy_id}")
            log(f"  下单结果:{r}")
        else:
            log("  [dry-run] 未发送")

    # ---------------- 移动止损管理 ----------------

    def manage_trailing(self, info: dict) -> None:
        if not self.use_trailing:
            return
        tick = self.gw.tick()
        for p in self.our_positions():
            state = self.trailing_states.get(p["ticket"])
            if state is None:
                state = TrailingStop(entry=p["price_open"],
                                     direction=p["direction"])
                if p["sl"] and (p["sl"] - state.stop_loss) * p["direction"] > 0:
                    state.stop_loss = p["sl"]
                self.trailing_states[p["ticket"]] = state
            price = tick["bid"] if p["direction"] > 0 else tick["ask"]
            _, new_sl = state.on_price(price)
            if new_sl is not None and (
                    not p["sl"] or (new_sl - p["sl"]) * p["direction"] > 0):
                new_sl = round(new_sl, info["digits"])
                log(f"移动止损 ticket {p['ticket']} -> {new_sl}")
                if self.send:
                    log(f"  改单结果:{self.gw.modify_sltp(p['ticket'], new_sl, p['tp'])}")
        open_tickets = {p["ticket"] for p in self.our_positions()}
        for t in list(self.trailing_states):
            if t not in open_tickets:
                del self.trailing_states[t]

    # ---------------- 逆势加仓管理 ----------------

    def manage_add_positions(self, info: dict) -> None:
        tick = self.gw.tick()
        point = info["point"]
        ours = self.our_positions()
        for strategy in self.summary.strategies:
            rule = strategy.position_against_trend
            if not rule.is_active:
                rule = self.summary.add_position_against_trend
            magic = self.magic_of(strategy.id)
            mine = [p for p in ours if p["magic"] == magic]
            if not mine:
                self.add_state.pop(strategy.id, None)
                continue
            if not rule.is_active:
                continue
            state = self.add_state.setdefault(
                strategy.id, {"count": 0, "last_price": mine[0]["price_open"]})
            if state["count"] >= rule.max_count:
                continue
            first = mine[0]
            price = tick["bid"] if first["direction"] > 0 else tick["ask"]
            adverse = (first["price_open"] - price) * first["direction"] / point
            step_adverse = (state["last_price"] - price) * first["direction"] / point
            need = rule.start_point if state["count"] == 0 else rule.interval
            if adverse >= rule.start_point and step_adverse >= (
                    0 if state["count"] == 0 else rule.interval):
                entry = tick["ask"] if first["direction"] > 0 else tick["bid"]
                sl, tp = sl_tp_prices(first["direction"], entry,
                                      self.summary.stop_loss_point,
                                      self.summary.profit_point, point)
                log(f"逆势加仓 策略{strategy.id} 第 {state['count'] + 1} 笔 "
                    f"{first['volume']:.2f}手 @ {entry:.2f}")
                if self.send:
                    r = self.gw.market_order(first["direction"], first["volume"],
                                             round(sl, info["digits"]),
                                             round(tp, info["digits"]),
                                             magic=magic,
                                             comment=f"openorders:{strategy.id}:add")
                    log(f"  加仓结果:{r}")
                state["count"] += 1
                state["last_price"] = entry

    # ---------------- 主循环 ----------------

    def step(self) -> None:
        info = self.gw.symbol_info()
        changed = False
        for tf in self.timeframes:
            t = self.gw.last_bar_time(tf)
            if t is not None and self.last_bar_time.get(tf) != t:
                self.last_bar_time[tf] = t
                changed = True
        if changed:
            bars_by_tf = {tf: self.gw.closed_bars(tf, BARS_TO_FETCH)
                          for tf in self.timeframes}
            account = self.gw.account()
            for sig in self.engine.evaluate(bars_by_tf):
                self.act_on_signal(sig, info, account["balance"])
        self.manage_trailing(info)
        self.manage_add_positions(info)

    def run(self, poll_seconds: float = 2.0) -> None:
        log(f"启动:品种 {self.gw.symbol},周期 {sorted(self.timeframes)},"
            f"模式 {'真实下单' if self.send else 'dry-run'},"
            f"移动止损 {'开' if self.use_trailing else '关'}")
        while True:
            try:
                self.step()
            except Exception as e:  # 单轮异常不退出,记录后继续
                log(f"本轮异常:{e}")
            self.gw.wait_seconds(poll_seconds)


def main() -> None:
    parser = argparse.ArgumentParser(description="openorders 实盘/前向主循环")
    parser.add_argument("--config", required=True)
    parser.add_argument("--symbol", default="XAUUSD")
    parser.add_argument("--send", action="store_true", help="真实下单(默认 dry-run)")
    parser.add_argument("--trailing", action="store_true", help="启用四档移动止损")
    parser.add_argument("--poll", type=float, default=2.0)
    parser.add_argument("--magic-base", type=int, default=MAGIC_BASE)
    args = parser.parse_args()

    summary = StrategySummary.load(args.config)
    gateway = Mt5Gateway(args.symbol)
    gateway.connect()
    try:
        Runner(summary, gateway, args.send, args.trailing,
               args.magic_base).run(args.poll)
    except KeyboardInterrupt:
        log("已停止")
    finally:
        gateway.shutdown()


if __name__ == "__main__":
    main()

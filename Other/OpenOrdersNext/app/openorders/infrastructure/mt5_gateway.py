# -*- coding: utf-8 -*-
"""
MT5 网关 —— 对 MetaTrader5 官方 Python 库的薄封装。

前提(硬限制,不是本代码的问题):
  - MetaTrader5 库仅支持 Windows,且必须与一个已登录的 MT5 终端同机运行。
  - 一个进程绑定一个终端;多终端要多进程。

本模块只负责:连接、取已收盘 K 线/最新 tick、账户、持仓、
市价开仓、平仓、改 SL/TP、按品种+方向批量改 SL/TP
(旧系统里要 EA 侧 /api/SetBatchTpSl 才能做的事,这里直接实现)。
交易函数都返回结果字典(retcode/comment),由调用方判断成败。
"""

from __future__ import annotations

import os
import time

# MT5 周期枚举 -> 库常量名(避免在模块顶层就 import 库,Linux 上也能导入本文件)
_TF_NAMES = {
    1: "TIMEFRAME_M1", 2: "TIMEFRAME_M2", 3: "TIMEFRAME_M3", 4: "TIMEFRAME_M4",
    5: "TIMEFRAME_M5", 6: "TIMEFRAME_M6", 10: "TIMEFRAME_M10", 12: "TIMEFRAME_M12",
    15: "TIMEFRAME_M15", 20: "TIMEFRAME_M20", 30: "TIMEFRAME_M30",
    16385: "TIMEFRAME_H1", 16386: "TIMEFRAME_H2", 16387: "TIMEFRAME_H3",
    16388: "TIMEFRAME_H4", 16390: "TIMEFRAME_H6", 16392: "TIMEFRAME_H8",
    16396: "TIMEFRAME_H12", 16408: "TIMEFRAME_D1", 32769: "TIMEFRAME_W1",
    49153: "TIMEFRAME_MN1",
}


def _load_mt5():
    try:
        import MetaTrader5 as mt5
    except ImportError as e:
        raise RuntimeError(
            "未安装 MetaTrader5 库(仅 Windows 可用):pip install MetaTrader5,"
            f"且本机需有已登录的 MT5 终端(原始错误:{e})") from e
    return mt5


class Mt5Gateway:
    """单个品种的 MT5 连接封装。"""

    def __init__(self, symbol: str):
        self.mt5 = _load_mt5()
        self.symbol = symbol

    # ---------------- 连接 ----------------

    def connect(self, **kwargs) -> None:
        # 服务进程(会话 0)自动发现不到桌面会话里的终端,安装脚本会把
        # terminal64.exe 的完整路径写进 OPENORDERS_MT5_TERMINAL_PATH,
        # 这里显式传给 initialize(path=...),不再靠自动发现。
        if "path" not in kwargs:
            env_path = os.environ.get("OPENORDERS_MT5_TERMINAL_PATH")
            if env_path:
                kwargs["path"] = env_path
        if not self.mt5.initialize(**kwargs):
            raise RuntimeError(f"MT5 初始化失败:{self.mt5.last_error()}")
        if not self.mt5.symbol_select(self.symbol, True):
            raise RuntimeError(f"品种 {self.symbol} 无法加入 Market Watch")

    def shutdown(self) -> None:
        self.mt5.shutdown()

    # ---------------- 行情 ----------------

    def symbol_info(self) -> dict:
        info = self.mt5.symbol_info(self.symbol)
        if info is None:
            raise RuntimeError(f"取不到品种信息:{self.symbol}")
        return {
            "point": info.point,
            "digits": info.digits,
            "contract_size": info.trade_contract_size,
            "volume_min": info.volume_min,
            "volume_max": info.volume_max,
            "volume_step": info.volume_step,
            "stops_level": info.trade_stops_level,
        }

    def tick(self) -> dict:
        t = self.mt5.symbol_info_tick(self.symbol)
        if t is None:
            raise RuntimeError(f"取不到 tick:{self.symbol}")
        return {"bid": t.bid, "ask": t.ask, "time": t.time}

    def closed_bars(self, timeframe: int, count: int) -> list[dict]:
        """
        取最近 count 根【已收盘】K 线(正序,最旧在前)。
        copy_rates_from_pos 的 start_pos=1 表示从上一根已收盘 K 线开始。
        """
        tf_const = getattr(self.mt5, _TF_NAMES[timeframe])
        rates = self.mt5.copy_rates_from_pos(self.symbol, tf_const, 1, count)
        if rates is None:
            return []
        return [
            {"time": int(r["time"]), "open": float(r["open"]),
             "high": float(r["high"]), "low": float(r["low"]),
             "close": float(r["close"]), "tick_volume": int(r["tick_volume"])}
            for r in rates
        ]

    def last_bar_time(self, timeframe: int) -> int | None:
        bars = self.closed_bars(timeframe, 1)
        return bars[-1]["time"] if bars else None

    # ---------------- 账户与持仓 ----------------

    def account(self) -> dict:
        a = self.mt5.account_info()
        if a is None:
            raise RuntimeError("取不到账户信息")
        return {"login": a.login, "balance": a.balance, "equity": a.equity,
                "margin_free": a.margin_free, "server": a.server}

    def positions(self, magic: int | None = None) -> list[dict]:
        rows = self.mt5.positions_get(symbol=self.symbol) or []
        out = []
        for p in rows:
            if magic is not None and p.magic != magic:
                continue
            out.append({
                "ticket": p.ticket,
                "direction": 1 if p.type == self.mt5.POSITION_TYPE_BUY else -1,
                "volume": p.volume, "price_open": p.price_open,
                "price_current": p.price_current, "sl": p.sl, "tp": p.tp,
                "profit": p.profit, "magic": p.magic, "comment": p.comment,
            })
        return out

    # ---------------- 交易 ----------------

    def market_order(self, direction: int, volume: float, sl: float = 0.0,
                     tp: float = 0.0, magic: int = 0,
                     comment: str = "") -> dict:
        tick = self.tick()
        price = tick["ask"] if direction > 0 else tick["bid"]
        request = {
            "action": self.mt5.TRADE_ACTION_DEAL,
            "symbol": self.symbol,
            "volume": volume,
            "type": (self.mt5.ORDER_TYPE_BUY if direction > 0
                     else self.mt5.ORDER_TYPE_SELL),
            "price": price,
            "sl": sl,
            "tp": tp,
            "magic": magic,
            "comment": comment,
            "type_time": self.mt5.ORDER_TIME_GTC,
            "type_filling": self.mt5.ORDER_FILLING_IOC,
        }
        result = self.mt5.order_send(request)
        if result is None:
            return {"retcode": None, "comment": "no result", "order": 0,
                    "price": price}
        return {"retcode": result.retcode, "comment": result.comment,
                "order": result.order, "price": price}

    def close_position(self, ticket: int) -> dict:
        rows = self.mt5.positions_get(ticket=ticket) or []
        if not rows:
            return {"retcode": None, "comment": "position not found"}
        p = rows[0]
        tick = self.tick()
        is_buy = p.type == self.mt5.POSITION_TYPE_BUY
        request = {
            "action": self.mt5.TRADE_ACTION_DEAL,
            "symbol": self.symbol,
            "volume": p.volume,
            "type": (self.mt5.ORDER_TYPE_SELL if is_buy
                     else self.mt5.ORDER_TYPE_BUY),
            "position": ticket,
            "price": tick["bid"] if is_buy else tick["ask"],
            "magic": p.magic,
            "comment": "openorders close",
            "type_time": self.mt5.ORDER_TIME_GTC,
            "type_filling": self.mt5.ORDER_FILLING_IOC,
        }
        result = self.mt5.order_send(request)
        if result is None:
            return {"retcode": None, "comment": "no result"}
        return {"retcode": result.retcode, "comment": result.comment}

    def modify_sltp(self, ticket: int, sl: float, tp: float) -> dict:
        request = {
            "action": self.mt5.TRADE_ACTION_SLTP,
            "symbol": self.symbol,
            "position": ticket,
            "sl": sl,
            "tp": tp,
        }
        result = self.mt5.order_send(request)
        if result is None:
            return {"retcode": None, "comment": "no result"}
        return {"retcode": result.retcode, "comment": result.comment}

    def batch_set_sltp(self, direction: int, sl: float | None = None,
                       tp: float | None = None) -> dict:
        """
        同品种同方向批量改止损/止盈(旧 EA 路由 /api/SetBatchTpSl 的等价功能)。
        sl/tp 传 None 表示该侧不改。逐笔执行并统计。
        """
        matched = 0
        modified = 0
        failed = 0
        details: list[str] = []
        for pos in self.positions():
            if pos["direction"] != direction:
                continue
            matched += 1
            new_sl = pos["sl"] if sl is None else sl
            new_tp = pos["tp"] if tp is None else tp
            if new_sl == pos["sl"] and new_tp == pos["tp"]:
                modified += 1
                continue
            r = self.modify_sltp(pos["ticket"], new_sl, new_tp)
            if r["retcode"] in (self.mt5.TRADE_RETCODE_DONE,
                                self.mt5.TRADE_RETCODE_NO_CHANGES):
                modified += 1
            else:
                failed += 1
                details.append(
                    f"ticket {pos['ticket']}: {r['retcode']} {r['comment']}")
        return {"matched": matched, "modified": modified, "failed": failed,
                "details": details}

    def wait_seconds(self, seconds: float) -> None:
        time.sleep(seconds)

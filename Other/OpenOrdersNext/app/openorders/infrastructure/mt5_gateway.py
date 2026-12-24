# -*- coding: utf-8 -*-
"""
MT5 网关 —— 对 MetaTrader5 官方 Python 库的薄封装。

前提(硬限制,不是本代码的问题):
  - MetaTrader5 库仅支持 Windows,且必须与一个已登录的 MT5 终端同机运行。
  - 一个进程绑定一个终端;多终端要多进程。

本模块只负责:连接、取已收盘 K 线/最新 tick、账户、持仓、挂单、
市价开仓、挂单下单、平仓、删挂单、改 SL/TP(持仓与挂单)、
按品种+方向批量改 SL/TP
(旧系统里要 EA 侧 /api/SetBatchTpSl 才能做的事,这里直接实现)。
交易函数都返回结果字典(retcode/comment),由调用方判断成败。
"""

from __future__ import annotations

import os
import threading
import time

# 进程级可重入锁：OpenOrdersNext 网关与内嵌 TradeX 共用同一个
# MetaTrader5 原生扩展连接，所有 mt5.* 调用与重连都经此锁串行化，
# 避免并发调用或重连时 shutdown/initialize 相互打断。
MT5_LOCK = threading.RLock()


def default_terminal_path() -> str:
    return (os.environ.get("OPENORDERS_MT5_TERMINAL_PATH")
            or os.environ.get("MT5_TERMINAL_PATH")
            or "")


def portable_enabled() -> bool:
    return os.environ.get("MT5_PORTABLE", "0") == "1"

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


def summarize_daily_pnl(deals: list[dict], positions: list[dict],
                        day_start: int) -> dict:
    """当日盈亏纯计算(可独立测试,不碰 MT5 库)。

    deals: 历史成交 dict 列表,字段 time/entry/profit/swap/commission/fee;
    只统计服务器当日 [day_start, day_start+86400) 内 entry 为
    OUT(1)/INOUT(2)/OUT_BY(3) 的平仓成交,已平仓盈亏 =
    profit+swap+commission+fee 之和(出入金等 balance 成交 entry 不符
    自动排除)。positions: 当前全部持仓 dict,浮动盈亏 =
    profit+swap 之和。无成交/无持仓时对应项为 0。
    """
    closed = 0.0
    closed_count = 0
    for d in deals or []:
        t = int(d.get("time") or 0)
        if not (day_start <= t < day_start + 86400):
            continue
        if int(d.get("entry", -1)) not in (1, 2, 3):
            continue
        closed += (float(d.get("profit") or 0) + float(d.get("swap") or 0)
                   + float(d.get("commission") or 0)
                   + float(d.get("fee") or 0))
        closed_count += 1
    floating = sum(float(p.get("profit") or 0) + float(p.get("swap") or 0)
                   for p in (positions or []))
    return {
        "closed_profit": round(closed, 2),
        "floating_profit": round(floating, 2),
        "total_profit": round(closed + floating, 2),
        "closed_deals": closed_count,
        "open_positions": len(positions or []),
    }


def summarize_quote(symbol: str, bid: float, ask: float, digits: int,
                    point: float, tick_time: int) -> dict:
    """实时报价纯计算(可独立测试,不碰 MT5 库)。

    点差同时给价格差(spread)与点数(spread_points,按品种 point
    换算;point<=0 时点数为 None)。bid/ask 原样透传,小数位由
    前端按 digits 显示。
    """
    spread = round(float(ask) - float(bid), 10)
    spread_points = (round(spread / point) if point and point > 0
                     else None)
    return {
        "symbol": symbol,
        "bid": float(bid),
        "ask": float(ask),
        "spread": spread,
        "spread_points": spread_points,
        "digits": int(digits),
        "point": float(point or 0),
        "time": int(tick_time or 0),
    }


class Mt5Gateway:
    """单个品种的 MT5 连接封装。"""

    def __init__(self, symbol: str):
        self.mt5 = _load_mt5()
        self.requested_symbol = symbol
        self.symbol = symbol

    # ---------------- 连接 ----------------

    @staticmethod
    def _matches_broker_suffix(requested: str, candidate: str) -> bool:
        req_u = requested.upper()
        cand_u = candidate.upper()
        if not cand_u.startswith(req_u) or len(cand_u) <= len(req_u):
            return False
        suffix = candidate[len(requested):]
        return suffix[0] in "._-#" or (len(suffix) == 1 and suffix.isalpha())

    def _resolve_symbol(self) -> str:
        """解析实际交易品种:优先精确匹配,其次忽略大小写精确匹配,最后回退到经纪商后缀品种(如 XAUUSDm/XAUUSD.c)。"""
        target = self.requested_symbol
        if self.mt5.symbol_select(target, True):
            self.symbol = target
            return target
        all_symbols = self.mt5.symbols_get() or []
        target_u = target.upper()
        exact_ci = [
            s for s in all_symbols
            if getattr(s, "name", None) and s.name.upper() == target_u
        ]
        exact_ci.sort(
            key=lambda s: (0 if getattr(s, "select", False) else 1, s.name)
        )
        for item in exact_ci:
            if self.mt5.symbol_select(item.name, True):
                self.symbol = item.name
                return item.name
        matches = [
            s for s in all_symbols
            if getattr(s, "name", None)
            and self._matches_broker_suffix(target, s.name)
        ]
        matches.sort(
            key=lambda s: (0 if getattr(s, "select", False) else 1, len(s.name), s.name)
        )
        for item in matches:
            if self.mt5.symbol_select(item.name, True):
                self.symbol = item.name
                return item.name
        raise RuntimeError(f"品种 {target} 无法加入 Market Watch")

    def _ensure_symbol(self) -> None:
        if self.mt5.account_info() is None:
            self._reconnect(require_symbol=True)
        elif self.mt5.symbol_info(self.symbol) is None:
            self._resolve_symbol()

    def connect(self, require_symbol: bool = True, **kwargs) -> None:
        # 服务进程(会话 0)自动发现不到桌面会话里的终端,安装脚本会把
        # terminal64.exe 的完整路径写进 OPENORDERS_MT5_TERMINAL_PATH,
        # 这里显式传给 initialize(path=...),不再靠自动发现。
        with MT5_LOCK:
            if "path" not in kwargs:
                env_path = default_terminal_path()
                if env_path:
                    kwargs["path"] = env_path
            if "portable" not in kwargs and portable_enabled():
                kwargs["portable"] = True
            already_ok = (
                set(kwargs.keys()) <= {"path", "portable"}
                and self.mt5.terminal_info() is not None
                and self.mt5.account_info() is not None
            )
            if not already_ok:
                if not self.mt5.initialize(**kwargs):
                    raise RuntimeError(f"MT5 初始化失败:{self.mt5.last_error()}")
            if require_symbol:
                self._resolve_symbol()

    def shutdown(self) -> None:
        with MT5_LOCK:
            self.mt5.shutdown()

    def _reconnect(self, require_symbol: bool = True) -> None:
        """终端重启/断线重连后,进程里缓存的连接会失效(account_info 等
        返回 None 且不会自愈),关掉旧连接重新 initialize 一次。"""
        with MT5_LOCK:
            try:
                self.mt5.shutdown()
            except Exception:
                pass
            self.connect(require_symbol=require_symbol)

    # ---------------- 行情 ----------------

    def symbol_info(self) -> dict:
        with MT5_LOCK:
            self._ensure_symbol()
            info = self.mt5.symbol_info(self.symbol)
            if info is None:
                self._reconnect()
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
        with MT5_LOCK:
            self._ensure_symbol()
            t = self.mt5.symbol_info_tick(self.symbol)
            if t is None:
                self._reconnect()
                t = self.mt5.symbol_info_tick(self.symbol)
            if t is None:
                raise RuntimeError(f"取不到 tick:{self.symbol}")
            return {"bid": t.bid, "ask": t.ask, "time": t.time}

    def quote(self) -> dict:
        """开仓页实时报价:Bid/Ask/点差(价格差+点数)/digits。

        一次锁内取 tick 与品种信息,避免前端为 digits 再多打一枪。
        symbol 回实际解析到的品种名(经纪商后缀品种时与请求名不同)。
        """
        with MT5_LOCK:
            self._ensure_symbol()
            t = self.mt5.symbol_info_tick(self.symbol)
            info = self.mt5.symbol_info(self.symbol)
            if t is None or info is None:
                self._reconnect()
                t = self.mt5.symbol_info_tick(self.symbol)
                info = self.mt5.symbol_info(self.symbol)
            if t is None or info is None:
                raise RuntimeError(f"取不到报价:{self.symbol}")
            return summarize_quote(self.symbol, t.bid, t.ask,
                                   info.digits, info.point, t.time)

    def closed_bars(self, timeframe: int, count: int) -> list[dict]:
        """
        取最近 count 根【已收盘】K 线(正序,最旧在前)。
        copy_rates_from_pos 的 start_pos=1 表示从上一根已收盘 K 线开始。
        """
        with MT5_LOCK:
            self._ensure_symbol()
            tf_const = getattr(self.mt5, _TF_NAMES[timeframe])
            rates = self.mt5.copy_rates_from_pos(self.symbol, tf_const, 1, count)
            if rates is None:
                self._reconnect()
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
        with MT5_LOCK:
            a = self.mt5.account_info()
            if a is None:
                self._reconnect(require_symbol=False)
                a = self.mt5.account_info()
            if a is None:
                raise RuntimeError("取不到账户信息")
            return {"login": a.login, "balance": a.balance, "equity": a.equity,
                    "margin_free": a.margin_free, "server": a.server}

    def positions(self, magic: int | None = None) -> list[dict]:
        with MT5_LOCK:
            self._ensure_symbol()
            rows = self.mt5.positions_get(symbol=self.symbol)
            if rows is None:
                self._reconnect(require_symbol=True)
                rows = self.mt5.positions_get(symbol=self.symbol)
            rows = rows or []
            out = []
            for p in rows:
                if magic is not None and p.magic != magic:
                    continue
                out.append({
                    "ticket": p.ticket, "symbol": p.symbol,
                    "direction": 1 if p.type == self.mt5.POSITION_TYPE_BUY else -1,
                    "volume": p.volume, "price_open": p.price_open,
                    "price_current": p.price_current, "sl": p.sl, "tp": p.tp,
                    "profit": p.profit, "magic": p.magic, "comment": p.comment,
                    "time": time.strftime(
                        "%Y-%m-%d %H:%M:%S", time.localtime(p.time)),
                })
            return out

    def daily_pnl(self) -> dict:
        """当日盈亏(服务器交易日口径,只读)。

        以品种 tick 时间为服务器当前时间,day_start 为服务器当日
        00:00(epoch 口径与成交 time 一致)。历史成交取宽范围后
        按 deal.time 精确过滤(避开 history_deals_get 的时区转换
        差异);浮动盈亏为当前账户全部持仓(不限品种)。
        """
        from datetime import datetime, timezone

        with MT5_LOCK:
            self._ensure_symbol()
            a = self.mt5.account_info()
            if a is None:
                self._reconnect(require_symbol=False)
                a = self.mt5.account_info()
            if a is None:
                raise RuntimeError("取不到账户信息")
            tick = self.mt5.symbol_info_tick(self.symbol)
            if tick is None:
                raise RuntimeError(f"取不到 tick:{self.symbol}")
            server_now = int(tick.time)
            day_start = server_now - (server_now % 86400)
            date_from = datetime.fromtimestamp(
                day_start - 2 * 86400, tz=timezone.utc)
            date_to = datetime.fromtimestamp(
                server_now + 2 * 86400, tz=timezone.utc)
            deal_rows = self.mt5.history_deals_get(date_from, date_to)
            if deal_rows is None:
                self._reconnect(require_symbol=True)
                deal_rows = self.mt5.history_deals_get(date_from, date_to)
            deals = [{
                "time": int(d.time), "entry": int(d.entry),
                "profit": float(d.profit), "swap": float(d.swap),
                "commission": float(d.commission),
                "fee": float(getattr(d, "fee", 0) or 0),
            } for d in (deal_rows or [])]
            pos_rows = self.mt5.positions_get() or []
            positions = [{
                "profit": float(p.profit),
                "swap": float(getattr(p, "swap", 0) or 0),
            } for p in pos_rows]
            result = summarize_daily_pnl(deals, positions, day_start)
            result.update({
                "login": a.login,
                "server": a.server,
                "currency": getattr(a, "currency", "") or "",
                "balance": a.balance,
                "equity": a.equity,
                "server_time": time.strftime(
                    "%Y-%m-%d %H:%M:%S", time.gmtime(server_now)),
                "day_start": time.strftime(
                    "%Y-%m-%d %H:%M:%S", time.gmtime(day_start)),
            })
            return result

    def trade_snapshot(self, date_from_epoch: int,
                       date_to_epoch: int) -> dict:
        """订单记录匹配用的一次性快照(只读):账户、服务器时间、
        区间内历史成交、当前全部持仓与挂单,一次锁内取完,列表页
        批量匹配不再逐条打终端。时间均为服务器时钟 epoch 口径;
        date_from/to 按 UTC 传给 history_deals_get 并放宽余量,
        调用方按成交 time 精确过滤(同 daily_pnl 口径)。
        """
        from datetime import datetime, timezone

        with MT5_LOCK:
            a = self.mt5.account_info()
            if a is None:
                self._reconnect(require_symbol=False)
                a = self.mt5.account_info()
            if a is None:
                raise RuntimeError("取不到账户信息")
            self.mt5.symbol_select(self.symbol, True)
            tick = self.mt5.symbol_info_tick(self.symbol)
            server_time = int(tick.time) if tick is not None else 0
            date_from = datetime.fromtimestamp(
                int(date_from_epoch) - 2 * 86400, tz=timezone.utc)
            date_to = datetime.fromtimestamp(
                int(date_to_epoch) + 2 * 86400, tz=timezone.utc)
            deal_rows = self.mt5.history_deals_get(date_from, date_to)
            if deal_rows is None:
                self._reconnect(require_symbol=False)
                deal_rows = self.mt5.history_deals_get(date_from, date_to)
            deals = [{
                "ticket": int(d.ticket), "order": int(d.order),
                "position_id": int(d.position_id),
                "symbol": d.symbol, "type": int(d.type),
                "entry": int(d.entry), "volume": float(d.volume),
                "price": float(d.price), "profit": float(d.profit),
                "swap": float(d.swap),
                "commission": float(d.commission),
                "fee": float(getattr(d, "fee", 0) or 0),
                "time": int(d.time), "magic": int(d.magic),
                "comment": d.comment,
            } for d in (deal_rows or [])]
            positions = [{
                "ticket": int(p.ticket), "symbol": p.symbol,
                "type": int(p.type), "volume": float(p.volume),
                "price_open": float(p.price_open),
                "price_current": float(p.price_current),
                "sl": float(p.sl), "tp": float(p.tp),
                "profit": float(p.profit),
                "swap": float(getattr(p, "swap", 0) or 0),
                "time": int(p.time), "magic": int(p.magic),
                "comment": p.comment,
            } for p in (self.mt5.positions_get() or [])]
            orders = [{
                "ticket": int(o.ticket), "symbol": o.symbol,
                "type": int(o.type),
                "volume_initial": float(o.volume_initial),
                "volume_current": float(o.volume_current),
                "price_open": float(o.price_open),
                "sl": float(o.sl), "tp": float(o.tp),
                "time_setup": int(o.time_setup),
                "magic": int(o.magic), "comment": o.comment,
            } for o in (self.mt5.orders_get() or [])]
            return {
                "login": int(a.login), "server": a.server,
                "currency": getattr(a, "currency", "") or "",
                "server_time": server_time,
                "deals": deals, "positions": positions,
                "orders": orders,
            }

    # ---------------- 品种目录 ----------------

    def all_symbols(self) -> list[dict]:
        """终端全部品种(名称/分类路径/描述),供品种目录与收藏使用。"""
        with MT5_LOCK:
            rows = self.mt5.symbols_get() or []
            return [{"name": s.name, "path": getattr(s, "path", "") or "",
                     "description": getattr(s, "description", "") or ""}
                    for s in rows]

    # ---------------- 挂单 ----------------

    # MT5 挂单类型枚举值 -> 页面口径名称(同老 TradePendingOrderDto.Type)
    _ORDER_TYPE_NAMES = {
        2: "buy_limit", 3: "sell_limit", 4: "buy_stop", 5: "sell_stop",
        6: "buy_stop_limit", 7: "sell_stop_limit",
    }

    def pending_orders(self, symbol: str | None = None) -> list[dict]:
        """当前账户全部挂单(可按品种过滤),字段同老「当前挂单」表。"""
        with MT5_LOCK:
            if self.mt5.account_info() is None:
                self._reconnect(require_symbol=False)
            if symbol:
                rows = self.mt5.orders_get(symbol=symbol) or []
            else:
                rows = self.mt5.orders_get() or []
            out = []
            for o in rows:
                out.append({
                    "ticket": o.ticket, "symbol": o.symbol,
                    "type": self._ORDER_TYPE_NAMES.get(o.type, str(o.type)),
                    "type_raw": o.type,
                    "volume": o.volume_initial,
                    "price_open": o.price_open,
                    "price_current": o.price_current,
                    "sl": o.sl, "tp": o.tp,
                    "time_setup": time.strftime(
                        "%Y-%m-%d %H:%M:%S", time.localtime(o.time_setup)),
                    "magic": o.magic, "comment": o.comment,
                })
            return out

    def pending_order(self, order_type: str, volume: float, price: float,
                      sl: float = 0.0, tp: float = 0.0, magic: int = 0,
                      comment: str = "") -> dict:
        """挂单下单(TRADE_ACTION_PENDING)。order_type 为
        buy_limit/sell_limit/buy_stop/sell_stop 之一。"""
        with MT5_LOCK:
            type_const = {
                "buy_limit": self.mt5.ORDER_TYPE_BUY_LIMIT,
                "sell_limit": self.mt5.ORDER_TYPE_SELL_LIMIT,
                "buy_stop": self.mt5.ORDER_TYPE_BUY_STOP,
                "sell_stop": self.mt5.ORDER_TYPE_SELL_STOP,
            }[order_type]
            request = {
                "action": self.mt5.TRADE_ACTION_PENDING,
                "symbol": self.symbol,
                "volume": volume,
                "type": type_const,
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

    def remove_order(self, ticket: int) -> dict:
        """删除挂单(TRADE_ACTION_REMOVE)。"""
        with MT5_LOCK:
            request = {"action": self.mt5.TRADE_ACTION_REMOVE,
                       "order": ticket}
            result = self.mt5.order_send(request)
            if result is None:
                return {"retcode": None, "comment": "no result"}
            return {"retcode": result.retcode, "comment": result.comment}

    def modify_order_sltp(self, ticket: int, sl: float, tp: float) -> dict:
        """改挂单的止损/止盈(TRADE_ACTION_MODIFY,价格保持不变)。"""
        with MT5_LOCK:
            rows = self.mt5.orders_get(ticket=ticket) or []
            if not rows:
                return {"retcode": None, "comment": "order not found"}
            o = rows[0]
            request = {
                "action": self.mt5.TRADE_ACTION_MODIFY,
                "order": ticket,
                "symbol": o.symbol,
                "price": o.price_open,
                "sl": sl,
                "tp": tp,
                "type_time": self.mt5.ORDER_TIME_GTC,
            }
            result = self.mt5.order_send(request)
            if result is None:
                return {"retcode": None, "comment": "no result"}
            return {"retcode": result.retcode, "comment": result.comment}

    # ---------------- 交易 ----------------

    def market_order(self, direction: int, volume: float, sl: float = 0.0,
                     tp: float = 0.0, magic: int = 0,
                     comment: str = "") -> dict:
        with MT5_LOCK:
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
        with MT5_LOCK:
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
        with MT5_LOCK:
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

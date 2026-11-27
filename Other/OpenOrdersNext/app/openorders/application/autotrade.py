# -*- coding: utf-8 -*-
"""
自动交易托管(应用服务):每品种一个 Runner 线程,默认 dry-run
(只出信号不下单),实盘须过交易开关。状态只在内存,进程重启后需
重新启动(页面上明示)。Runner 本体在 runner.py(领域引擎驱动)。
"""

from __future__ import annotations

import json
import threading

from ..domain.models import StrategySummary
from ..infrastructure.persistence import strategy_configs as configs_repo
from ..runner import Runner
from .errors import ServiceError


class AutoTradeManager:
    def __init__(self, connect, gateway_factory, trade_enabled_fn,
                 log, now_str):
        """gateway_factory(symbol):返回网关,终端不可用时抛 ServiceError;
        trade_enabled_fn():实盘前调用,未开交易开关时抛 ServiceError。"""
        self._connect = connect
        self._gateway_factory = gateway_factory
        self._trade_enabled_fn = trade_enabled_fn
        self._log = log
        self._now_str = now_str
        self._runners: dict[str, dict] = {}

    def _loop(self, handle: dict) -> None:
        runner: Runner = handle["runner"]
        while not handle["stop"].is_set():
            try:
                runner.step()
                handle["steps"] += 1
                handle["last_error"] = ""
            except Exception as e:  # 单轮异常不退出,记录后继续(同 Runner.run)
                handle["last_error"] = str(e)
            handle["stop"].wait(2.0)
        handle["stopped_at"] = self._now_str()

    def status_all(self) -> list[dict]:
        conn = self._connect()
        try:
            symbols = [item["symbol"] for item in
                       configs_repo.list_symbols(conn)]
        finally:
            conn.close()
        result = []
        for symbol in symbols:
            handle = self._runners.get(symbol)
            result.append({
                "symbol": symbol,
                "running": bool(handle and not handle["stop"].is_set()),
                "send": bool(handle["send"]) if handle else False,
                "trailing": bool(handle["trailing"]) if handle else False,
                "started_at": handle["started_at"] if handle else None,
                "steps": handle["steps"] if handle else 0,
                "last_error": handle["last_error"] if handle else "",
            })
        return result

    def start(self, symbol: str, send: bool, trailing: bool) -> None:
        symbol = symbol.upper()
        if send:
            self._trade_enabled_fn()  # 实盘必须过交易开关
        handle = self._runners.get(symbol)
        if handle and not handle["stop"].is_set():
            raise ServiceError(f"{symbol} 已在运行", 400)
        conn = self._connect()
        try:
            payload = configs_repo.get_payload(conn, symbol)
        finally:
            conn.close()
        if payload is None:
            raise ServiceError(f"{symbol} 暂无策略配置,先在配置页保存", 404)
        summary = StrategySummary.from_dict(payload)
        gw = self._gateway_factory(symbol)  # 终端不可用时直接报错,不启动线程
        runner = Runner(summary, gw, send=send, use_trailing=trailing)
        handle = {
            "runner": runner,
            "stop": threading.Event(),
            "send": send,
            "trailing": trailing,
            "started_at": self._now_str(),
            "steps": 0,
            "last_error": "",
            "stopped_at": None,
        }
        self._runners[symbol] = handle
        threading.Thread(target=self._loop, args=(handle,),
                         daemon=True).start()
        self._log(f"自动交易启动 {symbol} "
                  f"({'实盘' if send else 'dry-run'},"
                  f"移动止损 {'开' if trailing else '关'})")

    def stop(self, symbol: str) -> None:
        symbol = symbol.upper()
        handle = self._runners.get(symbol)
        if not handle or handle["stop"].is_set():
            raise ServiceError(f"{symbol} 未在运行", 400)
        handle["stop"].set()
        self._log(f"自动交易停止 {symbol}")

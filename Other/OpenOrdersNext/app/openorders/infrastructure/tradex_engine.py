# -*- coding: utf-8 -*-
"""内嵌 TradeX 引擎适配器（进程内合并，不再独立部署 TradeXHub 服务）。

职责：
  1. 定位并按需加载上游 TradeX 的 hub/server.py（打包后在 _internal/tradex_hub，
     本地开发可通过 OPENORDERS_TRADEX_HUB_DIR 或仓库根 tradex-source/hub 加载）；
  2. 把 TradeX 的可写目录（layouts.json、日志、orderflow 缓存等）全部重定向到
     TRADEX_DATA，绝不写入程序包目录；
  3. 让 TradeX 与 OpenOrdersNext 的 Mt5Gateway 共享同一个进程级 MT5_LOCK 与
     MetaTrader5 连接，避免两个独立进程争抢 MT5 终端；
  4. 提供直接的 Python/asyncio 接口给 FastAPI 路由与 WebSocket 调用，彻底去掉
     127.0.0.1:8770/8765 回环端口与 httpx/WS 中继跳数；
  5. 安全初始化 logbus（写入 TRADEX_DATA/logs/hub.log，不劫持主进程
     sys.stdout/sys.stderr 与 threading.excepthook）。
"""

from __future__ import annotations

import asyncio
import importlib
import importlib.util
import json
import mimetypes
import os
import sys
import threading
import time
from pathlib import Path
from typing import Any

import websockets
from fastapi import WebSocket, WebSocketDisconnect

from .mt5_gateway import MT5_LOCK, default_terminal_path
from .persistence import sidecar

_MIME_OVERRIDES = {
    ".html": "text/html; charset=utf-8",
    ".js": "application/javascript; charset=utf-8",
    ".mjs": "application/javascript; charset=utf-8",
    ".css": "text/css; charset=utf-8",
    ".json": "application/json; charset=utf-8",
    ".svg": "image/svg+xml",
    ".png": "image/png",
    ".jpg": "image/jpeg",
    ".jpeg": "image/jpeg",
    ".gif": "image/gif",
    ".webp": "image/webp",
    ".ico": "image/x-icon",
    ".woff": "font/woff",
    ".woff2": "font/woff2",
    ".ttf": "font/ttf",
    ".map": "application/json",
}


def resolve_hub_dir() -> Path | None:
    """按优先级定位 TradeX hub 目录（含 server.py 与静态页面/JS 资源）。"""
    candidates: list[Path] = []
    env_dir = (os.environ.get("OPENORDERS_TRADEX_HUB_DIR") or "").strip()
    if env_dir:
        candidates.append(Path(env_dir))
    if getattr(sys, "frozen", False):
        meipass = getattr(sys, "_MEIPASS", None)
        if meipass:
            candidates.append(Path(meipass) / "tradex_hub")
        exe_dir = Path(sys.executable).resolve().parent
        candidates.append(exe_dir / "_internal" / "tradex_hub")
        candidates.append(exe_dir / "tradex_hub")
    here = Path(__file__).resolve()
    parents = here.parents
    if len(parents) > 2:
        candidates.append(parents[2] / "tradex_hub")
    if len(parents) > 5:
        candidates.append(parents[5] / "tradex-source" / "hub")
    for cand in candidates:
        if (cand / "server.py").is_file():
            return cand.resolve()
    return None


def resolve_data_dir() -> Path:
    """解析 TradeX 可写数据目录（布局、数据源开关、日志、orderflow 缓存）。"""
    env_data = (os.environ.get("TRADEX_DATA") or "").strip()
    if env_data:
        return Path(env_data).resolve()
    if getattr(sys, "frozen", False):
        # 生产目录结构：InstallRoot\app\OpenOrdersNext.exe -> InstallRoot\data\tradex
        return (Path(sys.executable).resolve().parent.parent / "data" / "tradex")
    here = Path(__file__).resolve()
    return (here.parents[2] / "data" / "tradex").resolve()


class _WsState:
    def __init__(self, name: str = "OPEN") -> None:
        self.name = name


class _FastApiWsAdapter:
    """把 FastAPI WebSocket 适配为 TradeX server.handler/stream_* 所需的
    websockets 协议对象（send / async for / close_code / state.name）。"""

    def __init__(self, websocket: WebSocket) -> None:
        self._ws = websocket
        self.close_code: int | None = None
        self.state = _WsState("OPEN")
        self._send_lock = asyncio.Lock()

    def _mark_closed(self, code: int = 1000) -> None:
        if self.close_code is None:
            self.close_code = code
        self.state.name = "CLOSED"

    async def send(self, text: str) -> None:
        if self.close_code is not None:
            raise websockets.exceptions.ConnectionClosedOK(None, None)
        async with self._send_lock:
            try:
                await self._ws.send_text(text)
            except Exception as exc:
                self._mark_closed(1001)
                raise websockets.exceptions.ConnectionClosedError(
                    None, None) from exc

    def __aiter__(self):
        return self

    async def __anext__(self) -> str:
        try:
            return await self._ws.receive_text()
        except WebSocketDisconnect as exc:
            self._mark_closed(getattr(exc, "code", 1000) or 1000)
            raise StopAsyncIteration
        except Exception:
            self._mark_closed(1006)
            raise StopAsyncIteration


class EmbeddedTradeX:
    """进程内 TradeX 引擎宿主。"""

    def __init__(self) -> None:
        self._lock = threading.Lock()
        self._server: Any = None
        self._hub_dir: Path | None = None
        self._data_dir: Path | None = None
        self._started = False
        self._orderflow_patched = False
        self._error: str = ""

    @property
    def is_ready(self) -> bool:
        return self._server is not None

    @property
    def hub_dir(self) -> Path | None:
        return self._hub_dir

    @property
    def data_dir(self) -> Path | None:
        return self._data_dir

    @property
    def error(self) -> str:
        return self._error

    def load(self) -> bool:
        """加载 TradeX hub/server.py 并接管可写路径与 MT5 锁。可重复调用。"""
        with self._lock:
            if self._server is not None:
                return True
            hub_dir = resolve_hub_dir()
            if hub_dir is None:
                self._error = (
                    "未找到内嵌 TradeX 资源目录（tradex_hub/server.py），"
                    "请检查打包产物或设置 OPENORDERS_TRADEX_HUB_DIR"
                )
                return False
            data_dir = resolve_data_dir()
            data_dir.mkdir(parents=True, exist_ok=True)
            log_dir = data_dir / "logs"
            log_dir.mkdir(parents=True, exist_ok=True)

            # 在导入 server.py 前就准备好环境变量，确保其顶层常量一次初始化到位。
            os.environ.setdefault("TRADEX_DATA", str(data_dir))
            os.environ.setdefault("TRADEX_PRIVATE", "0")
            term_path = default_terminal_path()
            if term_path:
                os.environ.setdefault("MT5_TERMINAL_PATH", term_path)
            if "LOCAL_MT5" not in os.environ:
                os.environ["LOCAL_MT5"] = "1" if sys.platform == "win32" else "0"

            hub_str = str(hub_dir)
            if hub_str not in sys.path:
                sys.path.append(hub_str)

            try:
                spec = importlib.util.spec_from_file_location(
                    "tradex_hub_server", str(hub_dir / "server.py"))
                if spec is None or spec.loader is None:
                    raise RuntimeError("无法为 TradeX server.py 创建模块规范")
                mod = importlib.util.module_from_spec(spec)
                sys.modules["tradex_hub_server"] = mod
                spec.loader.exec_module(mod)
            except Exception as exc:
                sys.modules.pop("tradex_hub_server", None)
                self._error = f"加载内嵌 TradeX 失败: {exc}"
                return False

            # 把所有可能写入磁盘的路径统一指向 TRADEX_DATA，不污染程序目录。
            mod.logbus.LOG_DIR = str(log_dir)
            mod.logbus.HUB_LOG = str(log_dir / "hub.log")
            mod.logbus.OFFSETS = str(log_dir / "offsets.json")
            legacy_layouts_file = data_dir / "layouts.json"
            mod.layouts_store.PATH = str(legacy_layouts_file)
            # K 线图布局与指标模板改为存数据库 tradex_chart_layouts 表；
            # 首次启动无损迁移原有磁盘 layouts.json（若存在）。
            try:
                sidecar.migrate_legacy_tradex_layouts(legacy_layouts_file)
            except Exception:
                pass
            mod.layouts_store.listing = sidecar.list_tradex_layouts
            mod.layouts_store.get = sidecar.get_tradex_layout
            mod.layouts_store.handle_post = sidecar.handle_tradex_layouts_post
            mod.feeds.DATA = str(data_dir)
            mod.feeds.CFG = str(data_dir / "sources.json")
            mod.ARM_SYMBOLS_FILE = str(data_dir / "arm_symbols_cache.json")
            mod.ARM_NODATA_FILE = str(data_dir / "arm_nodata.json")

            # 与 OpenOrdersNext 的 Mt5Gateway 共享同一进程级 MT5 锁与终端连接。
            mod.mt5_lock = MT5_LOCK
            mod.mt5_init = self._build_shared_mt5_init(mod)

            self._hub_dir = hub_dir
            self._data_dir = data_dir
            self._server = mod
            self._error = ""
            return True

    @staticmethod
    def _build_shared_mt5_init(mod: Any):
        def _shared_mt5_init():
            try:
                import MetaTrader5 as mt5
            except ImportError as exc:
                mod.mt5_ready = False
                msg = f"MetaTrader5 library unavailable ({exc})"
                mod.mt5_fail.update(at=time.time(), msg=msg)
                return None, msg
            # 若 OpenOrdersNext 网关已先初始化并保持健康连接，直接复用，不再重复 initialize。
            if mt5.terminal_info() is not None and mt5.account_info() is not None:
                mod.mt5_ready = True
                return mt5, None
            mod.mt5_ready = False
            if time.time() - mod.mt5_fail["at"] < 30:
                return None, mod.mt5_fail["msg"]
            path = (
                default_terminal_path()
                or getattr(mod, "MT5_TERMINAL_PATH", "")
                or r"C:\Program Files\MetaTrader 5\terminal64.exe"
            )
            ok = mt5.initialize(
                path=path,
                timeout=10000,
                portable=os.environ.get("MT5_PORTABLE", "0") == "1",
            )
            if not ok or mt5.account_info() is None:
                mod.mt5_fail.update(
                    at=time.time(),
                    msg=(
                        f"MT5 not logged in ({mt5.last_error()}). "
                        "Open MetaTrader 5 and log in to your demo account."
                    ),
                )
                return None, mod.mt5_fail["msg"]
            mod.mt5_ready = True
            return mt5, None

        return _shared_mt5_init

    def _mt5_watchdog_loop(self) -> None:
        mod = self._server
        if mod is None or not mod.LOCAL_MT5:
            return
        while True:
            try:
                with mod.mt5_lock:
                    need_check = not mod.mt5_ready
                    if not need_check:
                        try:
                            import MetaTrader5 as mt5
                            if (mt5.terminal_info() is None
                                    or mt5.account_info() is None):
                                mod.mt5_ready = False
                                need_check = True
                        except Exception:
                            mod.mt5_ready = False
                            need_check = True
                    if need_check:
                        mod.mt5_fail["at"] = 0
                        _, err = mod.mt5_init()
                        mod.logbus.ev(
                            "mt5",
                            "info" if not err else "warn",
                            "MT5 connected" if not err else err,
                            every=60,
                        )
            except Exception:
                pass
            time.sleep(60)

    def start(self, log_fn=None) -> bool:
        """加载内嵌 TradeX 并启动其后台行情列表/健康监测线程（不监听 8770/8765）。"""
        if os.environ.get("OPENORDERS_TRADEX_ENABLED", "1") == "0":
            self._error = "TradeX 已通过 OPENORDERS_TRADEX_ENABLED=0 禁用"
            return False
        if not self.load():
            if log_fn and self._error:
                log_fn(self._error, "warn")
            return False
        with self._lock:
            if self._started:
                return True
            self._started = True
        mod = self._server

        # 安全初始化 logbus：只打开独立日志文件与历史加载，不劫持主服务 stdout/stderr。
        try:
            mod.logbus.clock_offset_ms = lambda: mod.CLOCK_OFFSET_MS
            mod.logbus._open_file()
            mod.logbus.reload_history()
            mod.logbus.ev(
                "server", "info",
                f"Embedded TradeX started inside OpenOrdersNext (pid {os.getpid()})",
            )
            threading.Thread(
                target=mod.logbus.watch_loop,
                daemon=True, name="tradex-log-watch",
            ).start()
        except Exception as exc:
            if log_fn:
                log_fn(f"TradeX logbus 初始化失败: {exc}", "warn")

        if os.environ.get("OPENORDERS_TRADEX_BG_THREADS", "1") == "0":
            return True

        threading.Thread(
            target=self._mt5_watchdog_loop,
            daemon=True, name="tradex-mt5-watchdog",
        ).start()
        if mod.REMOTE_ON:
            threading.Thread(
                target=mod.arm_symbols_loop,
                daemon=True, name="tradex-arm-symbols",
            ).start()
            if mod.REMOTE_TUNNEL:
                threading.Thread(
                    target=mod.arm_tunnel_loop,
                    daemon=True, name="tradex-arm-tunnel",
                ).start()
        # NTP 校时放到后台线程，避免 UDP 123 被防火墙拦截时拖慢主服务启动。
        threading.Thread(
            target=mod.measure_clock_offset,
            daemon=True, name="tradex-clock-offset",
        ).start()
        threading.Thread(
            target=mod.deriv_symbols_loop,
            daemon=True, name="tradex-deriv-symbols",
        ).start()
        threading.Thread(
            target=mod.bybit_symbols_loop,
            daemon=True, name="tradex-bybit-symbols",
        ).start()
        threading.Thread(
            target=mod.binance_loop,
            daemon=True, name="tradex-binance-symbols",
        ).start()
        threading.Thread(
            target=mod.feeds.symbols_loop,
            daemon=True, name="tradex-plugin-symbols",
        ).start()
        mod.feedlog.start(
            mod.FEED_HEALTH,
            mod.ARM_PORT if mod.REMOTE_ON else None,
            mod.feed_status,
        )
        if log_fn:
            log_fn(
                f"内嵌 TradeX 引擎已启动 (hub={self._hub_dir}, "
                f"data={self._data_dir}, LOCAL_MT5={int(bool(mod.LOCAL_MT5))})"
            )
        return True

    def _require(self) -> Any:
        if self._server is None:
            raise RuntimeError(self._error or "内嵌 TradeX 引擎未就绪")
        return self._server

    def _ensure_orderflow_api(self) -> Any:
        self._require()
        orderflow_api = importlib.import_module("orderflow_api")
        if not self._orderflow_patched and self._data_dir is not None:
            cache_root = self._data_dir / "cache"
            try:
                orderflow_trades = importlib.import_module("orderflow_trades")
                orderflow_trades.CACHE = str(cache_root / "rest_trades")
            except Exception:
                pass
            try:
                orderflow = importlib.import_module("orderflow")
                orderflow.CACHE = cache_root / "binance"
            except Exception:
                pass
            self._orderflow_patched = True
        return orderflow_api

    # ---------------- 静态资源 ----------------

    def static_file(self, rel_path: str) -> tuple[Path, str] | None:
        """按上游 static_allowed 白名单解析静态文件路径与 MIME 类型。"""
        mod = self._require()
        assert self._hub_dir is not None
        norm = "/" + rel_path.lstrip("/")
        if not mod.static_allowed(norm):
            return None
        target_rel = "index.html" if norm in ("/", "") else norm.lstrip("/")
        candidate = (self._hub_dir / target_rel).resolve()
        try:
            candidate.relative_to(self._hub_dir)
        except ValueError:
            return None
        if not candidate.is_file():
            return None
        suffix = candidate.suffix.lower()
        ctype = _MIME_OVERRIDES.get(suffix)
        if not ctype:
            guessed, _ = mimetypes.guess_type(str(candidate))
            ctype = guessed or "application/octet-stream"
        return candidate, ctype

    # ---------------- HTTP API 等价方法 ----------------

    def get_status(self) -> dict:
        mod = self._require()
        extra = (
            mod.PRIV.status()
            if mod.PRIV and hasattr(mod.PRIV, "status")
            else {}
        )
        return {**mod.feed_status(), **extra}

    def get_symbols(self, public_ws_port: int) -> dict:
        mod = self._require()
        crypto = mod.binance_cache["list"]
        mt5_list, err = mod.mt5_symbol_list()
        return {
            "symbols": (
                mod.arm_symbols_cache
                + mod.bybit_symbols_cache
                + mod.deriv_symbols_cache
                + mt5_list
                + crypto
                + mod.feeds.all_symbols()
            ),
            "mt5": err or "ok",
            "arm": mod.arm_status["msg"],
            "deriv": len(mod.deriv_symbols_cache),
            "bybit": len(mod.bybit_symbols_cache),
            "ws_port": public_ws_port,
        }

    def get_sources(self) -> dict:
        mod = self._require()
        return {"sources": mod.feeds.manifests()}

    def get_instruments(self) -> dict:
        mod = self._require()
        return mod.build_instruments()

    def search_instruments(
        self, q: str = "", cat: str = "", broker: str = "",
        offset: str = "0", limit: str = "50",
    ) -> tuple[int, dict]:
        mod = self._require()
        try:
            off = max(0, int(offset))
            lim = min(500, max(1, int(limit)))
        except ValueError:
            return 400, {"error": "offset and limit must be numbers"}
        return 200, mod.search_instruments(q, cat, broker, off, lim)

    def get_health(self) -> dict:
        mod = self._require()
        return mod.health_report()

    def get_logs(self, since: str = "0", brief: bool = False) -> dict:
        mod = self._require()
        since_id = int(since) if str(since).isdigit() else 0
        return {
            **mod.logbus.snapshot(since_id, brief=brief),
            "journal_raw": bool(
                mod.PRIV and getattr(mod.PRIV, "journal_raw", lambda: False)()
            ),
        }

    def get_layouts(
        self, kind: str = "layouts", layout_id: str | None = None,
    ) -> tuple[int, dict]:
        self._require()
        if layout_id:
            doc = sidecar.get_tradex_layout(kind or "layouts", layout_id)
            return (200, doc) if doc else (404, {"error": "not found"})
        return 200, sidecar.list_tradex_layouts()

    def post_layouts(self, subpath: str, body: bytes) -> tuple[int, dict]:
        self._require()
        api_path = "/api/layouts/" + subpath.lstrip("/")
        return sidecar.handle_tradex_layouts_post(api_path, body)

    def get_restart(self) -> dict:
        mod = self._require()
        return dict(mod.restart_state)

    def post_restart(self) -> dict:
        mod = self._require()
        if not mod.restart_state["running"]:
            mod.restart_state["running"] = True
            threading.Thread(target=mod.arm_restart, daemon=True).start()
        return dict(mod.restart_state)

    def get_orderflow_delta(self, q: dict[str, str]) -> tuple[int, dict]:
        mod = self._require()
        ofa = self._ensure_orderflow_api()
        try:
            src = q.get("feed") or "binance"
            hist = mod.history_fn(src)
            now = int(time.time())
            rows, info = ofa.delta(
                q.get("symbol", mod.REMOTE_PREFIX + "XAUUSD"),
                q.get("tf", "M5"),
                int(q.get("from", now - 86400)),
                int(q.get("to", now)),
                q.get("source", "auto"),
                history=hist,
            )
            return 200, {"rows": rows, **info}
        except Exception as exc:
            mod.logbus.ev(
                "server", "warn",
                f"orderflow delta {q.get('symbol')} {q.get('tf')}: {exc}",
                every=30,
            )
            return 502, {"error": f"{exc.__class__.__name__}: {exc}"}

    def get_orderflow_footprint(self, q: dict[str, str]) -> tuple[int, dict]:
        mod = self._require()
        ofa = self._ensure_orderflow_api()
        try:
            src = q.get("feed") or "binance"
            hist = mod.history_fn(src)
            now = int(time.time())
            tf = q.get("tf", "M5")
            sym = q.get("symbol", mod.REMOTE_PREFIX + "XAUUSD")
            a = int(q.get("from", now - 3 * 3600))
            b = int(q.get("to", now))
            sec = ofa.TF_SEC[tf]
            n = min(1000, max(5, (b - a) // sec + 5))
            cb = [
                (x["time"], x["high"], x["low"])
                for x in hist(sym, tf, n, b * 1000)
                if a <= x["time"] <= b
            ]
            rows, info = ofa.footprint(
                sym, tf, a, b, q.get("source", "auto"),
                history=hist,
                row_size=float(q.get("row_size", 0)),
                chart_bars=cb,
                fill=q.get("fill", "1") != "0",
            )
            return 200, {"candles": rows, **info}
        except Exception as exc:
            mod.logbus.ev(
                "server", "warn",
                f"orderflow footprint {q.get('symbol')} {q.get('tf')}: {exc}",
                every=30,
            )
            return 502, {"error": f"{exc.__class__.__name__}: {exc}"}

    def get_orderflow_profile(self, q: dict[str, str]) -> tuple[int, dict]:
        mod = self._require()
        ofa = self._ensure_orderflow_api()
        try:
            src = q.get("feed") or "binance"
            hist = mod.history_fn(src)
            now = int(time.time())
            sess, info = ofa.profile(
                q.get("symbol", mod.REMOTE_PREFIX + "XAUUSD"),
                q.get("tf", "M5"),
                int(q.get("from", now - 86400)),
                int(q.get("to", now)),
                q.get("source", "auto"),
                history=hist,
                mode=q.get("mode", "sessions"),
                rows=int(q.get("rows", 24)),
                row_size=float(q.get("row_size", 0)),
                va_pct=float(q.get("va", 70)) / 100,
                developing=q.get("developing", "1") == "1",
            )
            return 200, {"sessions": sess, **info}
        except Exception as exc:
            mod.logbus.ev(
                "server", "warn",
                f"orderflow profile {q.get('symbol')} {q.get('tf')}: {exc}",
                every=30,
            )
            return 502, {"error": f"{exc.__class__.__name__}: {exc}"}

    def get_bars(
        self,
        source: str | None,
        symbol: str,
        tf: str,
        limit: int | str,
        to_ms: str | None = None,
    ) -> tuple[int, bytes, str]:
        """直接调用上游 history_fn 拉取 K 线，返回 (status, json_bytes, content_type)。"""
        mod = self._require()
        try:
            fn = mod.history_fn(source)
            bars = fn(symbol, tf, limit, to_ms)
            if fn is mod.arm_history and not bars and not to_ms:
                raise RuntimeError("no candles")
            body = json.dumps(bars).encode("utf-8")
            code = 200
            mod.feedlog.http_bars(source, symbol, tf, n=len(bars))
        except Exception as exc:
            msg = str(exc)
            if (
                source == "arm"
                and not to_ms
                and isinstance(exc, RuntimeError)
                and mod.ARM_DEAD_RE.search(msg)
            ):
                sym = mod.arm_raw(symbol)
                msg = (
                    mod.ARM_DEAD_MSG.format(sym)
                    if mod.arm_mark_nodata(sym, msg)
                    else (
                        f"{sym}: no candles from {mod.REMOTE_LABEL} yet, "
                        "the terminal may still be downloading it"
                    )
                )
            body = json.dumps({"error": msg}).encode("utf-8")
            code = 502
            mod.feedlog.http_bars(
                source, symbol, tf, err=f"{exc.__class__.__name__}: {exc}"
            )
        return code, body, "application/json"

    def warm_mt5_pair(self, symbol: str, tf: str, limit: int = 1000) -> bool:
        """进程内预热单个 MT5 品种/周期历史，不再走本地 WS 回环连接。"""
        mod = self._server
        if mod is None or not mod.LOCAL_MT5:
            return False
        try:
            with mod.mt5_lock:
                mt5, err = mod.mt5_init()
                if err:
                    return False
                sym = mod.mt5_resolve(mt5, symbol)
                if not sym:
                    return False
                bars = mod.mt5_bars(mt5, sym, tf, limit)
                return bool(bars)
        except Exception:
            return False

    # ---------------- WebSocket 实时流 ----------------

    async def handle_websocket(self, websocket: WebSocket) -> None:
        mod = self._require()
        adapter = _FastApiWsAdapter(websocket)
        await mod.handler(adapter)

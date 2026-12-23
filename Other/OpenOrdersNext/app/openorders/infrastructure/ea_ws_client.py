# -*- coding: utf-8 -*-
"""
EA WebSocket 客户端(基础设施层,实现 .NET 版 EaWebSocketClientService
的连接管理):独立线程 + 独立事件循环维持唯一长连接。

  - settings_provider 是无参可调用对象,每次调用返回 (token, host, port)
    三元组(host/port 已解析默认值)。设置现读现用,改动即时生效。
  - 令牌未设置时不连接(10 秒一查);断线每 5 秒重连;连接存续期间设置
    被改动时主动断开并按新设置重连;断线时所有等待中的请求以失败结束。
  - 协议规则(成帧/判定)在领域层 domain/ea_protocol.py。

未含:浏览器中转(/eawebsocket,.NET 版供旧图表页直发只读请求)——其消费方
是旧行情页,已被 TradeX 替换计划覆盖,是否仍需中转随六期一并定。

依赖:websockets(见 requirements.txt)。
"""

from __future__ import annotations

import asyncio
import threading
import uuid
from datetime import datetime

from ..domain import ea_protocol as proto


def _now_str() -> str:
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


class EaWsClient:
    """EA WebSocket 客户端:独立线程 + 独立事件循环维持唯一长连接。"""

    def __init__(self, settings_provider, logger=None, event_handler=None):
        self._provider = settings_provider
        self._log = logger or (lambda msg, level="info": None)
        self._event_handler = event_handler
        self._thread: threading.Thread | None = None
        self._loop: asyncio.AbstractEventLoop | None = None
        self._ws = None
        self._send_lock: asyncio.Lock | None = None
        self._pending: dict[str, asyncio.Future] = {}
        self._connected_at: str | None = None
        self._last_message_at: str | None = None
        self._remote_address: str | None = None
        self._stop = threading.Event()

    # ---------- 对外(任意线程调用) ----------

    def start(self) -> None:
        if self._thread is not None:
            return
        self._thread = threading.Thread(target=self._run_loop, daemon=True,
                                        name="ea-ws-client")
        self._thread.start()

    def set_event_handler(self, handler) -> None:
        self._event_handler = handler

    def status(self) -> dict:
        return {
            "connected": self._ws is not None,
            "remote_address": self._remote_address,
            "connected_at": self._connected_at,
            "last_message_at": self._last_message_at,
        }

    def send_request(self, request: str,
                     timeout: float = proto.REQUEST_TIMEOUT) -> str:
        """发送一条请求并等待同编号应答。"""
        if self._loop is None or self._ws is None:
            raise RuntimeError(
                "尚未连接 EA 的 WebSocket 服务,请确认 MT5 已启动、"
                "EA 已加载且两端令牌一致。")
        fut = asyncio.run_coroutine_threadsafe(
            self._send_and_wait(request, timeout), self._loop)
        return fut.result(timeout=timeout + 5)

    # ---------- 线程与连接循环 ----------

    def _run_loop(self) -> None:
        self._loop = asyncio.new_event_loop()
        asyncio.set_event_loop(self._loop)
        self._send_lock = asyncio.Lock()
        try:
            self._loop.run_until_complete(self._connection_loop())
        finally:
            self._loop.close()

    async def _connection_loop(self) -> None:
        while not self._stop.is_set():
            token, host, port = self._provider()
            if not token:
                await asyncio.sleep(10)
                continue
            try:
                await self._connect_and_serve(token, host, port)
            except Exception as e:
                self._log(f"EA WebSocket 连接失败:{e}", "error")
            self._teardown_session()
            await asyncio.sleep(5)

    async def _connect_and_serve(self, token: str, host: str,
                                 port: int) -> None:
        import websockets

        uri = f"ws://{host}:{port}{proto.EA_SERVICE_PATH}"
        async with websockets.connect(
                uri, additional_headers={"X-Ea-Token": token},
                ping_interval=25) as ws:
            self._ws = ws
            self._remote_address = f"{host}:{port}"
            self._connected_at = _now_str()
            self._last_message_at = self._connected_at
            self._log(f"已连接 EA 的 WebSocket 服务,对端={self._remote_address}")
            watcher = asyncio.ensure_future(
                self._watch_settings(token, host, port, ws))
            try:
                async for message in ws:
                    if isinstance(message, bytes):
                        message = message.decode("utf-8", "replace")
                    self._last_message_at = _now_str()
                    self._dispatch(message)
            finally:
                watcher.cancel()

    async def _watch_settings(self, token: str, host: str, port: int,
                              ws) -> None:
        """设置被改动时关掉当前连接,迫使连接循环按新设置重连(同 .NET)。"""
        while True:
            await asyncio.sleep(5)
            if self._provider() != (token, host, port):
                await ws.close()
                return

    def _teardown_session(self) -> None:
        self._ws = None
        self._connected_at = None
        self._remote_address = None
        for fut in list(self._pending.values()):
            if not fut.done():
                fut.set_exception(RuntimeError(
                    "与 EA 的 WebSocket 连接已断开,请求未完成。"))
        self._pending.clear()

    def _dispatch(self, text: str) -> None:
        decoded = proto.decode_frame(text)
        if decoded is None:
            self._log(f"收到未成帧的 EA WebSocket 消息,已忽略,长度={len(text)}")
            return
        request_id, payload = decoded
        if request_id == proto.EVENT_FRAME_ID:
            if self._event_handler is not None:
                try:
                    self._event_handler(payload)
                except Exception as e:
                    self._log(f"处理 EA 主动推送事件失败:{e}", "error")
            return
        fut = self._pending.pop(request_id, None)
        if fut is not None and not fut.done():
            fut.set_result(payload)
        else:
            self._log(f"收到无等待方的 EA WebSocket 应答,请求编号={request_id},已忽略。")

    async def _send_and_wait(self, request: str, timeout: float) -> str:
        ws = self._ws
        if ws is None:
            raise RuntimeError(
                "尚未连接 EA 的 WebSocket 服务,请确认 MT5 已启动、"
                "EA 已加载且两端令牌一致。")
        request_id = uuid.uuid4().hex
        fut = self._loop.create_future()
        self._pending[request_id] = fut
        try:
            async with self._send_lock:
                await ws.send(proto.encode_frame(request_id, request))
            return await asyncio.wait_for(fut, timeout)
        except asyncio.TimeoutError:
            raise TimeoutError("EA 在限定时间内没有应答,可能终端繁忙或 EA 未运行。")
        finally:
            self._pending.pop(request_id, None)

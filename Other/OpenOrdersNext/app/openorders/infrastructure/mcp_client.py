# -*- coding: utf-8 -*-
"""
最小 MCP 客户端(Streamable HTTP 传输,JSON-RPC 2.0),标准库实现。

对应 .NET 版 McpClientService 的用法:initialize 握手 → tools/list →
tools/call;Bearer 令牌鉴权;会话 id 响应头回带;应答兼容普通 JSON 与
SSE(text/event-stream)两种封装。工具结果按 MCP 规范取 content 里的
text 段,isError 透传给调用方判定。
"""

from __future__ import annotations

import json
import urllib.request

_UA = ("Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
       "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36")
_PROTOCOL_VERSION = "2025-03-26"


class McpError(RuntimeError):
    pass


class McpClient:
    def __init__(self, url: str, token: str = "", timeout: float = 20.0):
        self.url = url
        self.token = token or ""
        self.timeout = timeout
        self._session_id: str | None = None
        self._next_id = 1
        self._initialized = False

    # ---------- 传输 ----------

    def _post(self, payload: dict | None) -> dict | None:
        body = None if payload is None else json.dumps(payload).encode()
        req = urllib.request.Request(self.url, data=body, method="POST")
        req.add_header("Content-Type", "application/json")
        req.add_header("Accept", "application/json, text/event-stream")
        req.add_header("User-Agent", _UA)
        if self.token:
            req.add_header("Authorization", f"Bearer {self.token}")
        if self._session_id:
            req.add_header("Mcp-Session-Id", self._session_id)
        try:
            with urllib.request.urlopen(req, timeout=self.timeout) as resp:
                session = resp.headers.get("Mcp-Session-Id")
                if session:
                    self._session_id = session
                raw = resp.read().decode("utf-8", "replace")
        except urllib.error.HTTPError as e:
            detail = e.read().decode("utf-8", "replace")[:200] if e.fp else ""
            raise McpError(f"MCP 端点返回 HTTP {e.code}:{detail}")
        except Exception as e:
            raise McpError(f"MCP 端点连接失败:{e}")
        if not raw.strip():
            return None
        return _parse_body(raw)

    def _request(self, method: str, params: dict | None = None) -> dict:
        payload = {"jsonrpc": "2.0", "id": self._next_id,
                   "method": method, "params": params or {}}
        self._next_id += 1
        resp = self._post(payload)
        if resp is None:
            raise McpError(f"MCP 方法 {method} 无应答")
        if "error" in resp:
            err = resp["error"] or {}
            raise McpError(f"MCP 方法 {method} 出错:{err.get('message', err)}")
        return resp.get("result") or {}

    def _notify(self, method: str) -> None:
        self._post({"jsonrpc": "2.0", "method": method})

    # ---------- 协议 ----------

    def initialize(self) -> dict:
        result = self._request("initialize", {
            "protocolVersion": _PROTOCOL_VERSION,
            "capabilities": {},
            "clientInfo": {"name": "openorders-next", "version": "1.0"},
        })
        try:
            self._notify("notifications/initialized")
        except McpError:
            pass
        self._initialized = True
        return result

    def _ensure_initialized(self) -> None:
        if not self._initialized:
            self.initialize()

    def list_tools(self) -> list[dict]:
        self._ensure_initialized()
        result = self._request("tools/list")
        return result.get("tools") or []

    def call_tool(self, name: str, arguments: dict | None = None
                  ) -> tuple[str, bool]:
        """调用工具,返回 (文本结果, 是否错误)。文本优先取 content 的
        text 段拼接;无 content 时回退到结构化结果的 JSON 文本。"""
        self._ensure_initialized()
        result = self._request("tools/call", {
            "name": name, "arguments": arguments or {}})
        is_error = bool(result.get("isError"))
        texts = []
        for item in result.get("content") or []:
            if isinstance(item, dict) and item.get("type") == "text":
                texts.append(str(item.get("text", "")))
        if texts:
            return "\n".join(texts), is_error
        if result.get("structuredContent") is not None:
            return json.dumps(result["structuredContent"],
                              ensure_ascii=False), is_error
        return json.dumps(result, ensure_ascii=False), is_error


def _parse_body(raw: str) -> dict | None:
    """兼容 SSE 封装:取最后一个 data: 段的 JSON;否则整体按 JSON 解析。"""
    if "data:" in raw:
        last = None
        for line in raw.splitlines():
            line = line.strip()
            if line.startswith("data:"):
                last = line[5:].strip()
        if last:
            return json.loads(last)
    return json.loads(raw)


def find_tool(tools: list[dict], *keywords: str) -> dict | None:
    """按名字找工具:先精确匹配任一关键字,再退到包含匹配。"""
    lowered = [(t.get("name") or "") for t in tools]
    for kw in keywords:
        for name in lowered:
            if name.lower() == kw.lower():
                return next(t for t in tools if t.get("name") == name)
    for kw in keywords:
        for name in lowered:
            if kw.lower() in name.lower():
                return next(t for t in tools if t.get("name") == name)
    return None


def parse_json_text(text: str):
    """工具文本结果常是 JSON 字符串;能解析则返回对象,否则返回原文。"""
    try:
        return json.loads(text)
    except (ValueError, TypeError):
        return text

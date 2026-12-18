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
import re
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


_VALID_TOOL_NAME_RE = re.compile(r"^[A-Za-z0-9_-]{1,64}$")
_SAFE_NAME_CHARS_RE = re.compile(r"[^A-Za-z0-9_-]+")


def _normalize_tool_schema(schema) -> dict:
    """将 MCP 工具的 inputSchema 规范化为 OpenAI 兼容的 JSON Schema。"""
    if not isinstance(schema, dict):
        return {"type": "object", "properties": {}}
    normalized = dict(schema)
    if not normalized.get("type"):
        normalized["type"] = "object"
    if normalized.get("type") == "object" and not isinstance(
            normalized.get("properties"), dict):
        normalized["properties"] = {}
    return normalized


def _sanitize_tool_name(raw_name: str, prefix: str = "") -> str:
    """清洗为符合 OpenAI tools 约束(^[A-Za-z0-9_-]{1,64}$)的工具名。"""
    clean = _SAFE_NAME_CHARS_RE.sub("_", str(raw_name or "")).strip("_")
    if not clean:
        clean = "tool"
    if prefix:
        clean_prefix = _SAFE_NAME_CHARS_RE.sub("_", prefix).strip("_")
        combined = f"{clean_prefix}__{clean}" if clean_prefix else clean
    else:
        combined = clean
    return combined[:64]


class McpToolset:
    """面向 Agent 多轮 Tool Calling 的多 MCP 工具聚合器。

    负责发现所有已启用 MCP 服务的工具列表,将其转换为 OpenAI 兼容的
    tools 协议定义(自动处理命名清洗与跨服务重名),并在多轮调用期间
    复用底层 McpClient 会话执行工具调用。
    """

    def __init__(self, configs: list[dict], connect_timeout: float = 10.0,
                 call_timeout: float = 25.0):
        self._configs = [c for c in (configs or []) if c.get("enabled")]
        self._connect_timeout = connect_timeout
        self._call_timeout = call_timeout
        self.openai_tools: list[dict] = []
        self.connected_servers: list[dict] = []
        self.errors: list[str] = []
        self._dispatch: dict[str, tuple[McpClient, str, str]] = {}

    def discover(self) -> None:
        """连接各已启用 MCP 并拉取工具定义;单个服务失败不阻塞其他服务。"""
        for cfg in self._configs:
            server_name = str(cfg.get("name") or f"mcp-{cfg.get('id', '')}").strip()
            if cfg.get("token") is None:
                self.errors.append(
                    f"{server_name}: MCP 令牌无法解密，请在「MCP 配置」页重新录入")
                continue
            url = str(cfg.get("url") or "").strip()
            if not url:
                continue
            client = McpClient(url, cfg.get("token") or "",
                               timeout=self._connect_timeout)
            try:
                tools = client.list_tools()
            except Exception as e:
                self.errors.append(f"{server_name}: {e}")
                continue
            client.timeout = self._call_timeout
            added = 0
            for tool in tools:
                if not isinstance(tool, dict):
                    continue
                raw_name = str(tool.get("name") or "").strip()
                if not raw_name:
                    continue
                if (_VALID_TOOL_NAME_RE.match(raw_name)
                        and raw_name not in self._dispatch):
                    exposed = raw_name
                else:
                    base = _sanitize_tool_name(
                        raw_name, prefix=f"mcp{cfg.get('id', '')}")
                    exposed = base
                    seq = 2
                    while exposed in self._dispatch:
                        suffix = f"_{seq}"
                        exposed = base[:64 - len(suffix)] + suffix
                        seq += 1
                desc = str(tool.get("description") or "").strip()
                full_desc = (f"[{server_name}] {desc}" if desc
                             else f"[{server_name}] MCP 工具 {raw_name}")
                self.openai_tools.append({
                    "type": "function",
                    "function": {
                        "name": exposed,
                        "description": full_desc[:1024],
                        "parameters": _normalize_tool_schema(
                            tool.get("inputSchema")),
                    },
                })
                self._dispatch[exposed] = (client, server_name, raw_name)
                added += 1
            self.connected_servers.append({
                "id": cfg.get("id"),
                "name": server_name,
                "tool_count": added,
            })

    def add_local_tools(self, server_name: str, tools: list[dict],
                        caller) -> int:
        """挂载进程内本地工具(内置 MCP,无需配置/网络):
        caller(name, arguments) -> 数据 dict,异常抛错。
        与远程 MCP 工具同列进 openai_tools,重名时本地让行。"""
        added = 0
        for tool in tools or []:
            raw_name = str(tool.get("name") or "").strip()
            if not raw_name or raw_name in self._dispatch:
                continue
            desc = str(tool.get("description") or "").strip()
            self.openai_tools.append({
                "type": "function",
                "function": {
                    "name": raw_name,
                    "description": (f"[{server_name}] {desc}")[:1024],
                    "parameters": _normalize_tool_schema(
                        tool.get("inputSchema")),
                },
            })
            self._dispatch[raw_name] = (caller, server_name, raw_name)
            added += 1
        if added:
            self.connected_servers.append({
                "id": "builtin", "name": server_name,
                "tool_count": added})
        return added

    def resolve_meta(self, exposed_name: str) -> tuple[str, str]:
        """根据暴露给模型的工具名反查 (MCP 服务名, 原始工具名)。"""
        entry = self._dispatch.get(exposed_name)
        if entry is None:
            return "", exposed_name
        _, server_name, raw_name = entry
        return server_name, raw_name

    def call(self, exposed_name: str, arguments: dict | None = None,
             max_chars: int = 16000) -> tuple[str, bool, str, str]:
        """执行指定工具,返回 (文本结果, 是否错误, 服务名, 原始工具名)。"""
        entry = self._dispatch.get(exposed_name)
        if entry is None:
            return (f"未找到名为「{exposed_name}」的 MCP 工具",
                    True, "", exposed_name)
        client, server_name, raw_name = entry
        try:
            if callable(client):
                data = client(raw_name, arguments or {})
                text = (data if isinstance(data, str) else
                        json.dumps(data, ensure_ascii=False,
                                   default=str))
                is_error = False
            else:
                text, is_error = client.call_tool(
                    raw_name, arguments or {})
        except Exception as e:
            return f"MCP 工具调用失败：{e}", True, server_name, raw_name
        text = str(text or "")
        if len(text) > max_chars:
            text = text[:max_chars] + "\n...(返回结果过长已截断)"
        return text, bool(is_error), server_name, raw_name

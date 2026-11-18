"""MT5 MCP (Streamable HTTP / JSON-RPC) 最小客户端。

令牌只从环境变量 MT5_MCP_TOKEN 读取，绝不写入任何文件。
只用于只读工具调用：get_chart_history / get_marketwatch_symbols / get_trading_account_info。
"""
import json
import os
import urllib.request
import urllib.error

URL = "https://hangyejiadao.vip/mcp/mcp"
READONLY_TOOLS = {"get_chart_history", "get_marketwatch_symbols", "get_trading_account_info"}


class McpError(Exception):
    pass


class McpClient:
    def __init__(self):
        token = os.environ.get("MT5_MCP_TOKEN")
        if not token:
            raise McpError("MT5_MCP_TOKEN env var is not set")
        self._token = token
        self._session_id = None
        self._next_id = 1
        self.initialize()

    def _post(self, payload, session=True):
        body = json.dumps(payload).encode("utf-8")
        last_exc = None
        for attempt in range(3):
            req = urllib.request.Request(URL, data=body, method="POST")
            req.add_header("User-Agent", "curl/8.5.0")
            req.add_header("Authorization", "Bearer " + self._token)
            req.add_header("Content-Type", "application/json")
            req.add_header("Accept", "application/json, text/event-stream")
            if session and self._session_id:
                req.add_header("Mcp-Session-Id", self._session_id)
            try:
                with urllib.request.urlopen(req, timeout=120) as resp:
                    headers = {k.lower(): v for k, v in resp.headers.items()}
                    raw = resp.read().decode("utf-8", errors="replace")
                    return headers, raw
            except urllib.error.HTTPError as e:
                raw = e.read().decode("utf-8", errors="replace") if e.fp else ""
                raise McpError(f"HTTP {e.code}: {raw[:500]}")
            except Exception as e:  # IncompleteRead / 连接重置等瞬时错误：重试
                last_exc = e
                import time as _time
                _time.sleep(1.5 * (attempt + 1))
        raise McpError(f"request failed after retries: {last_exc}")

    @staticmethod
    def _parse_rpc(raw):
        """响应可能是纯 JSON，也可能是 SSE（data: 行）。返回与请求 id 对应的 JSON-RPC 对象。"""
        raw = raw.strip()
        if not raw:
            return None
        if raw.startswith("{"):
            return json.loads(raw)
        result = None
        for line in raw.splitlines():
            line = line.strip()
            if line.startswith("data:"):
                chunk = line[5:].strip()
                if chunk:
                    try:
                        result = json.loads(chunk)
                    except json.JSONDecodeError:
                        pass
        if result is None:
            raise McpError(f"Unparseable response: {raw[:300]}")
        return result

    def initialize(self):
        payload = {
            "jsonrpc": "2.0",
            "id": 0,
            "method": "initialize",
            "params": {
                "protocolVersion": "2025-06-18",
                "capabilities": {},
                "clientInfo": {"name": "factor-mining", "version": "1.0"},
            },
        }
        headers, raw = self._post(payload, session=False)
        self._session_id = headers.get("mcp-session-id")
        rpc = self._parse_rpc(raw)
        if not rpc or "result" not in rpc:
            raise McpError(f"initialize failed: {raw[:300]}")
        # notifications/initialized
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"}, session=True)
        return rpc["result"]

    def call_tool(self, name, arguments=None, _retry=True):
        if name not in READONLY_TOOLS:
            raise McpError(f"tool not allowed (read-only policy): {name}")
        self._next_id += 1
        payload = {
            "jsonrpc": "2.0",
            "id": self._next_id,
            "method": "tools/call",
            "params": {"name": name, "arguments": arguments or {}},
        }
        try:
            _, raw = self._post(payload, session=True)
        except McpError:
            if _retry:
                # 会话可能过期：重新 initialize 后重试一次
                self.initialize()
                return self.call_tool(name, arguments, _retry=False)
            raise
        rpc = self._parse_rpc(raw)
        if rpc is None:
            raise McpError("empty response")
        if "error" in rpc:
            if _retry:
                self.initialize()
                return self.call_tool(name, arguments, _retry=False)
            raise McpError(f"RPC error: {json.dumps(rpc['error'])[:300]}")
        result = rpc.get("result", {})
        if result.get("isError"):
            raise McpError(f"tool error: {json.dumps(result)[:500]}")
        # content[0].text 通常是 JSON 字符串
        content = result.get("content", [])
        texts = [c.get("text", "") for c in content if c.get("type") == "text"]
        if texts:
            joined = texts[0]
            try:
                return json.loads(joined)
            except json.JSONDecodeError:
                return joined
        return result

    def list_tools(self):
        self._next_id += 1
        payload = {"jsonrpc": "2.0", "id": self._next_id, "method": "tools/list", "params": {}}
        _, raw = self._post(payload, session=True)
        rpc = self._parse_rpc(raw)
        return rpc.get("result", {}).get("tools", [])

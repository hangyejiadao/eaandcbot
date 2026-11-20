"""cTrader Desktop MCP 历史数据下载器（HTTP JSON-RPC，H1 级别）。

通过本机 cTrader Desktop 的 MCP 服务下载 UTC OHLC 数据并写入 CSV。
协议与 `InsideBarMachineLearning/tools/Download-CTraderMcpHistory.ps1` 完全一致：

- 端点：http://127.0.0.1:9876/mcp/（Streamable HTTP，JSON-RPC 2.0）
- initialize 后从响应头取 `Mcp-Session-Id`，后续请求携带 `MCP-Protocol-Version`
- 工具：`get_symbol_details`（校验品种）、`get_trendbars`（分页拉K线，limit=1000）
- 时间窗按 40 天分页，防止单次请求超过条数上限被截断

前置条件：本机运行 cTrader Desktop 且已开启 MCP 服务；否则抛出连接异常。
"""

from __future__ import annotations

import hashlib
import json
import time
import urllib.request
from datetime import datetime, timedelta
from pathlib import Path

# 默认 MCP 端点与协议版本（与仓库现有 PowerShell 下载器保持一致）
DEFAULT_MCP_URL = "http://127.0.0.1:9876/mcp/"
MCP_PROTOCOL_VERSION = "2025-11-25"
# 单次 get_trendbars 的时间窗口（天）与条数上限；H1 下 40 天 ≈ 960 根 < 1000 上限
WINDOW_DAYS = 40
LIMIT_BARS = 1000


class CtraderMcpClient:
    """cTrader MCP 客户端：负责 initialize 会话与 tools/call 调用。"""

    def __init__(self, mcp_url: str = DEFAULT_MCP_URL, timeout: float = 30.0):
        """初始化客户端（不建立连接，连接在 initialize() 时建立）。

        参数：
            mcp_url: MCP 端点地址。
            timeout: 单次 HTTP 请求超时（秒）。
        """
        self.mcp_url = mcp_url
        self.timeout = timeout
        self.session_id: str | None = None

    def _post(self, payload: dict, with_session: bool) -> tuple[dict, dict]:
        """发送一次 JSON-RPC 请求，返回 (解析后的 JSON, 响应头字典)。

        参数：
            payload: JSON-RPC 请求体。
            with_session: 是否携带会话头（initialize 之前为 False）。

        返回：
            (envelope, headers)：响应 JSON 与响应头。

        异常：
            urllib.error.URLError: cTrader 未运行或 MCP 未开启（连接失败）。
            RuntimeError: MCP 返回 error 或响应不是合法 JSON。
        """
        data = json.dumps(payload).encode("utf-8")
        headers = {
            "Accept": "application/json, text/event-stream",
            "Origin": "http://127.0.0.1",
            "Content-Type": "application/json",
        }
        if with_session and self.session_id:
            headers["Mcp-Session-Id"] = self.session_id
            headers["MCP-Protocol-Version"] = MCP_PROTOCOL_VERSION
        req = urllib.request.Request(self.mcp_url, data=data, headers=headers, method="POST")
        with urllib.request.urlopen(req, timeout=self.timeout) as resp:
            body = resp.read().decode("utf-8")
            resp_headers = {k: v for k, v in resp.headers.items()}
        if not body.strip():
            return {}, resp_headers  # 通知类请求（notifications/initialized）无响应体
        envelope = json.loads(body)
        if envelope.get("error"):
            raise RuntimeError(f"MCP 错误: {envelope['error']}")
        return envelope, resp_headers

    def initialize(self, client_name: str = "BreakoutOnnxBot.Research") -> str:
        """建立 MCP 会话并完成初始化握手。

        参数：
            client_name: 客户端标识（写入 initialize 的 clientInfo）。

        返回：
            str: 服务器信息文本（如 "cTrader Desktop 5.x"）。

        异常：
            RuntimeError: 响应头缺少 Mcp-Session-Id（MCP 未开启或端点不对）。
        """
        envelope, headers = self._post(
            {
                "jsonrpc": "2.0",
                "id": 1,
                "method": "initialize",
                "params": {
                    "protocolVersion": MCP_PROTOCOL_VERSION,
                    "capabilities": {},
                    "clientInfo": {"name": client_name, "version": "1.0.0"},
                },
            },
            with_session=False,
        )
        self.session_id = headers.get("Mcp-Session-Id")
        if not self.session_id:
            raise RuntimeError("cTrader MCP 未返回 Mcp-Session-Id 会话头，请确认 MCP 服务已开启")
        # 通知服务器初始化完成（无响应体，忽略返回值）
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"}, with_session=True)
        info = envelope.get("result", {}).get("serverInfo", {})
        return f"{info.get('name', 'cTrader')} {info.get('version', '?')}"

    def call_tool(self, name: str, arguments: dict, request_id: int) -> dict:
        """调用一个 MCP 工具并返回其 JSON 结果。

        参数：
            name: 工具名（get_symbol_details / get_trendbars）。
            arguments: 工具参数字典。
            request_id: JSON-RPC 请求序号（递增即可）。

        返回：
            dict: 工具结果 JSON（cTrader 把结果文本放在 content[0].text 中）。

        异常：
            RuntimeError: 工具执行出错（isError=true）或响应缺失。
        """
        envelope, _ = self._post(
            {
                "jsonrpc": "2.0",
                "id": request_id,
                "method": "tools/call",
                "params": {"name": name, "arguments": arguments},
            },
            with_session=True,
        )
        result = envelope.get("result")
        if result is None:
            raise RuntimeError(f"MCP 调用 {name} 无结果: {envelope}")
        if result.get("isError"):
            raise RuntimeError(f"cTrader 工具 {name} 报错: {result}")
        text = result.get("content", [{}])[0].get("text", "{}")
        return json.loads(text)


def download_history(
    symbol: str,
    timeframe: str,
    from_utc: datetime,
    to_utc: datetime,
    out_csv: str | Path,
    mcp_url: str = DEFAULT_MCP_URL,
    spread_pips: float = 90.0,
) -> dict:
    """从 cTrader Desktop MCP 下载历史K线并写入 CSV。

    参数：
        symbol: cTrader 平台内的品种名（如 GOLD、EURUSD），必须与平台显示一致。
        timeframe: K线周期（本管线固定 h1）。
        from_utc: 下载起点（UTC，含）。
        to_utc: 下载终点（UTC，不含）；建议取整点，避免包含未收盘K线。
        out_csv: 输出 CSV 路径（列：TimeUtc,Open,High,Low,Close,SpreadPips）。
        mcp_url: MCP 端点（默认本机 9876 端口）。
        spread_pips: 点差假设列；cTrader 历史接口不返回点差，沿用仓库下载器的假设值。

    返回：
        dict: 下载元数据（服务器、品种、区间、条数、文件 SHA256 等）。

    异常：
        urllib.error.URLError: cTrader Desktop 未运行或 MCP 未开启。
        RuntimeError: 品种不存在、窗口被截断或未下载到任何K线。

    注意：
        各窗口按时间戳去重合并；零区间（high<=low）坏K线丢弃并计数。
    """
    client = CtraderMcpClient(mcp_url)
    server_info = client.initialize()

    # 1. 校验品种存在；不存在时工具返回错误并抛出
    symbol_info = client.call_tool("get_symbol_details", {"symbolName": symbol}, request_id=2)

    bars: dict[str, dict] = {}  # 按时间戳去重（窗口边界可能重叠）
    discarded = 0
    window_start = from_utc
    request_id = 3
    window_count = 0
    while window_start < to_utc:
        window_end = min(window_start + timedelta(days=WINDOW_DAYS), to_utc)
        result = client.call_tool(
            "get_trendbars",
            {
                "symbolName": symbol,
                "timeframe": timeframe,
                "from": window_start.strftime("%Y-%m-%dT%H:%M:%SZ"),
                "to": window_end.strftime("%Y-%m-%dT%H:%M:%SZ"),
                "limit": LIMIT_BARS,
            },
            request_id,
        )
        if result.get("truncated"):
            raise RuntimeError(
                f"cTrader MCP 窗口被截断 {window_start}..{window_end}；请调小窗口天数"
            )
        for bar in result.get("bars", []):
            hi, lo = float(bar["high"]), float(bar["low"])
            if hi <= lo:  # 零区间坏K线，与仓库 PowerShell 下载器同样丢弃
                discarded += 1
                continue
            bars[bar["timestamp"]] = bar
        window_count += 1
        window_start = window_end
        request_id += 1
        time.sleep(0.1)  # 本地 MCP 限速，避免请求过快

    if not bars:
        raise RuntimeError(f"未下载到任何K线：{symbol} {timeframe} {from_utc}..{to_utc}")

    # 2. 按时间戳升序写入 CSV；价格用 %.8g 保留足够精度
    out_csv = Path(out_csv)
    out_csv.parent.mkdir(parents=True, exist_ok=True)
    lines = ["TimeUtc,Open,High,Low,Close,SpreadPips"]
    for ts in sorted(bars):
        b = bars[ts]
        lines.append(
            f"{ts},{float(b['open']):.8g},{float(b['high']):.8g},"
            f"{float(b['low']):.8g},{float(b['close']):.8g},{spread_pips:.8g}"
        )
    out_csv.write_text("\n".join(lines) + "\n", encoding="utf-8")

    # 3. 计算文件哈希与元数据，供可重复性审计（设计文档 §13.2 数据门禁）
    sha256 = hashlib.sha256(out_csv.read_bytes()).hexdigest()
    sorted_ts = sorted(bars)
    return {
        "source": "cTrader Desktop MCP",
        "mcp_url": mcp_url,
        "server": server_info,
        "symbol": symbol_info.get("name", symbol),
        "timeframe": timeframe,
        "requested_from_utc": from_utc.strftime("%Y-%m-%dT%H:%M:%SZ"),
        "requested_to_utc": to_utc.strftime("%Y-%m-%dT%H:%M:%SZ"),
        "first_bar_utc": sorted_ts[0],
        "last_bar_utc": sorted_ts[-1],
        "bar_count": len(bars),
        "discarded_zero_range_bars": discarded,
        "window_count": window_count,
        "spread_pips_assumption": spread_pips,
        "output_csv": str(out_csv),
        "sha256": sha256,
    }

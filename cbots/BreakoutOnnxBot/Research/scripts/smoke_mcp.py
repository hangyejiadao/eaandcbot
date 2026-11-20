"""cTrader MCP 冒烟测试：初始化会话 -> 查询 GOLD 品种 -> 拉一小段 H1 验证协议。"""

from __future__ import annotations

import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from breakout_ml.ctrader_mcp import CtraderMcpClient  # noqa: E402


def main() -> int:
    """依次执行 initialize / get_symbol_details / get_trendbars 并打印结果。"""
    c = CtraderMcpClient()
    print("server:", c.initialize())

    sym = c.call_tool("get_symbol_details", {"symbolName": "GOLD"}, request_id=2)
    print("symbol:", json.dumps(sym, ensure_ascii=False)[:600])

    bars = c.call_tool(
        "get_trendbars",
        {
            "symbolName": "GOLD",
            "timeframe": "h1",
            "from": "2026-08-01T00:00:00Z",
            "to": "2026-08-03T00:00:00Z",
            "limit": 1000,
        },
        request_id=3,
    )
    rows = bars.get("bars", [])
    print("bars:", len(rows), "truncated:", bars.get("truncated"))
    if rows:
        print("first:", json.dumps(rows[0], ensure_ascii=False))
        print("last:", json.dumps(rows[-1], ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

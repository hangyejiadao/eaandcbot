"""探测：工具 schema、市场观察品种列表、XAUUSD/XAGUSD 数据可用起始时间。"""
import json
import sys

sys.path.insert(0, "src")
from mcp_client import McpClient

client = McpClient()
tools = client.list_tools()
for t in tools:
    if t["name"] in ("get_marketwatch_symbols", "get_chart_history", "get_trading_account_info"):
        print(f"== schema {t['name']} ==")
        print(json.dumps(t.get("inputSchema", {}), ensure_ascii=False)[:1000])

for cand in ["XAUUSD", "XAGUSD", "USDX", "DXY", "USDOLLAR", "DX", "EURUSD", "USDJPY"]:
    try:
        r = client.call_tool("get_marketwatch_symbols", {"symbol": cand})
        print(f"== symbol {cand}: {json.dumps(r, ensure_ascii=False)[:400]}")
    except Exception as e:
        print(f"== symbol {cand}: ERROR {e}")

for symbol, period in [("XAUUSD", "H4"), ("XAUUSD", "D1"), ("XAGUSD", "H4"), ("XAGUSD", "D1")]:
    try:
        r = client.call_tool("get_chart_history", {
            "symbol": symbol, "period": period,
            "datetime_from": "1990-01-01T00:00:00Z",
            "datetime_to": "1990-02-01T00:00:00Z",
            "limit": 5,
        })
        if isinstance(r, dict):
            print(f"== {symbol} {period}: ok={r.get('ok')} data_available_from={r.get('data_available_from')} keys={list(r.keys())}")
        else:
            print(f"== {symbol} {period}: non-dict response: {str(r)[:200]}")
    except Exception as e:
        print(f"== {symbol} {period}: ERROR {e}")

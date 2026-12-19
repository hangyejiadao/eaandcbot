# -*- coding: utf-8 -*-
"""TradeX 内置 MCP(应用服务):无需配置,站内 Agent 自动可用,
同时经 POST /mcp/tradex 暴露标准 Streamable HTTP JSON-RPC
(initialize/ping/tools/list/tools/call)供外部 MCP 客户端直连。

能力口径(摸清进程内 EmbeddedTradeX 后定版):
- 行情:K 线走内嵌引擎 get_bars(source=mt5 等),报价走 MT5 网关,
  品种目录/搜索/数据源/状态/健康/日志走引擎等价方法;
- 指标:后端按 K 线计算 MA/EMA/RSI/MACD/BOLL/ATR 数值;
  「加/移除指标」写入 Agent 图表状态并下发命令给已打开的
  TradeX 页面(注入脚本轮询 /api/tradex/agent-commands 并尝试
  应用、弹提示),状态持久化在 sidecar;
- Pine:复用 pine_scripts 表列出/读取/保存/删除;「运行」=
  把脚本设为草稿并下发打开命令,不自动执行交易类脚本;
- 图表状态:品种/周期切换写状态+下发命令;布局/指标模板
  复用 tradex_chart_layouts 表列出/读取/保存/删除;
- 画线/标记:写入状态 drawings 并下发命令(纯前端画线对象
  的像素级渲染由 TradeX 前端决定,后端保证数据与命令送达);
- 订单流:delta/footprint/profile 走引擎 orderflow 方法;
- 回测:TradeX 后端无回测引擎端点,提供 pine_backtest_info
  如实说明并回脚本信息,不假装有回测结果。
安全边界:只操作 TradeX 图表/数据/脚本,不下单、不碰交易通道。
"""
from __future__ import annotations

import json
import math
import re
import threading
import time
import uuid

from ..domain import indicators as ind
from ..infrastructure.persistence import sidecar
from .errors import ServiceError

_STATE_KEY = "tradex_agent_state"
_MANUAL_DRAWINGS_KEY = "tradex_manual_drawings"

_SR_TEXT_RE = re.compile(r"^(支撑|阻力|压力)\s*-?\d")
_SR_COLORS = {"#26a69a", "#ef5350"}


def _is_sr_signature(drawing) -> bool:
    """AI 支撑/阻力线签名:hline+虚线+支撑绿/阻力红+文字
    「支撑 3657.40」。布局 autosave/手动存储混入的 AI 线副本靠
    签名识别(与注入脚本 isSrLine 同口径),手动存储一律不收。"""
    if not isinstance(drawing, dict) or drawing.get("type") != "hline":
        return False
    style = drawing.get("style") or {}
    text = (drawing.get("text") or {}).get("value") or ""
    return (style.get("lineStyle") == "dashed"
            and str(style.get("lineColor") or "").lower() in _SR_COLORS
            and bool(_SR_TEXT_RE.match(str(text))))


def _cleanse_manual_book(book):
    """剔除手动存储里的 AI 签名线副本,返回 (清洗后 book, 是否改动)。"""
    if not isinstance(book, dict):
        return {}, False
    clean, changed = {}, False
    for sym, doc in book.items():
        if not isinstance(doc, dict):
            changed = True
            continue
        drawings = doc.get("drawings")
        if not isinstance(drawings, list):
            changed = True
            continue
        kept = [d for d in drawings
                if isinstance(d, dict) and not _is_sr_signature(d)]
        if len(kept) != len(drawings):
            changed = True
        if kept:
            clean[str(sym).upper()] = {
                "version": doc.get("version") or 1, "drawings": kept}
        elif drawings:
            changed = True
    return clean, changed
_TFS = ("M1", "M5", "M15", "M30", "H1", "H4", "D1", "W1", "MN1")
_lock = threading.Lock()


def _tool(name, desc, props=None, required=None):
    return {"name": name, "description": desc,
            "inputSchema": {"type": "object",
                            "properties": props or {},
                            "required": required or []}}


_S = {"type": "string"}
_I = {"type": "integer"}
_N = {"type": "number"}
_O = {"type": "object"}
TOOLS = [
    _tool("tradex_status", "TradeX 引擎状态(是否就绪/数据源状态)"),
    _tool("tradex_health", "TradeX 健康报告"),
    _tool("tradex_sources", "TradeX 数据源清单"),
    _tool("tradex_symbols", "TradeX 品种目录(可按关键字过滤,截断返回)",
          {"keyword": _S, "limit": _I}),
    _tool("tradex_search_instruments", "搜索 TradeX 品种",
          {"q": _S, "cat": _S, "broker": _S, "limit": _I}),
    _tool("tradex_quote", "单品种实时报价 Bid/Ask/点差(MT5)",
          {"symbol": _S}, ["symbol"]),
    _tool("tradex_bars", "K 线数据(品种/周期/根数,source 默认 mt5)",
          {"symbol": _S, "timeframe": _S, "limit": _I, "source": _S},
          ["symbol"]),
    _tool("tradex_indicator_values",
          "按 K 线计算指标数值:MA/EMA/RSI/MACD/BOLL/ATR",
          {"symbol": _S, "timeframe": _S, "indicator": _S,
           "params": _O, "limit": _I}, ["symbol", "indicator"]),
    _tool("tradex_chart_state", "读取 Agent 图表状态(品种/周期/指标/画线)"),
    _tool("tradex_switch_symbol", "切换 TradeX 图表品种(可带周期)",
          {"symbol": _S, "timeframe": _S}, ["symbol"]),
    _tool("tradex_switch_timeframe", "切换 TradeX 图表周期",
          {"timeframe": _S}, ["timeframe"]),
    _tool("tradex_add_indicator", "给图表加指标(如 RSI/MA/MACD/BOLL/ATR)",
          {"name": _S, "params": _O}, ["name"]),
    _tool("tradex_remove_indicator", "移除图表指标(按名称或 id)",
          {"name": _S}, ["name"]),
    _tool("tradex_add_drawing",
          "添加画线/标记(horizontal_line/trend_line/text 等,含价格/时间/文本)",
          {"type": _S, "price": _N, "price2": _N, "time": _I,
           "time2": _I, "text": _S}, ["type"]),
    _tool("tradex_list_drawings", "列出 Agent 画线/标记"),
    _tool("tradex_clear_drawings",
          "清空 Agent 画线/标记(kind=sr 只清支撑阻力线)",
          {"kind": _S}),
    _tool("tradex_draw_support_resistance",
          "按近期 K 线摆动高低点聚类算支撑/阻力关键位并画到 "
          "TradeX 图表(水平线+标注,支撑绿/阻力红;重复调用先清旧线)",
          {"symbol": _S, "timeframe": _S}),
    _tool("tradex_pine_list", "列出 Pine 脚本(不含源码全文)"),
    _tool("tradex_pine_get", "读取 Pine 脚本源码(按 id 或名称)",
          {"id": _S, "name": _S}),
    _tool("tradex_pine_save", "保存 Pine 脚本(新建或按 id 更新,不自动执行)",
          {"name": _S, "source": _S, "id": _S}, ["name", "source"]),
    _tool("tradex_pine_delete", "删除 Pine 脚本(按 id)",
          {"id": _S}, ["id"]),
    _tool("tradex_pine_run",
          "把 Pine 脚本设为当前草稿并下发到 TradeX 页面打开(不自动下单)",
          {"id": _S, "name": _S}),
    _tool("tradex_layouts_list", "列出图表布局与指标模板"),
    _tool("tradex_layout_get", "读取布局/模板文档(kind=layouts|templates)",
          {"kind": _S, "id": _S}, ["id"]),
    _tool("tradex_layout_save", "保存布局/模板文档",
          {"kind": _S, "name": _S, "doc": _O, "id": _S},
          ["name", "doc"]),
    _tool("tradex_layout_delete", "删除布局/模板",
          {"kind": _S, "id": _S}, ["id"]),
    _tool("tradex_orderflow_delta", "订单流 Delta",
          {"symbol": _S, "timeframe": _S}),
    _tool("tradex_orderflow_footprint", "订单流 Footprint",
          {"symbol": _S, "timeframe": _S}),
    _tool("tradex_orderflow_profile", "订单流 Profile(成交量分布)",
          {"symbol": _S, "timeframe": _S}),
    _tool("tradex_logs", "TradeX 引擎日志(brief 摘要)",
          {"since": _S}),
    _tool("tradex_backtest_info",
          "回测能力说明:后端无回测端点时的如实口径与脚本信息",
          {"id": _S, "name": _S}),
]
_TOOL_NAMES = {t["name"] for t in TOOLS}


def _default_state():
    return {"symbol": "XAUUSD", "timeframe": "H1", "indicators": [],
            "drawings": [], "commands": [], "seq": 0,
            "updated_at": 0}


class TradeXMcpService:
    def __init__(self, tradex, quote_fn=None):
        self._tradex = tradex
        self._quote_fn = quote_fn

    # ---------- 状态 ----------
    def _load_state(self):
        try:
            raw = sidecar.get_setting(_STATE_KEY, "")
            data = json.loads(raw) if raw else {}
        except Exception:
            data = {}
        state = _default_state()
        if isinstance(data, dict):
            state.update({k: data[k] for k in state if k in data})
        return state

    def _save_state(self, state):
        state["updated_at"] = int(time.time())
        state["commands"] = state.get("commands", [])[-100:]
        sidecar.set_setting(_STATE_KEY,
                            json.dumps(state, ensure_ascii=False))

    def _enqueue(self, state, cmd_type, payload):
        state["seq"] = int(state.get("seq") or 0) + 1
        cmd = {"seq": state["seq"], "id": uuid.uuid4().hex[:12],
               "type": cmd_type, "payload": payload,
               "created_at": int(time.time()), "acked": False}
        state.setdefault("commands", []).append(cmd)
        return cmd

    def chart_state(self):
        with _lock:
            s = self._load_state()
        return {k: s[k] for k in ("symbol", "timeframe", "indicators",
                                  "drawings", "seq", "updated_at")}

    def commands_since(self, since=0):
        with _lock:
            s = self._load_state()
        cmds = [c for c in s.get("commands", [])
                if int(c.get("seq") or 0) > int(since or 0)]
        return {"commands": cmds, "seq": s.get("seq", 0),
                "state": self.chart_state()}

    def ack_commands(self, seq):
        with _lock:
            s = self._load_state()
            for c in s.get("commands", []):
                if int(c.get("seq") or 0) <= int(seq or 0):
                    c["acked"] = True
            self._save_state(s)
        return {"ok": True, "seq": s.get("seq", 0)}

    def remove_drawings(self, ids):
        """用户在图表上手动删除 AI 画线后同步回服务端:把对应条目
        从 state.drawings 移除,注入脚本对账不再补画(尊重手动删除)。
        ids 为画线 id 列表;不存在的 id 忽略,幂等。"""
        want = {str(i) for i in (ids or []) if i}
        with _lock:
            s = self._load_state()
            before = len(s["drawings"])
            s["drawings"] = [d for d in s["drawings"]
                             if str(d.get("id")) not in want]
            removed = before - len(s["drawings"])
            if removed:
                self._save_state(s)
        return {"ok": True, "removed": removed,
                "drawings": s["drawings"]}

    # ---------- 手动画线持久化(与 AI 线 state.drawings 独立) ----------
    # 存 Vela drawBook 文档:{品种: {version, drawings:[...]}}。
    # 注入脚本保存前已剔除 AI 线,恢复时整表回灌 drawBook;
    # 「清除支撑阻力」只清 AI 线,不动这里。
    def manual_drawings(self):
        try:
            raw = sidecar.get_setting(_MANUAL_DRAWINGS_KEY, "")
            data = json.loads(raw) if raw else {}
        except Exception:
            data = {}
        book, changed = _cleanse_manual_book(
            data if isinstance(data, dict) else {})
        if changed:
            # 存量副本自愈:读到混入的 AI 线就清洗回写,不再恢复出来
            with _lock:
                sidecar.set_setting(
                    _MANUAL_DRAWINGS_KEY,
                    json.dumps(book, ensure_ascii=False))
        return {"book": book}

    def save_manual_drawings(self, book):
        if not isinstance(book, dict):
            raise ServiceError("book 必须是对象", 400)
        clean = {}
        for sym, doc in book.items():
            if not isinstance(doc, dict):
                continue
            drawings = doc.get("drawings")
            if not isinstance(drawings, list):
                continue
            clean[str(sym).upper()] = {
                "version": doc.get("version") or 1,
                "drawings": [d for d in drawings
                             if isinstance(d, dict)
                             and not _is_sr_signature(d)][:500]}
        raw = json.dumps(clean, ensure_ascii=False)
        if len(raw) > 2_000_000:
            raise ServiceError("手动画线数据过大", 413)
        with _lock:
            sidecar.set_setting(_MANUAL_DRAWINGS_KEY, raw)
        return {"ok": True, "symbols": len(clean),
                "drawings": sum(len(d["drawings"])
                                for d in clean.values())}

    # ---------- 工具实现 ----------
    def _require_engine(self):
        if not getattr(self._tradex, "is_ready", False):
            raise ServiceError(
                "TradeX 引擎未就绪:"
                + (getattr(self._tradex, "error", "") or "未启动"), 503)

    def _bars(self, symbol, tf, limit, source="mt5"):
        self._require_engine()
        tf = (tf or "H1").upper()
        if tf not in _TFS:
            raise ServiceError(f"不支持的周期:{tf}(可选 {'/'.join(_TFS)})", 400)
        limit = max(1, min(2000, int(limit or 300)))
        code, body, _ = self._tradex.get_bars(
            source or "mt5", symbol.upper(), tf, limit)
        try:
            data = json.loads(body.decode("utf-8"))
        except Exception:
            raise ServiceError("TradeX K 线返回无法解析", 502)
        if code != 200 or isinstance(data, dict):
            msg = data.get("error") if isinstance(data, dict) else code
            raise ServiceError(f"TradeX K 线获取失败:{msg}", 502)
        return data

    def call_tool(self, name, args=None):
        args = args or {}
        if name not in _TOOL_NAMES:
            raise ServiceError(f"未知工具:{name}", 400)
        fn = getattr(self, "_t_" + name[len("tradex_"):], None)
        if fn is None:
            raise ServiceError(f"工具未实现:{name}", 501)
        return fn(args)

    def _t_status(self, a):
        if not getattr(self._tradex, "is_ready", False):
            return {"online": False,
                    "error": getattr(self._tradex, "error", "")}
        return {"online": True, **self._tradex.get_status()}

    def _t_health(self, a):
        self._require_engine(); return self._tradex.get_health()

    def _t_sources(self, a):
        self._require_engine(); return self._tradex.get_sources()

    def _t_symbols(self, a):
        self._require_engine()
        data = self._tradex.get_symbols(0)
        syms = data.get("symbols") or []
        kw = str(a.get("keyword") or "").upper()
        if kw:
            syms = [s for s in syms if kw in str(s).upper()]
        limit = max(1, min(1000, int(a.get("limit") or 200)))
        return {"total": len(syms), "symbols": syms[:limit],
                "mt5": data.get("mt5")}

    def _t_search_instruments(self, a):
        self._require_engine()
        code, data = self._tradex.search_instruments(
            str(a.get("q") or ""), str(a.get("cat") or ""),
            str(a.get("broker") or ""), "0",
            str(max(1, min(500, int(a.get("limit") or 50)))))
        if code != 200:
            raise ServiceError(str(data.get("error") or code), code)
        return data

    def _t_quote(self, a):
        symbol = str(a.get("symbol") or "").strip().upper()
        if not symbol:
            raise ServiceError("symbol 必填", 400)
        if self._quote_fn is None:
            raise ServiceError("报价通道未装配", 503)
        return self._quote_fn(symbol)

    def _t_bars(self, a):
        bars = self._bars(str(a.get("symbol") or ""),
                          a.get("timeframe"), a.get("limit"),
                          a.get("source"))
        return {"symbol": str(a.get("symbol")).upper(),
                "timeframe": (a.get("timeframe") or "H1").upper(),
                "count": len(bars), "bars": bars}

    def _t_indicator_values(self, a):
        symbol = str(a.get("symbol") or "").upper()
        name = str(a.get("indicator") or "").upper()
        params = a.get("params") or {}
        bars = self._bars(symbol, a.get("timeframe"),
                          max(300, int(a.get("limit") or 300)))
        closes = [float(b["close"]) for b in bars]
        out = {"symbol": symbol, "indicator": name,
               "timeframe": (a.get("timeframe") or "H1").upper(),
               "last_close": closes[-1] if closes else None}
        def last(vals):
            for v in reversed(vals or []):
                if v is not None:
                    return v
            return None
        if name in ("MA", "SMA"):
            p = int(params.get("period") or 20)
            out["period"] = p; out["value"] = last(ind.sma(closes, p))
        elif name == "EMA":
            p = int(params.get("period") or 20)
            out["period"] = p; out["value"] = last(ind.ema(closes, p))
        elif name == "RSI":
            p = int(params.get("period") or 14)
            out["period"] = p; out["value"] = last(ind.rsi(closes, p))
        elif name == "MACD":
            fast = int(params.get("fast") or 12)
            slow = int(params.get("slow") or 26)
            sig = int(params.get("signal") or 9)
            dif, dea = ind.macd(closes, fast, slow, sig)
            d, e = last(dif), last(dea)
            out.update({"dif": d, "dea": e,
                        "hist": (d - e) if d is not None and e is not None else None})
        elif name in ("BOLL", "BB", "BOLLINGER"):
            p = int(params.get("period") or 20)
            k = float(params.get("std") or 2)
            mid = ind.sma(closes, p)
            m = last(mid)
            window = closes[-p:]
            sd = math.sqrt(sum((x - sum(window)/len(window))**2
                               for x in window) / len(window)) \
                if window else 0
            out.update({"period": p, "mid": m,
                        "upper": (m + k * sd) if m else None,
                        "lower": (m - k * sd) if m else None})
        elif name == "ATR":
            p = int(params.get("period") or 14)
            trs = []
            for i in range(1, len(bars)):
                h, l, pc = (float(bars[i]["high"]),
                            float(bars[i]["low"]),
                            float(bars[i-1]["close"]))
                trs.append(max(h - l, abs(h - pc), abs(l - pc)))
            out["period"] = p
            out["value"] = (sum(trs[-p:]) / len(trs[-p:])) if trs else None
        else:
            raise ServiceError(
                f"不支持的指标:{name}(可选 MA/EMA/RSI/MACD/BOLL/ATR)", 400)
        return out

    def _t_chart_state(self, a):
        return self.chart_state()

    def _switch(self, symbol=None, timeframe=None):
        with _lock:
            s = self._load_state()
            if symbol:
                s["symbol"] = symbol.upper()
            if timeframe:
                tf = timeframe.upper()
                if tf not in _TFS:
                    raise ServiceError(f"不支持的周期:{tf}", 400)
                s["timeframe"] = tf
            cmd = self._enqueue(s, "switch", {
                "symbol": s["symbol"], "timeframe": s["timeframe"]})
            self._save_state(s)
        return {"ok": True, "symbol": s["symbol"],
                "timeframe": s["timeframe"], "command_seq": cmd["seq"],
                "note": "已写入图表状态并下发命令;已打开的 TradeX "
                        "页面会收到提示并尝试应用,未打开时下次打开生效"}

    def _t_switch_symbol(self, a):
        sym = str(a.get("symbol") or "").strip()
        if not sym:
            raise ServiceError("symbol 必填", 400)
        return self._switch(sym, a.get("timeframe"))

    def _t_switch_timeframe(self, a):
        return self._switch(None, str(a.get("timeframe") or ""))

    def _t_add_indicator(self, a):
        name = str(a.get("name") or "").strip().upper()
        if not name:
            raise ServiceError("name 必填", 400)
        with _lock:
            s = self._load_state()
            item = {"id": uuid.uuid4().hex[:8], "name": name,
                    "params": a.get("params") or {}}
            s["indicators"] = [i for i in s["indicators"]
                               if i.get("name") != name] + [item]
            cmd = self._enqueue(s, "add_indicator", item)
            self._save_state(s)
        return {"ok": True, "indicator": item,
                "command_seq": cmd["seq"],
                "indicators": s["indicators"]}

    def _t_remove_indicator(self, a):
        name = str(a.get("name") or "").strip().upper()
        with _lock:
            s = self._load_state()
            before = len(s["indicators"])
            s["indicators"] = [i for i in s["indicators"]
                               if i.get("name") != name
                               and i.get("id") != a.get("name")]
            cmd = self._enqueue(s, "remove_indicator", {"name": name})
            self._save_state(s)
        return {"ok": True, "removed": before - len(s["indicators"]),
                "command_seq": cmd["seq"],
                "indicators": s["indicators"]}

    _DRAWING_ALIASES = {
        "horizontal_line": "hline", "horizontalline": "hline",
        "horizontal": "hline", "hline": "hline",
        "trend_line": "trendline", "trendline": "trendline",
        "horizontal_ray": "hray", "hray": "hray",
        "text": "text", "label": "text",
    }

    def _t_add_drawing(self, a):
        dtype = str(a.get("type") or "").strip()
        if not dtype:
            raise ServiceError("type 必填", 400)
        dtype = self._DRAWING_ALIASES.get(dtype.lower(), dtype.lower())
        text = str(a.get("text") or "")
        kind = str(a.get("kind") or "")
        if not kind:
            if "支撑" in text:
                kind = "support"
            elif "阻力" in text or "压力" in text:
                kind = "resistance"
        with _lock:
            s = self._load_state()
            item = {"id": uuid.uuid4().hex[:8], "type": dtype,
                    "kind": kind,
                    "symbol": str(a.get("symbol") or s["symbol"]).upper(),
                    "timeframe": s["timeframe"],
                    "price": a.get("price"), "price2": a.get("price2"),
                    "time": a.get("time"), "time2": a.get("time2"),
                    "text": text}
            s["drawings"].append(item)
            cmd = self._enqueue(s, "add_drawing", item)
            self._save_state(s)
        return {"ok": True, "drawing": item, "command_seq": cmd["seq"],
                "note": "画线已写入状态;已打开的 TradeX 图表页约 3 秒内"
                        "自动画出,未打开时打开图表即显示"}

    def _t_list_drawings(self, a):
        return {"drawings": self.chart_state()["drawings"]}

    def _t_clear_drawings(self, a):
        kind = str(a.get("kind") or "")
        with _lock:
            s = self._load_state()
            before = len(s["drawings"])
            if kind == "sr":
                s["drawings"] = [d for d in s["drawings"]
                                 if d.get("kind") not in
                                 ("support", "resistance", "sr")]
            elif kind:
                s["drawings"] = [d for d in s["drawings"]
                                 if d.get("kind") != kind]
            else:
                s["drawings"] = []
            cmd = self._enqueue(s, "clear_drawings", {"kind": kind})
            self._save_state(s)
        return {"ok": True, "cleared": before - len(s["drawings"]),
                "command_seq": cmd["seq"]}

    @staticmethod
    def _support_resistance_levels(bars):
        """摆动高低点(5 根分形)按 0.35*ATR 聚类,按触碰次数与
        新近程度排序,取现价上方最近 3 个阻力、下方最近 3 个支撑。
        不足时用近 50/200 根区间高低点补位。"""
        closes = [float(b["close"]) for b in bars]
        highs = [float(b["high"]) for b in bars]
        lows = [float(b["low"]) for b in bars]
        last = closes[-1]
        trs = [max(highs[i] - lows[i], abs(highs[i] - closes[i - 1]),
                   abs(lows[i] - closes[i - 1]))
               for i in range(1, len(bars))]
        atr = sum(trs[-14:]) / max(1, len(trs[-14:])) or last * 0.001
        tol = max(atr * 0.35, last * 0.0002)
        swings = []  # (price, index, is_high)
        start = max(2, len(bars) - 220)
        for i in range(start, len(bars) - 2):
            if highs[i] == max(highs[i - 2:i + 3]):
                swings.append((highs[i], i, True))
            if lows[i] == min(lows[i - 2:i + 3]):
                swings.append((lows[i], i, False))
        clusters = []
        for price, idx, is_high in swings:
            hit = None
            for c in clusters:
                if abs(c["price"] - price) <= tol:
                    hit = c
                    break
            if hit is None:
                clusters.append({"price": price, "touches": 1,
                                 "last_idx": idx, "highs": int(is_high),
                                 "lows": int(not is_high)})
            else:
                n = hit["touches"]
                hit["price"] = (hit["price"] * n + price) / (n + 1)
                hit["touches"] = n + 1
                hit["last_idx"] = max(hit["last_idx"], idx)
                hit["highs"] += int(is_high)
                hit["lows"] += int(not is_high)
        for n in (50, 200):
            seg_h = max(highs[-n:]); seg_l = min(lows[-n:])
            for price, is_high in ((seg_h, True), (seg_l, False)):
                if all(abs(c["price"] - price) > tol for c in clusters):
                    clusters.append({"price": price, "touches": 1,
                                     "last_idx": len(bars) - 1,
                                     "highs": int(is_high),
                                     "lows": int(not is_high),
                                     "range": n})
        decimals = 2 if last >= 100 else 3 if last >= 10 else 5
        gap = atr * 0.08

        def pick(cands, reverse):
            # 先按距离取最近 6 个,再按触碰次数保留更强的 3 个,最后按价排序
            near = sorted(cands, key=lambda c: abs(c["price"] - last))[:6]
            strong = sorted(near, key=lambda c: (-c["touches"],
                                                 -c["last_idx"]))[:3]
            return sorted(strong, key=lambda c: c["price"],
                          reverse=reverse)

        def fmt(c):
            return {"price": round(c["price"], decimals),
                    "touches": c["touches"]}

        resistance = [fmt(c) for c in pick(
            [c for c in clusters if c["price"] > last + gap], False)]
        support = [fmt(c) for c in pick(
            [c for c in clusters if c["price"] < last - gap], True)]
        return {"last": round(last, decimals), "atr": round(atr, decimals),
                "decimals": decimals, "support": support,
                "resistance": resistance}

    def _t_draw_support_resistance(self, a):
        with _lock:
            s0 = self._load_state()
        symbol = str(a.get("symbol") or s0["symbol"]).upper()
        tf = str(a.get("timeframe") or s0["timeframe"] or "H4").upper()
        bars = self._bars(symbol, tf, 300)
        if len(bars) < 30:
            raise ServiceError(f"{symbol} {tf} K 线不足,算不了关键位", 502)
        lv = self._support_resistance_levels(bars)
        dec = lv["decimals"]
        with _lock:
            s = self._load_state()
            s["symbol"] = symbol
            s["timeframe"] = tf
            s["drawings"] = [d for d in s["drawings"]
                             if not (d.get("kind") in
                                     ("support", "resistance", "sr")
                                     and d.get("symbol") == symbol)]
            items = []
            for kind, label in (("support", "支撑"),
                                ("resistance", "阻力")):
                for c in lv[kind]:
                    item = {"id": uuid.uuid4().hex[:8], "type": "hline",
                            "kind": kind, "symbol": symbol,
                            "timeframe": tf, "price": c["price"],
                            "price2": None, "time": None, "time2": None,
                            "text": f"{label} {c['price']:.{dec}f}"}
                    s["drawings"].append(item)
                    items.append(item)
            cmd = self._enqueue(s, "draw_support_resistance", {
                "symbol": symbol, "timeframe": tf,
                "support": lv["support"], "resistance": lv["resistance"]})
            self._save_state(s)
        return {"ok": True, "symbol": symbol, "timeframe": tf,
                "last": lv["last"], "atr": lv["atr"],
                "support": lv["support"], "resistance": lv["resistance"],
                "drawings": items, "command_seq": cmd["seq"],
                "note": "支撑/阻力线已写入状态;已打开的 TradeX 图表页"
                        "约 3 秒内自动画出(支撑绿/阻力红),未打开时"
                        "打开图表即显示"}

    def _pine_find(self, a):
        scripts = sidecar.list_pine_scripts()
        sid = str(a.get("id") or "").strip()
        name = str(a.get("name") or "").strip()
        for sc in scripts:
            if sid and sc.get("id") == sid:
                return sc
            if name and sc.get("name") == name:
                return sc
        if sid:
            got = sidecar.get_pine_script(sid)
            if got:
                return got
        raise ServiceError("Pine 脚本不存在(请先 tradex_pine_list)", 404)

    def _t_pine_list(self, a):
        scripts = sidecar.list_pine_scripts()
        return {"count": len(scripts), "scripts": [
            {k: sc.get(k) for k in ("id", "name", "pine", "updated")}
            for sc in scripts]}

    def _t_pine_get(self, a):
        sc = self._pine_find(a)
        full = sidecar.get_pine_script(sc["id"]) or sc
        return full

    def _t_pine_save(self, a):
        name = str(a.get("name") or "").strip()
        source = a.get("source")
        if not name or not isinstance(source, str):
            raise ServiceError("name 与 source(字符串)必填", 400)
        if len(source.encode("utf-8")) > 2_000_000:
            raise ServiceError("单个脚本超过 2 MB 上限", 400)
        sid = str(a.get("id") or "").strip() or uuid.uuid4().hex[:12]
        saved = sidecar.upsert_pine_script(sid, name, source)
        return {"ok": True, "script": {
            k: saved.get(k) for k in ("id", "name", "pine", "updated")},
            "note": "已保存,未自动执行"}

    def _t_pine_delete(self, a):
        sid = str(a.get("id") or "").strip()
        return {"ok": True, "id": sid,
                "deleted": sidecar.delete_pine_script(sid)}

    def _t_pine_run(self, a, username=""):
        sc = self._pine_find(a)
        full = sidecar.get_pine_script(sc["id"]) or sc
        draft = {"id": full.get("id"), "name": full.get("name"),
                 "source": full.get("source") or ""}
        sidecar.save_pine_draft(username, draft, None)
        with _lock:
            s = self._load_state()
            cmd = self._enqueue(s, "pine_run", {
                "id": full.get("id"), "name": full.get("name")})
            self._save_state(s)
        return {"ok": True, "id": full.get("id"),
                "name": full.get("name"), "command_seq": cmd["seq"],
                "note": "已设为当前草稿并下发打开命令;脚本在 TradeX "
                        "页面内运行,不自动下单"}

    def _t_layouts_list(self, a):
        return sidecar.list_tradex_layouts()

    def _t_layout_get(self, a):
        doc = sidecar.get_tradex_layout(
            str(a.get("kind") or "layouts"), str(a.get("id") or ""))
        if doc is None:
            raise ServiceError("布局/模板不存在", 404)
        return doc

    def _t_layout_save(self, a):
        body = json.dumps({
            "kind": str(a.get("kind") or "layouts"),
            "id": str(a.get("id") or ""),
            "name": str(a.get("name") or ""),
            "summary": str(a.get("summary") or ""),
            "doc": a.get("doc") or {}}).encode("utf-8")
        code, data = sidecar.handle_tradex_layouts_post(
            "/api/layouts/save", body)
        if code != 200:
            raise ServiceError(str(data.get("error") or code), code)
        return data

    def _t_layout_delete(self, a):
        body = json.dumps({
            "kind": str(a.get("kind") or "layouts"),
            "id": str(a.get("id") or "")}).encode("utf-8")
        code, data = sidecar.handle_tradex_layouts_post(
            "/api/layouts/delete", body)
        if code != 200:
            raise ServiceError(str(data.get("error") or code), code)
        return data

    def _orderflow(self, a, method):
        self._require_engine()
        q = {"symbol": str(a.get("symbol") or "XAUUSD").upper(),
             "tf": str(a.get("timeframe") or "M5").upper()}
        code, data = getattr(self._tradex, method)(q)
        if code != 200:
            raise ServiceError(str(data.get("error") or code), code)
        return data

    def _t_orderflow_delta(self, a):
        return self._orderflow(a, "get_orderflow_delta")

    def _t_orderflow_footprint(self, a):
        return self._orderflow(a, "get_orderflow_footprint")

    def _t_orderflow_profile(self, a):
        return self._orderflow(a, "get_orderflow_profile")

    def _t_logs(self, a):
        self._require_engine()
        return self._tradex.get_logs(str(a.get("since") or "0"),
                                     brief=True)

    def _t_backtest_info(self, a):
        info = {"supported": False,
                "note": "TradeX 后端没有回测引擎端点,策略回测在 "
                        "TradeX 前端 Pine 编辑器内运行;Agent 可保存/"
                        "打开脚本(tradex_pine_save/tradex_pine_run),"
                        "回测结果需在页面查看,后端不编造结果"}
        if a.get("id") or a.get("name"):
            try:
                sc = self._pine_find(a)
                info["script"] = {k: sc.get(k) for k in
                                  ("id", "name", "pine", "updated")}
            except ServiceError:
                pass
        return info

    # ---------- JSON-RPC ----------
    def handle_rpc(self, payload):
        method = payload.get("method", "")
        if "id" not in payload:
            return 202, None
        rid = payload.get("id")
        try:
            if method == "initialize":
                result = {
                    "protocolVersion": (payload.get("params") or {}).get(
                        "protocolVersion", "2025-03-26"),
                    "capabilities": {"tools": {}},
                    "serverInfo": {"name": "OpenOrders.TradeX",
                                   "version": "1.0"}}
            elif method == "ping":
                result = {}
            elif method == "tools/list":
                result = {"tools": TOOLS}
            elif method == "tools/call":
                params = payload.get("params") or {}
                data = self.call_tool(params.get("name", ""),
                                      params.get("arguments") or {})
                result = {"content": [{"type": "text", "text":
                          json.dumps(data, ensure_ascii=False,
                                     default=str)}],
                          "isError": False}
            else:
                return 200, {"jsonrpc": "2.0", "id": rid, "error": {
                    "code": -32601, "message": f"未知方法:{method}"}}
        except ServiceError as e:
            return 200, {"jsonrpc": "2.0", "id": rid, "result": {
                "content": [{"type": "text", "text": e.message}],
                "isError": True}}
        except Exception as e:
            return 200, {"jsonrpc": "2.0", "id": rid, "result": {
                "content": [{"type": "text",
                             "text": f"TradeX MCP 调用失败:{e}"}],
                "isError": True}}
        return 200, {"jsonrpc": "2.0", "id": rid, "result": result}


# ---------- 确定性指令层 ----------
_TF_RE = r"(M1|M5|M15|M30|H1|H4|D1|W1|MN1)"
_SYM_RE = r"([A-Za-z]{3,10}(?:USD|JPY|GBP|EUR|CHF|CAD|AUD|NZD)?|\d{2,6})"


def parse_tradex_command(text):
    """解析「Tradex 切换 XAUUSD H1」「Tradex 加 RSI」等指令,
    返回 (工具名, 参数) 或 None。只认带 tradex/图表 前缀的短句,
    避免误伤普通对话。"""
    t = (text or "").strip()
    if not t or len(t) > 120:
        return None
    low = t.lower()
    # 画支撑阻力/清画线不要求 tradex 前缀:「画支撑阻力」必命中,
    # 这是用户实测原话;要求动词+对象,避免误伤行情分析提问。
    if re.search(r"(清除|清空|去掉|删除|移除|擦掉).{0,6}"
                 r"(支撑|阻力|压力|关键位)", t):
        return ("tradex_clear_drawings", {"kind": "sr"})
    if re.search(r"(清除|清空|去掉|删除|移除|擦掉).{0,6}"
                 r"(画线|线条|标记)", t):
        return ("tradex_clear_drawings", {})
    if re.search(r"(画|标|标注|显示|加上|添加).{0,16}"
                 r"(支撑|阻力|压力位|关键位)", t) or \
            re.search(r"(支撑|阻力).{0,4}(画|标).{0,4}(上|出来|一下)", t):
        args = {}
        sm = re.search(r"\b([A-Za-z]{6})\b", t)
        if sm and sm.group(1).upper() not in ("TRADEX",):
            args["symbol"] = sm.group(1).upper()
        tm = re.search(_TF_RE, t, re.I)
        if tm:
            args["timeframe"] = tm.group(1).upper()
        return ("tradex_draw_support_resistance", args)
    m = re.search(r"(?:在|于)?\s*(\d+(?:\.\d+)?)\s*"
                  r"(?:画|标).{0,4}(?:水平)?线", t)
    if m:
        price = float(m.group(1))
        return ("tradex_add_drawing",
                {"type": "hline", "price": price,
                 "text": f"{price:g}"})
    if "tradex" not in low and "图表" not in t:
        return None
    if re.search(r"(状态|在线|健康)", t):
        return ("tradex_status", {})
    if re.search(r"(当前|现在).*(品种|周期|图表)|图表状态", t):
        return ("tradex_chart_state", {})
    m = re.search(r"(?:加|添加|加上)\s*(RSI|MACD|BOLL|ATR|EMA|MA)\s*(\d+)?",
                  t, re.I)
    if m:
        params = {}
        if m.group(2):
            params["period"] = int(m.group(2))
        return ("tradex_add_indicator",
                {"name": m.group(1).upper(), "params": params})
    m = re.search(r"(?:移除|去掉|删除)\s*(RSI|MACD|BOLL|ATR|EMA|MA)",
                  t, re.I)
    if m:
        return ("tradex_remove_indicator",
                {"name": m.group(1).upper()})
    if re.search(r"(pine|脚本).*(列|有哪些|列表)", low) or \
            re.search(r"(列|有哪些).*(pine|脚本)", low):
        return ("tradex_pine_list", {})
    m = re.search(r"(?:切换|切到|换成|打开)\s*" + _SYM_RE +
                  r"(?:\s*" + _TF_RE + r")?", t, re.I)
    if m and m.group(1).upper() not in ("TRADEX",):
        args = {"symbol": m.group(1).upper()}
        if m.group(2):
            args["timeframe"] = m.group(2).upper()
        return ("tradex_switch_symbol", args)
    m = re.search(r"(?:切换|切到|换成)\s*" + _TF_RE, t, re.I)
    if m:
        return ("tradex_switch_timeframe",
                {"timeframe": m.group(1).upper()})
    m = re.search(r"报价|现价", t)
    if m:
        sm = re.search(_SYM_RE, t.replace("Tradex", "").replace(
            "tradex", ""), re.I)
        return ("tradex_quote",
                {"symbol": (sm.group(1).upper() if sm else "XAUUSD")})
    return None


def format_command_result(tool, data):
    if tool == "tradex_switch_symbol":
        return (f"已切换 TradeX 图表到 {data.get('symbol')} "
                f"{data.get('timeframe')}。{data.get('note', '')}")
    if tool == "tradex_switch_timeframe":
        return (f"已切换 TradeX 周期到 {data.get('timeframe')}。"
                f"{data.get('note', '')}")
    if tool == "tradex_add_indicator":
        ind = data.get("indicator") or {}
        return (f"已给 TradeX 图表加指标 {ind.get('name')}"
                f"{ind.get('params') or ''},命令已下发到已打开的页面。")
    if tool == "tradex_remove_indicator":
        return f"已移除指标,当前指标:{data.get('indicators')}"
    if tool == "tradex_chart_state":
        return (f"TradeX 当前图表:{data.get('symbol')} "
                f"{data.get('timeframe')},指标 "
                f"{[i.get('name') for i in data.get('indicators', [])]},"
                f"画线 {len(data.get('drawings', []))} 条。")
    if tool == "tradex_status":
        return ("TradeX 引擎在线。" if data.get("online")
                else f"TradeX 引擎未就绪:{data.get('error', '')}")
    if tool == "tradex_pine_list":
        names = [s.get("name") for s in data.get("scripts", [])]
        return f"Pine 脚本共 {data.get('count')} 个:{'、'.join(names) or '无'}"
    if tool == "tradex_draw_support_resistance":
        sup = "、".join(f"{c['price']:g}(触碰{c['touches']}次)"
                        for c in data.get("support", [])) or "无"
        res = "、".join(f"{c['price']:g}(触碰{c['touches']}次)"
                        for c in data.get("resistance", [])) or "无"
        return (f"已按 {data.get('symbol')} {data.get('timeframe')} "
                f"近期摆动高低点算出关键位并画到 TradeX 图表"
                f"(现价约 {data.get('last')}):\n"
                f"支撑(绿线):{sup}\n阻力(红线):{res}\n"
                f"{data.get('note', '')}")
    if tool == "tradex_clear_drawings":
        return f"已清除 {data.get('cleared', 0)} 条画线,图表页约 3 秒内同步消失。"
    if tool == "tradex_add_drawing":
        d = data.get("drawing") or {}
        return (f"已画线:{d.get('text') or d.get('type')}"
                f"{' @ ' + format(d['price'], 'g') if d.get('price') is not None else ''}。"
                f"{data.get('note', '')}")
    if tool == "tradex_quote":
        return (f"{data.get('symbol', '')} 买价 {data.get('bid')} / "
                f"卖价 {data.get('ask')} / 点差 {data.get('spread_points')}")
    return json.dumps(data, ensure_ascii=False, default=str)[:2000]

# -*- coding: utf-8 -*-
"""
mine_xauusdm_2yr.py — 基于 Exness MT5 MCP 2 年真实 XAUUSDm 数据的黄金日内因子挖掘与样本内外验证脚本。

用法：
  $env:MT5_MCP_TOKEN = "your-token"
  python src/mine_xauusdm_2yr.py --pull
  python src/mine_xauusdm_2yr.py
"""
import argparse
import json
import os
import urllib.request
from datetime import datetime
import numpy as np
from scipy import stats

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_DIR = os.path.join(BASE_DIR, "data", "xauusdm_2yr")
POINT = 0.001


def mcp_call_factory(url: str, token: str):
    """创建与 MT5 MCP Streamable HTTP 交互的客户端闭包。"""
    hdr = {
        "Authorization": f"Bearer {token}",
        "Content-Type": "application/json",
        "Accept": "application/json, text/event-stream",
    }

    def post(payload, sid=None):
        h = dict(hdr)
        if sid:
            h["Mcp-Session-Id"] = sid
        req = urllib.request.Request(url, data=json.dumps(payload).encode(), headers=h, method="POST")
        with urllib.request.urlopen(req, timeout=30) as r:
            new_sid = r.headers.get("Mcp-Session-Id") or sid
            body = r.read().decode("utf-8", errors="replace")
            return new_sid, json.loads(body) if body.strip() else None

    sid, _ = post({
        "jsonrpc": "2.0",
        "id": 1,
        "method": "initialize",
        "params": {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "factor-miner", "version": "1.0"}},
    })
    post({"jsonrpc": "2.0", "method": "notifications/initialized", "params": {}}, sid)

    def call_tool(name: str, arguments: dict):
        _, res = post({"jsonrpc": "2.0", "id": 10, "method": "tools/call", "params": {"name": name, "arguments": arguments}}, sid)
        return json.loads(res["result"]["content"][0]["text"])

    return call_tool


def pull_data(symbol: str = "XAUUSDm"):
    """从本地 MT5 MCP 拉取 2 年 H1/M15 与近 9 个月 M5 数据。"""
    token = os.environ.get("MT5_MCP_TOKEN", "").strip()
    if not token:
        raise RuntimeError("请先设置环境变量 MT5_MCP_TOKEN")
    url = os.environ.get("MT5_MCP_URL", "http://127.0.0.1:22346/mcp")
    call_tool = mcp_call_factory(url, token)
    call_tool("get_workspace_info", {})
    os.makedirs(DATA_DIR, exist_ok=True)

    chunks = [
        ("H1", "2024-12-17T00:00:00Z", "2025-11-06T00:00:00Z", "XAUUSDm_H1_2025.json"),
        ("H1", "2025-11-06T00:00:00Z", "2026-12-10T00:00:00Z", "XAUUSDm_H1_2026.json"),
        ("M15", "2024-12-17T00:00:00Z", "2025-08-01T00:00:00Z", "XAUUSDm_M15_2025a.json"),
        ("M15", "2025-08-01T00:00:00Z", "2026-03-01T23:00:00Z", "XAUUSDm_M15_2025b.json"),
        ("M15", "2026-03-01T23:00:00Z", "2026-12-10T00:00:00Z", "XAUUSDm_M15_2026.json"),
        ("M5", "2026-03-01T00:00:00Z", "2026-12-10T00:00:00Z", "XAUUSDm_M5_2026.json"),
    ]
    for period, f_dt, t_dt, fn in chunks:
        res = call_tool("get_chart_history", {
            "symbol": symbol,
            "period": period,
            "datetime_from": f_dt,
            "datetime_to": t_dt,
            "limit": 100000,
        })
        out_path = os.path.join(DATA_DIR, fn)
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump(res, f)
        print(f"Saved {fn}: {len(res.get('history', []))} bars")


def load_bars(files):
    """加载并按时间去重排序 K 线 JSON 数据。"""
    seen = {}
    for fn in files:
        p = os.path.join(DATA_DIR, fn)
        if not os.path.exists(p):
            continue
        with open(p, "r", encoding="utf-8") as f:
            obj = json.load(f)
        for b in obj.get("history", []):
            seen[b["time"]] = b
    items = sorted(seen.values(), key=lambda x: x["time"])
    if not items:
        raise FileNotFoundError(f"在 {DATA_DIR} 未找到数据文件，请先带 --pull 运行")
    t_str = [b["time"] for b in items]
    dt = [datetime.fromisoformat(s) for s in t_str]
    o = np.array([b["open"] for b in items], dtype=np.float64)
    h = np.array([b["high"] for b in items], dtype=np.float64)
    l = np.array([b["low"] for b in items], dtype=np.float64)
    c = np.array([b["close"] for b in items], dtype=np.float64)
    v = np.array([b["tick_volume"] for b in items], dtype=np.float64)
    sp = np.array([b["spread"] for b in items], dtype=np.float64) * POINT
    return {"t_str": t_str, "dt": dt, "o": o, "h": h, "l": l, "c": c, "v": v, "sp": sp}


def stats_summary(trades, split_dt, cost_mult=1.0):
    """按全样本/IS/OOS 统计扣点差净收益、t 值、胜率、盈亏比、最大回撤与年化夏普。"""
    res = {}
    for lbl, sub in [
        ("ALL", trades),
        ("IS", [x for x in trades if x[0] < split_dt]),
        ("OOS", [x for x in trades if x[0] >= split_dt]),
    ]:
        if len(sub) < 5:
            res[lbl] = f"N={len(sub)}"
            continue
        net = np.array([x[1] - cost_mult * x[2] for x in sub])
        wr = np.mean(net > 0) * 100.0
        pos = np.sum(net[net > 0])
        neg = -np.sum(net[net < 0])
        pf = pos / neg if neg > 1e-9 else 99.0
        std = np.std(net, ddof=1)
        t_val = np.mean(net) / (std / np.sqrt(len(net))) if std > 0 else 0.0
        sh = np.mean(net) / std * np.sqrt(252) if std > 0 else 0.0
        eq = np.cumsum(net)
        pk = np.maximum.accumulate(np.insert(eq, 0, 0.0))[1:]
        mdd = np.max(pk - eq)
        res[lbl] = f"N={len(net):3d} Net={np.mean(net):+6.2f}bp(t={t_val:+5.2f}) WR={wr:4.1f}% PF={pf:4.2f} Sum={np.sum(net):+6.0f} MDD={mdd:5.0f} Sh={sh:+4.2f}"
    return res


def analyze():
    """执行 2 年完整样本内外黄金日内因子验证。"""
    h1 = load_bars(["XAUUSDm_H1_2025.json", "XAUUSDm_H1_2026.json"])
    m15 = load_bars(["XAUUSDm_M15_2025a.json", "XAUUSDm_M15_2025b.json", "XAUUSDm_M15_2026.json"])
    split_dt = datetime(2026, 1, 1)

    o, h, l, c, v, sp, dt = m15["o"], m15["h"], m15["l"], m15["c"], m15["v"], m15["sp"], m15["dt"]
    by_day = {}
    for i, d in enumerate(dt):
        by_day.setdefault(d.date(), []).append(i)
    days = sorted(by_day.keys())

    print("=== 1. 亚盘箱体突破参数高原测试 (SL x TP, 2024.12-2026.12) ===")
    for sl_m in [0.5, 0.6, 0.8, 1.0]:
        for tp_m in [0.8, 1.0, 1.2, 1.5]:
            trades = []
            for d in days:
                idxs = by_day[d]
                asia = [k for k in idxs if 0 <= dt[k].hour < 7]
                active = [k for k in idxs if 7 <= dt[k].hour < 16]
                if len(asia) < 16 or len(active) < 12:
                    continue
                ah = np.max(h[asia])
                al = np.min(l[asia])
                arng = ah - al
                if arng / c[asia[-1]] < 0.0015 or arng / c[asia[-1]] > 0.025:
                    continue
                for j, k in enumerate(active[:-1]):
                    if c[k] > ah:
                        ent = o[active[j + 1]]
                        sl = ent - sl_m * arng
                        tp = ent + tp_m * arng
                        ex = c[active[-1]]
                        for m in active[j + 1:]:
                            if l[m] <= sl:
                                ex = sl
                                break
                            if h[m] >= tp:
                                ex = tp
                                break
                        trades.append((dt[active[j + 1]], (ex - ent) / ent * 1e4, sp[active[j + 1]] / ent * 1e4))
                        break
                    if c[k] < al:
                        ent = o[active[j + 1]]
                        sl = ent + sl_m * arng
                        tp = ent - tp_m * arng
                        ex = c[active[-1]]
                        for m in active[j + 1:]:
                            if h[m] >= sl:
                                ex = sl
                                break
                            if l[m] <= tp:
                                ex = tp
                                break
                        trades.append((dt[active[j + 1]], (ent - ex) / ent * 1e4, sp[active[j + 1]] / ent * 1e4))
                        break
            st = stats_summary(trades, split_dt)
            print(f"SL={sl_m:.1f} TP={tp_m:.1f} | IS: {st['IS']} | OOS: {st['OOS']}")

    print("\n=== 2. 时段微结构 & M15 CLV 验证 ===")
    oh, ch, sph, dth = h1["o"], h1["c"], h1["sp"], h1["dt"]
    for label, hr, side in [("15UTC_Short", 15, -1), ("06UTC_Long", 6, 1), ("11UTC_Long", 11, 1), ("23UTC_Long", 23, 1)]:
        tr = [(dth[i], side * (ch[i] - oh[i]) / oh[i] * 1e4, sph[i] / oh[i] * 1e4) for i in range(len(ch)) if dth[i].hour == hr]
        st = stats_summary(tr, split_dt)
        print(f"{label:12s} | IS: {st['IS']} | OOS: {st['OOS']} | ALL: {st['ALL']}")

    rngm = np.maximum(h - l, 1e-9)
    clvm = ((c - l) - (h - c)) / rngm
    fwd1 = np.full(len(c), np.nan)
    fwd1[:-1] = (c[1:] - o[1:]) / o[1:] * 1e4
    hrm = np.array([d.hour for d in dt])
    for sname, hset in [("London(07-11)", set(range(7, 12))), ("NY(12-19)", set(range(12, 20)))]:
        mis = np.array([hrm[i] in hset and dt[i] < split_dt and np.isfinite(fwd1[i]) for i in range(len(c))])
        moos = np.array([hrm[i] in hset and dt[i] >= split_dt and np.isfinite(fwd1[i]) for i in range(len(c))])
        ic1, p1 = stats.spearmanr(clvm[mis], fwd1[mis])
        ic2, p2 = stats.spearmanr(clvm[moos], fwd1[moos])
        print(f"M15 CLV {sname:14s}: IS_IC={ic1:+.4f}(p={p1:.2e}) | OOS_IC={ic2:+.4f}(p={p2:.2e})")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--pull", action="store_true", help="先从本地 MT5 MCP 拉取历史数据")
    args = parser.parse_args()
    if args.pull:
        pull_data()
    analyze()

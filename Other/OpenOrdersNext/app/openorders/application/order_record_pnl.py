# -*- coding: utf-8 -*-
"""订单记录开仓价/平仓价/盈亏匹配。

背景:主库 TradeOrderRecords 是 .NET 归表结构,不改表;EA 开仓应答
只有「开多单成功;SCREENSHOT...」文本,没有 ticket 也没有成交价。
因此开仓价与已平仓盈亏只能事后拿 MT5 历史成交来对:

- 匹配键:品种(容忍经纪商后缀)+方向+手数+时间窗(记录 CreatedUtc
  是 UTC,成交 time 是服务器时钟 epoch,调用方先算好 server_offset
  把记录时间换到服务器口径再传进来);
- 挂单额外要求成交价≈挂单价,或与当前挂单列表对上;
- 一次批量取历史成交+持仓+挂单,全局贪心分配(时间差最小者先占),
  避免同品种同手数连开几单时串单;
- 匹配结果落 sidecar order_record_links 缓存(position_id/开仓价/
  平仓价/盈亏/状态),MT5 不可达或切号后已平仓记录仍能显示;
- 匹配不到如实 unknown,不编造数字;EA 应答明确失败的标 failed。

盈亏口径与开仓页当日盈亏一致(profit+swap+commission+fee),且把
开仓成交的 commission/fee 一并计入本单净盈亏(佣金收在开仓侧的
经纪商,若只算平仓成交会漏掉)。
"""

from __future__ import annotations

import re
import time

# 市价单:成交在记录落库之前(EA 截图耗时),窗口向前放宽。
_MARKET_BEFORE = 900
_MARKET_AFTER = 180
# 挂单成交可在下单后任意时间,靠挂单价强匹配,不限成交时间上限。
_PENDING_PRICE_TOL_RATIO = 0.0002
_PENDING_PRICE_TOL_MIN = 0.02


def record_direction(operation: str) -> int | None:
    """操作名 -> 方向:1 多 / -1 空 / None 不明。"""
    op = str(operation or "")
    if re.search(r"sell|卖|空", op, re.I):
        return -1
    if re.search(r"buy|买|多", op, re.I):
        return 1
    return None


def record_is_pending(operation: str) -> bool:
    return bool(re.search(r"pending|挂", str(operation or ""), re.I))


def record_failed(ea_response: str) -> bool:
    """EA 应答明确失败(与下单成功判定同一口径的反面)。

    空应答(手动新建记录)不算失败,仍尝试匹配。
    """
    text = str(ea_response or "")
    if not text.strip():
        return False
    if "EA request failed" in text:
        return True
    return "失败" in text and "成功" not in text


def _symbol_matches(record_symbol: str, deal_symbol: str) -> bool:
    req = str(record_symbol or "").upper()
    cand = str(deal_symbol or "").upper()
    if not req or not cand:
        return False
    if req == cand:
        return True
    if not cand.startswith(req) or len(cand) <= len(req):
        return False
    suffix = cand[len(req):]
    return suffix[0] in "._-#" or (len(suffix) == 1 and suffix.isalpha())


def _volume_matches(record_lot: float, volume: float) -> bool:
    lot = float(record_lot or 0)
    if lot <= 0:
        return False
    return abs(float(volume or 0) - lot) <= max(0.001, lot * 0.01)


def _weighted_price(deals: list[dict]) -> float | None:
    total_vol = sum(float(d.get("volume") or 0) for d in deals)
    if total_vol <= 0:
        return None
    return sum(float(d.get("price") or 0) * float(d.get("volume") or 0)
               for d in deals) / total_vol


def _deal_pnl(deals: list[dict]) -> float:
    return round(sum(
        float(d.get("profit") or 0) + float(d.get("swap") or 0)
        + float(d.get("commission") or 0) + float(d.get("fee") or 0)
        for d in deals), 2)


def _position_groups(deals: list[dict]) -> dict[int, dict]:
    """历史成交按 position_id 分组:开仓成交/平仓成交/汇总。"""
    groups: dict[int, dict] = {}
    for d in deals or []:
        pid = int(d.get("position_id") or 0)
        if pid <= 0:
            continue
        entry = int(d.get("entry", -1))
        if entry not in (0, 1, 2, 3):
            continue
        g = groups.setdefault(pid, {"position_id": pid, "in": [],
                                    "out": []})
        if entry == 0:
            g["in"].append(d)
        else:
            g["out"].append(d)
    for g in groups.values():
        ins = sorted(g["in"], key=lambda d: int(d.get("time") or 0))
        g["in"] = ins
        g["symbol"] = (ins[0].get("symbol") if ins
                       else g["out"][0].get("symbol", ""))
        # 开仓方向:IN 成交 type 0=buy 1=sell;无 IN 时由 OUT 反推。
        if ins:
            g["direction"] = 1 if int(ins[0].get("type", 0)) == 0 else -1
            g["open_time"] = int(ins[0].get("time") or 0)
            g["open_volume"] = sum(float(d.get("volume") or 0)
                                   for d in ins)
            g["open_price"] = _weighted_price(ins)
        else:
            g["direction"] = -1 if int(g["out"][0].get("type", 0)) == 0 else 1
            g["open_time"] = 0
            g["open_volume"] = 0.0
            g["open_price"] = None
        g["close_volume"] = sum(float(d.get("volume") or 0)
                                for d in g["out"])
        g["close_price"] = _weighted_price(g["out"]) if g["out"] else None
        g["close_time"] = max((int(d.get("time") or 0) for d in g["out"]),
                              default=0)
    return groups


def _group_result(group: dict, position: dict | None) -> dict:
    """已匹配持仓组 -> 展示字段(开仓价/平仓价/盈亏/状态)。"""
    realized = _deal_pnl(group["out"]) + _deal_pnl(
        [{**d, "profit": 0} for d in group["in"]])
    if position is not None:
        floating = round(float(position.get("profit") or 0)
                         + float(position.get("swap") or 0), 2)
        return {
            "status": "open",
            "open_price": group["open_price"]
            if group["open_price"] is not None
            else position.get("price_open"),
            "close_price": group["close_price"],
            "pnl": round(floating + realized, 2),
            "floating_pnl": floating,
            "realized_pnl": realized,
            "position_id": group["position_id"],
            "order_ticket": None,
        }
    if group["out"] and group["close_volume"] >= group["open_volume"] - 0.001:
        return {
            "status": "closed",
            "open_price": group["open_price"],
            "close_price": group["close_price"],
            "pnl": realized,
            "floating_pnl": None,
            "realized_pnl": realized,
            "position_id": group["position_id"],
            "order_ticket": None,
        }
    if group["out"]:
        # 部分平仓且持仓已不在列表(可能切号/历史范围外):已实现部分
        # 如实给,状态不冒充已平仓。
        return {
            "status": "unknown",
            "open_price": group["open_price"],
            "close_price": group["close_price"],
            "pnl": realized,
            "floating_pnl": None,
            "realized_pnl": realized,
            "position_id": group["position_id"],
            "order_ticket": None,
        }
    return {
        "status": "unknown",
        "open_price": group["open_price"],
        "close_price": None,
        "pnl": None,
        "floating_pnl": None,
        "realized_pnl": None,
        "position_id": group["position_id"],
        "order_ticket": None,
    }


def match_records(records: list[dict], deals: list[dict],
                  positions: list[dict], orders: list[dict],
                  server_offset: int,
                  links: dict[int, dict] | None = None) -> dict[int, dict]:
    """批量匹配订单记录与 MT5 成交/持仓/挂单(纯计算,可独立测试)。

    records 字段:id/created_epoch(UTC)/operation/symbol/lot/
    pending_price/ea_response。links 为 sidecar 已存关联
    {record_id: {position_id, order_ticket, ...}},有 position_id 的
    记录直接按号取组,不参与时间窗竞争。
    返回 {record_id: {status, open_price, close_price, pnl,
    floating_pnl, realized_pnl, position_id, order_ticket, matched_by}}。
    """
    links = links or {}
    groups = _position_groups(deals)
    pos_by_ticket = {int(p["ticket"]): p for p in positions or []
                     if p.get("ticket")}
    results: dict[int, dict] = {}
    used_positions: set[int] = set()
    used_orders: set[int] = set()
    pending_records: list[dict] = []

    for rec in records or []:
        rid = int(rec["id"])
        if record_failed(rec.get("ea_response", "")):
            results[rid] = _blank("failed")
            continue
        link = links.get(rid) or {}
        pid = int(link.get("position_id") or 0)
        if pid and pid in groups:
            results[rid] = {**_group_result(groups[pid],
                                            pos_by_ticket.get(pid)),
                            "matched_by": "link"}
            used_positions.add(pid)
            continue
        if pid and pid in pos_by_ticket:
            pos = pos_by_ticket[pid]
            results[rid] = {
                "status": "open",
                "open_price": pos.get("price_open"),
                "close_price": None,
                "pnl": round(float(pos.get("profit") or 0)
                             + float(pos.get("swap") or 0), 2),
                "floating_pnl": round(float(pos.get("profit") or 0)
                                      + float(pos.get("swap") or 0), 2),
                "realized_pnl": None,
                "position_id": pid, "order_ticket": None,
                "matched_by": "link",
            }
            used_positions.add(pid)
            continue
        pending_records.append(rec)

    # 候选对打分后全局贪心分配:市价单看时间差,挂单看价差+时间。
    candidates: list[tuple[float, int, str, int]] = []
    for rec in pending_records:
        rid = int(rec["id"])
        direction = record_direction(rec.get("operation", ""))
        if direction is None:
            continue
        created_server = int(rec.get("created_epoch") or 0) + server_offset
        is_pending = record_is_pending(rec.get("operation", ""))
        pending_price = float(rec.get("pending_price") or 0)
        for pid, g in groups.items():
            if pid in used_positions or not g["in"]:
                continue
            if g["direction"] != direction:
                continue
            if not _symbol_matches(rec.get("symbol", ""), g["symbol"]):
                continue
            if not _volume_matches(rec.get("lot", 0), g["open_volume"]):
                continue
            if is_pending and pending_price > 0:
                tol = max(_PENDING_PRICE_TOL_MIN,
                          pending_price * _PENDING_PRICE_TOL_RATIO)
                price_diff = abs((g["open_price"] or 0) - pending_price)
                if price_diff > tol:
                    continue
                if g["open_time"] < created_server - _MARKET_BEFORE:
                    continue
                score = price_diff * 10000 + max(
                    0, g["open_time"] - created_server) / 3600.0
            else:
                diff = created_server - g["open_time"]
                if diff < -_MARKET_AFTER or diff > _MARKET_BEFORE:
                    continue
                score = abs(diff)
            candidates.append((score, rid, "position", pid))
        # 当前持仓直配(历史成交范围外时兜底开仓价/浮动盈亏)。
        for ticket, pos in pos_by_ticket.items():
            if ticket in used_positions or ticket in groups:
                continue
            pos_dir = 1 if int(pos.get("type", 0)) == 0 else -1
            if pos_dir != direction:
                continue
            if not _symbol_matches(rec.get("symbol", ""),
                                   pos.get("symbol", "")):
                continue
            if not _volume_matches(rec.get("lot", 0),
                                   pos.get("volume", 0)):
                continue
            diff = created_server - int(pos.get("time") or 0)
            if diff < -_MARKET_AFTER or diff > _MARKET_BEFORE:
                continue
            candidates.append((abs(diff) + 0.5, rid, "position", ticket))
        # 未成交挂单:与当前挂单列表对上才算挂单中。
        if is_pending:
            for order in orders or []:
                ticket = int(order.get("ticket") or 0)
                if not ticket or ticket in used_orders:
                    continue
                # 挂单 type:2/4/6 买系,3/5/7 卖系。
                order_dir = 1 if int(order.get("type", -1)) in (2, 4, 6) else -1
                if order_dir != direction:
                    continue
                if not _symbol_matches(rec.get("symbol", ""),
                                       order.get("symbol", "")):
                    continue
                if not _volume_matches(
                        rec.get("lot", 0),
                        order.get("volume_current")
                        or order.get("volume_initial") or 0):
                    continue
                if pending_price > 0:
                    tol = max(_PENDING_PRICE_TOL_MIN,
                              pending_price * _PENDING_PRICE_TOL_RATIO)
                    if abs(float(order.get("price_open") or 0)
                           - pending_price) > tol:
                        continue
                diff = created_server - int(order.get("time_setup") or 0)
                if diff < -_MARKET_AFTER or diff > _MARKET_BEFORE:
                    continue
                candidates.append((abs(diff), rid, "order", ticket))

    candidates.sort(key=lambda c: c[0])
    rec_by_id = {int(r["id"]): r for r in pending_records}
    for _score, rid, kind, key in candidates:
        if rid in results:
            continue
        if kind == "position":
            if key in used_positions:
                continue
            used_positions.add(key)
            if key in groups:
                results[rid] = {**_group_result(
                    groups[key], pos_by_ticket.get(key)),
                    "matched_by": "match"}
            else:
                pos = pos_by_ticket[key]
                floating = round(float(pos.get("profit") or 0)
                                 + float(pos.get("swap") or 0), 2)
                results[rid] = {
                    "status": "open",
                    "open_price": pos.get("price_open"),
                    "close_price": None, "pnl": floating,
                    "floating_pnl": floating, "realized_pnl": None,
                    "position_id": key, "order_ticket": None,
                    "matched_by": "match",
                }
        else:
            if key in used_orders:
                continue
            used_orders.add(key)
            rec = rec_by_id[rid]
            results[rid] = {
                "status": "pending",
                "open_price": float(rec.get("pending_price") or 0) or None,
                "close_price": None, "pnl": None,
                "floating_pnl": None, "realized_pnl": None,
                "position_id": None, "order_ticket": key,
                "matched_by": "match",
            }

    for rec in records or []:
        rid = int(rec["id"])
        if rid not in results:
            results[rid] = _blank("unknown")
    return results


def _blank(status: str) -> dict:
    return {"status": status, "open_price": None, "close_price": None,
            "pnl": None, "floating_pnl": None, "realized_pnl": None,
            "position_id": None, "order_ticket": None,
            "matched_by": None}


# ---------------- sidecar 关联缓存 ----------------

def load_links(sidecar, record_ids: list[int]) -> dict[int, dict]:
    if not record_ids:
        return {}
    conn = sidecar.connect()
    try:
        marks = ",".join("?" for _ in record_ids)
        rows = conn.execute(
            f"SELECT * FROM order_record_links"
            f" WHERE record_id IN ({marks})",
            [int(i) for i in record_ids]).fetchall()
        return {int(r["record_id"]): dict(r) for r in rows}
    finally:
        conn.close()


def save_links(sidecar, results: dict[int, dict],
               account_login: int | None) -> None:
    """把本轮匹配结果写回缓存;unknown 不覆盖已有可用缓存。"""
    now = int(time.time())
    conn = sidecar.connect()
    try:
        for rid, res in results.items():
            if res.get("status") in (None, "unknown") \
                    and not res.get("position_id"):
                continue
            conn.execute(
                "INSERT INTO order_record_links (record_id, position_id,"
                " order_ticket, open_price, close_price, pnl, status,"
                " account_login, matched_by, updated_at)"
                " VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)"
                " ON CONFLICT(record_id) DO UPDATE SET"
                " position_id=excluded.position_id,"
                " order_ticket=excluded.order_ticket,"
                " open_price=excluded.open_price,"
                " close_price=excluded.close_price,"
                " pnl=excluded.pnl, status=excluded.status,"
                " account_login=excluded.account_login,"
                " matched_by=excluded.matched_by,"
                " updated_at=excluded.updated_at",
                (int(rid), res.get("position_id"),
                 res.get("order_ticket"), res.get("open_price"),
                 res.get("close_price"), res.get("pnl"),
                 res.get("status") or "unknown", account_login,
                 res.get("matched_by") or "", now))
        conn.commit()
    finally:
        conn.close()


def cached_result(link: dict | None) -> dict:
    """MT5 不可达时用缓存拼展示字段;无缓存 unknown。"""
    if not link:
        return _blank("unknown")
    return {
        "status": link.get("status") or "unknown",
        "open_price": link.get("open_price"),
        "close_price": link.get("close_price"),
        "pnl": link.get("pnl"),
        "floating_pnl": None, "realized_pnl": None,
        "position_id": link.get("position_id"),
        "order_ticket": link.get("order_ticket"),
        "matched_by": "cache",
    }


def delete_link(sidecar, record_id: int) -> None:
    conn = sidecar.connect()
    try:
        conn.execute("DELETE FROM order_record_links WHERE record_id=?",
                     (int(record_id),))
        conn.commit()
    finally:
        conn.close()

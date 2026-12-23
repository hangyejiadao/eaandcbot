# -*- coding: utf-8 -*-
"""
SuperEa 策略配置仓库:直连旧库的结构化实体
(SuperEaStrategyConfigs + SuperEaStrategyEntries),与引擎用的
导出 JSON 双向翻译——读时按 .NET 的组装口径重建 JSON,写时把
JSON 拆回配置行与策略行。LineEntity 画线设置新系统不用,写时
固定存 '{}',读时忽略。
"""

from __future__ import annotations

import json

from . import ef


def _position_set(row) -> dict:
    return {
        "IsFixedPosition": bool(row["PositionIsFixedPosition"]),
        "IsPercentage": bool(row["PositionIsPercentage"]),
        "FixedPositionValue": row["PositionFixedValue"],
        "PercentageValue": row["PositionPercentageValue"],
    }


def _against_trend(row) -> dict:
    return {
        "IsActive": bool(row["AddAgainstTrendIsActive"]),
        "AddPositionInterval": row["AddAgainstTrendInterval"],
        "MaxAddPositionCount": row["AddAgainstTrendMaxCount"],
        "StartPoint": row["AddAgainstTrendStartPoint"],
    }


def _parse_list(text) -> list:
    try:
        data = json.loads(text or "[]")
        return data if isinstance(data, list) else []
    except ValueError:
        return []


def _payload(conn, config_row) -> dict:
    entries = conn.execute(
        "SELECT * FROM SuperEaStrategyEntries WHERE ConfigId=?"
        " ORDER BY SortOrder, Id", (config_row["Id"],)).fetchall()
    strategies = []
    for entry in entries:
        strategies.append({
            "Id": entry["StrategyId"],
            "StrategyName": entry["StrategyName"],
            "IsActive": bool(entry["IsActive"]),
            "CloseReverseOrder": bool(entry["CloseReverseOrder"]),
            "OrderType": entry["OrderType"],
            "IsCloseBuy": bool(entry["IsCloseBuy"]),
            "IsCloseSell": bool(entry["IsCloseSell"]),
            "TradeFrequency": entry["TradeFrequency"],
            "PositionSet": _position_set(entry),
            "PositionAgainstTrend": _against_trend(entry),
            "RsiBreakEntity": _parse_list(entry["RsiBreakJson"]),
            "MaArrangeEntity": _parse_list(entry["MaArrangeJson"]),
            "MaCrossEntity": _parse_list(entry["MaCrossJson"]),
            "MacdZeroEntities": _parse_list(entry["MacdZeroJson"]),
            "MacdCrossEntities": _parse_list(entry["MacdCrossJson"]),
        })
    return {
        "StopLossPoint": config_row["StopLossPoint"],
        "ProfitPoint": config_row["ProfitPoint"],
        "PositionSet": _position_set(config_row),
        "AddPositionAgainstTrend": _against_trend(config_row),
        "Strategies": strategies,
    }


def _config_row(conn, symbol: str, username: str = ""):
    """取某品种最新一份配置行(同品种多用户时取最近更新的)。"""
    if username:
        row = conn.execute(
            "SELECT * FROM SuperEaStrategyConfigs WHERE Symbol=?"
            " AND UserName=? ORDER BY UpdatedUtc DESC LIMIT 1",
            (symbol, username)).fetchone()
        if row is not None:
            return row
    return conn.execute(
        "SELECT * FROM SuperEaStrategyConfigs WHERE Symbol=?"
        " ORDER BY UpdatedUtc DESC LIMIT 1", (symbol,)).fetchone()


def list_symbols(conn) -> list[dict]:
    rows = conn.execute(
        "SELECT Id, Symbol, UpdatedUtc FROM SuperEaStrategyConfigs"
        " ORDER BY Symbol, UpdatedUtc DESC, Id DESC").fetchall()
    latest_by_symbol: list[tuple[str, int, str]] = []
    seen: set[str] = set()
    for r in rows:
        sym = r["Symbol"]
        if sym in seen:
            continue
        seen.add(sym)
        latest_by_symbol.append((sym, int(r["Id"]), r["UpdatedUtc"]))

    entries_by_cfg: dict[int, list[dict]] = {}
    if latest_by_symbol:
        cfg_ids = [cfg_id for _, cfg_id, _ in latest_by_symbol]
        placeholders = ",".join("?" for _ in cfg_ids)
        entry_rows = conn.execute(
            "SELECT ConfigId, StrategyId, StrategyName, IsActive, OrderType"
            " FROM SuperEaStrategyEntries"
            f" WHERE ConfigId IN ({placeholders})"
            " ORDER BY SortOrder, Id",
            cfg_ids,
        ).fetchall()
        for e in entry_rows:
            entries_by_cfg.setdefault(int(e["ConfigId"]), []).append({
                "id": int(e["StrategyId"] or 0),
                "name": (e["StrategyName"] or "").strip() or "未命名策略",
                "is_active": bool(e["IsActive"]),
                "order_type": e["OrderType"],
            })

    out: list[dict] = []
    for sym, cfg_id, updated_utc in latest_by_symbol:
        strategies = entries_by_cfg.get(cfg_id, [])
        active_count = sum(1 for s in strategies if s["is_active"])
        out.append({
            "symbol": sym,
            "updated_at": ef.utc_text(
                ef.parse_dt(updated_utc) or ef.utc_now()),
            "is_active": active_count > 0,
            "active_count": active_count,
            "total_count": len(strategies),
            "strategy_names": [s["name"] for s in strategies],
            "strategies": strategies,
        })
    return out


def get_payload(conn, symbol: str, username: str = "") -> dict | None:
    row = _config_row(conn, symbol, username)
    return _payload(conn, row) if row is not None else None


def get_payload_text(conn, symbol: str, username: str = "") -> str | None:
    payload = get_payload(conn, symbol, username)
    return json.dumps(payload, ensure_ascii=False) if payload else None


def list_payloads(conn) -> list[tuple[str, str]]:
    return [(item["symbol"],
             get_payload_text(conn, item["symbol"]))
            for item in list_symbols(conn)]


def _position_columns(prefix: str, data: dict) -> dict:
    return {
        f"{prefix}IsFixedPosition": 1 if data.get("IsFixedPosition")
        else 0,
        f"{prefix}IsPercentage": 1 if data.get("IsPercentage", True)
        else 0,
        f"{prefix}FixedValue": float(data.get("FixedPositionValue", 0)),
        f"{prefix}PercentageValue": int(data.get("PercentageValue", 10)),
    }


def save_payload(conn, symbol: str, payload: dict,
                 username: str = "") -> None:
    stamp = ef.utc_text()
    position = payload.get("PositionSet") or {}
    trend = payload.get("AddPositionAgainstTrend") or {}
    row = _config_row(conn, symbol, username)
    values = {
        "StopLossPoint": int(payload.get("StopLossPoint", 1200)),
        "ProfitPoint": int(payload.get("ProfitPoint", 3500)),
        "PositionIsFixedPosition": 1 if position.get("IsFixedPosition", True)
        else 0,
        "PositionIsPercentage": 1 if position.get("IsPercentage", False)
        else 0,
        "PositionFixedValue": float(position.get("FixedPositionValue", 0.1)),
        "PositionPercentageValue": int(position.get("PercentageValue", 10)),
        "AddAgainstTrendIsActive": 1 if trend.get("IsActive") else 0,
        "AddAgainstTrendInterval": int(trend.get("AddPositionInterval", 600)),
        "AddAgainstTrendMaxCount": int(trend.get("MaxAddPositionCount", 1)),
        "AddAgainstTrendStartPoint": int(trend.get("StartPoint", 800)),
        "UpdatedUtc": stamp,
    }
    if row is None:
        cur = conn.execute(
            "INSERT INTO SuperEaStrategyConfigs (UserName, Symbol,"
            " StopLossPoint, ProfitPoint, PositionIsFixedPosition,"
            " PositionIsPercentage, PositionFixedValue,"
            " PositionPercentageValue, AddAgainstTrendIsActive,"
            " AddAgainstTrendInterval, AddAgainstTrendMaxCount,"
            " AddAgainstTrendStartPoint, CreatedUtc, UpdatedUtc)"
            " VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
            (username, symbol, values["StopLossPoint"],
             values["ProfitPoint"], values["PositionIsFixedPosition"],
             values["PositionIsPercentage"],
             values["PositionFixedValue"],
             values["PositionPercentageValue"],
             values["AddAgainstTrendIsActive"],
             values["AddAgainstTrendInterval"],
             values["AddAgainstTrendMaxCount"],
             values["AddAgainstTrendStartPoint"], stamp, stamp))
        config_id = int(cur.lastrowid)
    else:
        config_id = row["Id"]
        conn.execute(
            "UPDATE SuperEaStrategyConfigs SET StopLossPoint=?,"
            " ProfitPoint=?, PositionIsFixedPosition=?,"
            " PositionIsPercentage=?, PositionFixedValue=?,"
            " PositionPercentageValue=?, AddAgainstTrendIsActive=?,"
            " AddAgainstTrendInterval=?, AddAgainstTrendMaxCount=?,"
            " AddAgainstTrendStartPoint=?, UpdatedUtc=? WHERE Id=?",
            (values["StopLossPoint"], values["ProfitPoint"],
             values["PositionIsFixedPosition"],
             values["PositionIsPercentage"],
             values["PositionFixedValue"],
             values["PositionPercentageValue"],
             values["AddAgainstTrendIsActive"],
             values["AddAgainstTrendInterval"],
             values["AddAgainstTrendMaxCount"],
             values["AddAgainstTrendStartPoint"], stamp, config_id))
    conn.execute(
        "DELETE FROM SuperEaStrategyEntries WHERE ConfigId=?",
        (config_id,))
    for order, strategy in enumerate(payload.get("Strategies") or []):
        sp = strategy.get("PositionSet") or {}
        st = strategy.get("PositionAgainstTrend") or {}
        conn.execute(
            "INSERT INTO SuperEaStrategyEntries (ConfigId, StrategyId,"
            " SortOrder, StrategyName, IsActive, CloseReverseOrder,"
            " OrderType, IsCloseBuy, IsCloseSell, TradeFrequency,"
            " PositionIsFixedPosition, PositionIsPercentage,"
            " PositionFixedValue, PositionPercentageValue,"
            " AddAgainstTrendIsActive, AddAgainstTrendInterval,"
            " AddAgainstTrendMaxCount, AddAgainstTrendStartPoint,"
            " RsiBreakJson, MaArrangeJson, MaCrossJson, MacdZeroJson,"
            " MacdCrossJson, LineJson, CreateTime) VALUES (?, ?, ?, ?,"
            " ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?,"
            " '{}', ?)",
            (config_id, int(strategy.get("Id", 0)), order,
             str(strategy.get("StrategyName", "")),
             1 if strategy.get("IsActive") else 0,
             1 if strategy.get("CloseReverseOrder", True) else 0,
             int(strategy.get("OrderType", 1)),
             1 if strategy.get("IsCloseBuy", True) else 0,
             1 if strategy.get("IsCloseSell", True) else 0,
             int(strategy.get("TradeFrequency", 0)),
             1 if sp.get("IsFixedPosition", True) else 0,
             1 if sp.get("IsPercentage", False) else 0,
             float(sp.get("FixedPositionValue", 0.1)),
             int(sp.get("PercentageValue", 10)),
             1 if st.get("IsActive") else 0,
             int(st.get("AddPositionInterval", 600)),
             int(st.get("MaxAddPositionCount", 1)),
             int(st.get("StartPoint", 800)),
             json.dumps(strategy.get("RsiBreakEntity") or [],
                        ensure_ascii=False),
             json.dumps(strategy.get("MaArrangeEntity") or [],
                        ensure_ascii=False),
             json.dumps(strategy.get("MaCrossEntity") or [],
                        ensure_ascii=False),
             json.dumps(strategy.get("MacdZeroEntities") or [],
                        ensure_ascii=False),
             json.dumps(strategy.get("MacdCrossEntities") or [],
                        ensure_ascii=False),
             stamp))


def disable_strategy_entry(conn, symbol: str, strategy_id: int = 0,
                           strategy_name: str = "",
                           username: str = "") -> dict | None:
    """将指定品种下已触发的一次性策略标记为停用，返回更新后的启停摘要。"""
    row = _config_row(conn, symbol, username)
    if row is None:
        return None
    config_id = int(row["Id"])
    entries = conn.execute(
        "SELECT Id, StrategyId, StrategyName, IsActive"
        " FROM SuperEaStrategyEntries WHERE ConfigId=?"
        " ORDER BY SortOrder, Id",
        (config_id,),
    ).fetchall()
    matched_ids: list[int] = []
    for e in entries:
        if strategy_id > 0 and int(e["StrategyId"] or 0) == strategy_id:
            matched_ids.append(int(e["Id"]))
        elif strategy_id <= 0 and strategy_name and (e["StrategyName"] or "") == strategy_name:
            matched_ids.append(int(e["Id"]))
    if not matched_ids and strategy_name:
        for e in entries:
            if (e["StrategyName"] or "") == strategy_name:
                matched_ids.append(int(e["Id"]))

    changed = False
    for entry_pk in matched_ids:
        cur = conn.execute(
            "UPDATE SuperEaStrategyEntries SET IsActive=0"
            " WHERE Id=? AND IsActive!=0",
            (entry_pk,),
        )
        if cur.rowcount > 0:
            changed = True

    if changed:
        conn.execute(
            "UPDATE SuperEaStrategyConfigs SET UpdatedUtc=? WHERE Id=?",
            (ef.utc_text(), config_id),
        )

    rem_row = conn.execute(
        "SELECT COUNT(1) AS cnt FROM SuperEaStrategyEntries"
        " WHERE ConfigId=? AND IsActive!=0",
        (config_id,),
    ).fetchone()
    remaining_active = int(rem_row["cnt"]) if rem_row else 0
    return {
        "symbol": row["Symbol"],
        "strategy_id": strategy_id,
        "strategy_name": strategy_name,
        "changed": changed,
        "remaining_active": remaining_active,
        "is_active": remaining_active > 0,
    }


def delete(conn, symbol: str, username: str = "") -> bool:
    row = _config_row(conn, symbol, username)
    if row is None:
        return False
    conn.execute(
        "DELETE FROM SuperEaStrategyEntries WHERE ConfigId=?",
        (row["Id"],))
    conn.execute(
        "DELETE FROM SuperEaStrategyConfigs WHERE Id=?", (row["Id"],))
    return True

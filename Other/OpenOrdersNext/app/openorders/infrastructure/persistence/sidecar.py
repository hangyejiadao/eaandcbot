# -*- coding: utf-8 -*-
"""OpenOrdersNext 扩展数据存储(默认与主库共用同一个 openorders-next.db)。

AI 信号台账、信号定时任务、微信待发队列、管理员密码哈希、模型参数与
思考/工具调用记录默认直接存于 OPENORDERS_DB 指向的单库中；如显式设置
OPENORDERS_SIDECAR_DB 仍支持拆库。升级已有旧服时若检测到
OPENORDERS_LEGACY_SIDECAR_DB 指向独立旧边车库，首次启动自动无损合并数据。
"""

from __future__ import annotations

import json
import os
import re
import sqlite3
import threading
import time
import uuid
from pathlib import Path

from . import db as _main_db

DEFAULT_SIDECAR = _main_db.DEFAULT_DB

_DDL = [
    """CREATE TABLE IF NOT EXISTS signals (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        created_at TEXT NOT NULL,
        symbol TEXT NOT NULL,
        timeframe TEXT NOT NULL,
        bar_time TEXT NOT NULL DEFAULT '',
        direction INTEGER NOT NULL,
        entry REAL NOT NULL,
        stop_loss REAL NOT NULL,
        take_profit REAL NOT NULL,
        confidence REAL NOT NULL DEFAULT 0,
        regime TEXT NOT NULL DEFAULT '',
        quality INTEGER NOT NULL DEFAULT 0,
        reason TEXT NOT NULL DEFAULT '',
        factors_json TEXT NOT NULL DEFAULT '{}',
        source TEXT NOT NULL DEFAULT '',
        status TEXT NOT NULL DEFAULT 'pending',
        exit_price REAL,
        r_multiple REAL,
        verdict_at TEXT)""",
    """CREATE TABLE IF NOT EXISTS scheduled_tasks (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        name TEXT NOT NULL DEFAULT '',
        symbol TEXT NOT NULL DEFAULT 'XAUUSD',
        timeframe TEXT NOT NULL DEFAULT 'H4',
        interval_minutes INTEGER NOT NULL DEFAULT 240,
        provider_id INTEGER,
        enabled INTEGER NOT NULL DEFAULT 1,
        last_run_at TEXT NOT NULL DEFAULT '',
        last_signal_id INTEGER)""",
    """CREATE TABLE IF NOT EXISTS weixin_outbound (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        username TEXT NOT NULL DEFAULT '', peer_id TEXT NOT NULL,
        text TEXT NOT NULL, status TEXT NOT NULL DEFAULT 'pending',
        attempts INTEGER NOT NULL DEFAULT 0,
        error TEXT NOT NULL DEFAULT '',
        created_at TEXT NOT NULL DEFAULT '',
        sent_at TEXT NOT NULL DEFAULT '')""",
    """CREATE TABLE IF NOT EXISTS local_settings (
        key TEXT PRIMARY KEY, value TEXT NOT NULL DEFAULT '')""",
    """CREATE TABLE IF NOT EXISTS assistant_message_reasoning (
        message_id INTEGER PRIMARY KEY,
        reasoning TEXT NOT NULL DEFAULT '')""",
    """CREATE TABLE IF NOT EXISTS assistant_message_tool_calls (
        message_id INTEGER PRIMARY KEY,
        tool_calls_json TEXT NOT NULL DEFAULT '[]')""",
    """CREATE TABLE IF NOT EXISTS provider_model_settings (
        provider_id INTEGER NOT NULL,
        model_name TEXT NOT NULL,
        display_name TEXT NOT NULL DEFAULT '',
        context_window INTEGER NOT NULL DEFAULT 0,
        reasoning_efforts_json TEXT NOT NULL DEFAULT '[]',
        default_reasoning_effort TEXT NOT NULL DEFAULT '',
        PRIMARY KEY (provider_id, model_name))""",
    """CREATE TABLE IF NOT EXISTS pine_scripts (
        id TEXT PRIMARY KEY,
        name TEXT NOT NULL DEFAULT 'Untitled script',
        source TEXT NOT NULL DEFAULT '',
        pine_version INTEGER NOT NULL DEFAULT 6,
        created_at INTEGER NOT NULL DEFAULT 0,
        updated_at INTEGER NOT NULL DEFAULT 0)""",
    """CREATE TABLE IF NOT EXISTS pine_script_drafts (
        username TEXT PRIMARY KEY,
        script_id TEXT,
        name TEXT NOT NULL DEFAULT 'Untitled script',
        source TEXT NOT NULL DEFAULT '',
        updated_at INTEGER NOT NULL DEFAULT 0)""",
    """CREATE TABLE IF NOT EXISTS tradex_chart_layouts (
        kind TEXT NOT NULL,
        id TEXT NOT NULL,
        name TEXT NOT NULL DEFAULT 'Untitled',
        summary TEXT NOT NULL DEFAULT '',
        doc_json TEXT NOT NULL DEFAULT '{}',
        saved_at INTEGER NOT NULL DEFAULT 0,
        PRIMARY KEY (kind, id))""",
    """CREATE TABLE IF NOT EXISTS trade_approval_rules (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        name TEXT NOT NULL DEFAULT '',
        symbol TEXT NOT NULL DEFAULT 'XAUUSD',
        timeframe TEXT NOT NULL DEFAULT 'H1',
        patterns_json TEXT NOT NULL DEFAULT '["pinbar","inside_breakout","engulfing"]',
        pattern_params_json TEXT NOT NULL DEFAULT '{}',
        direction_filter TEXT NOT NULL DEFAULT 'both',
        trend_filter TEXT NOT NULL DEFAULT 'none',
        lot REAL NOT NULL DEFAULT 0.01,
        sl_mode TEXT NOT NULL DEFAULT 'pattern',
        sl_value REAL NOT NULL DEFAULT 0,
        tp_mode TEXT NOT NULL DEFAULT 'rr',
        tp_value REAL NOT NULL DEFAULT 2.0,
        expire_minutes INTEGER NOT NULL DEFAULT 60,
        notify_weixin INTEGER NOT NULL DEFAULT 1,
        notify_email INTEGER NOT NULL DEFAULT 1,
        enabled INTEGER NOT NULL DEFAULT 1,
        last_checked_at TEXT NOT NULL DEFAULT '',
        last_bar_time TEXT NOT NULL DEFAULT '',
        last_error TEXT NOT NULL DEFAULT '',
        created_at TEXT NOT NULL DEFAULT '',
        updated_at TEXT NOT NULL DEFAULT '')""",
    """CREATE TABLE IF NOT EXISTS trade_approvals (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        approval_uid TEXT NOT NULL UNIQUE,
        rule_id INTEGER NOT NULL DEFAULT 0,
        rule_name TEXT NOT NULL DEFAULT '',
        symbol TEXT NOT NULL,
        timeframe TEXT NOT NULL,
        bar_time TEXT NOT NULL DEFAULT '',
        pattern TEXT NOT NULL,
        pattern_label TEXT NOT NULL DEFAULT '',
        direction TEXT NOT NULL,
        lot REAL NOT NULL DEFAULT 0.01,
        suggested_entry REAL NOT NULL DEFAULT 0,
        stop_loss REAL NOT NULL DEFAULT 0,
        take_profit REAL NOT NULL DEFAULT 0,
        reason TEXT NOT NULL DEFAULT '',
        context_json TEXT NOT NULL DEFAULT '{}',
        status TEXT NOT NULL DEFAULT 'pending',
        created_at TEXT NOT NULL DEFAULT '',
        expires_at TEXT NOT NULL DEFAULT '',
        decided_at TEXT NOT NULL DEFAULT '',
        decided_by TEXT NOT NULL DEFAULT '',
        decision_note TEXT NOT NULL DEFAULT '',
        executed_lot REAL,
        executed_sl REAL,
        executed_tp REAL,
        ea_request TEXT NOT NULL DEFAULT '',
        ea_response TEXT NOT NULL DEFAULT '',
        trade_order_record_id INTEGER,
        error TEXT NOT NULL DEFAULT '',
        notify_status TEXT NOT NULL DEFAULT '')""",
    """CREATE INDEX IF NOT EXISTS idx_trade_approvals_status_created
        ON trade_approvals (status, created_at DESC)""",
    """CREATE UNIQUE INDEX IF NOT EXISTS uq_trade_approvals_rule_bar_pat_dir
        ON trade_approvals (rule_id, symbol, timeframe, bar_time, pattern, direction)
        WHERE rule_id > 0 AND bar_time <> ''""",
    # 订单记录与 MT5 持仓的关联缓存:主库 TradeOrderRecords 不改表,
    # 开仓价/平仓价/盈亏/状态按记录 id 存这里(见
    # application/order_record_pnl.py)。
    """CREATE TABLE IF NOT EXISTS order_record_links (
        record_id INTEGER PRIMARY KEY,
        position_id INTEGER,
        order_ticket INTEGER,
        open_price REAL,
        close_price REAL,
        pnl REAL,
        status TEXT NOT NULL DEFAULT 'unknown',
        account_login INTEGER,
        matched_by TEXT NOT NULL DEFAULT '',
        updated_at INTEGER NOT NULL DEFAULT 0)""",
]

_lock = threading.Lock()
_ready_path: str | None = None

_SIDECAR_TABLES = (
    "signals",
    "scheduled_tasks",
    "weixin_outbound",
    "local_settings",
    "assistant_message_reasoning",
    "assistant_message_tool_calls",
    "provider_model_settings",
    "pine_scripts",
    "pine_script_drafts",
    "tradex_chart_layouts",
    "trade_approval_rules",
    "trade_approvals",
    "order_record_links",
)


def sidecar_path() -> str:
    configured = os.environ.get("OPENORDERS_SIDECAR_DB", "").strip()
    if configured:
        return configured
    return _main_db.db_path()


def _migrate_legacy_sidecar_if_needed(conn: sqlite3.Connection, target_path: str) -> None:
    """升级旧服时自动把独立旧边车库的数据一次性无损合入统一单库。"""
    legacy = os.environ.get("OPENORDERS_LEGACY_SIDECAR_DB", "").strip()
    if not legacy or not Path(legacy).is_file():
        return
    if os.path.abspath(legacy) == os.path.abspath(target_path):
        return
    marker_key = f"_legacy_sidecar_migrated:{os.path.abspath(legacy).lower()}"
    row = conn.execute(
        "SELECT value FROM local_settings WHERE key=?", (marker_key,)
    ).fetchone()
    if row is not None and row["value"] == "1":
        return
    src = sqlite3.connect(legacy, timeout=10)
    src.row_factory = sqlite3.Row
    try:
        src_tables = {
            r[0] for r in src.execute(
                "SELECT name FROM sqlite_master WHERE type='table'"
            ).fetchall()
        }
        for table in _SIDECAR_TABLES:
            if table not in src_tables:
                continue
            dst_cols = [
                r[1] for r in conn.execute(f"PRAGMA table_info({table})").fetchall()
            ]
            src_cols = {
                r[1] for r in src.execute(f"PRAGMA table_info({table})").fetchall()
            }
            common = [c for c in dst_cols if c in src_cols]
            if not common:
                continue
            col_list = ", ".join(f'"{c}"' for c in common)
            placeholders = ", ".join("?" for _ in common)
            rows = src.execute(f"SELECT {col_list} FROM {table}").fetchall()
            if rows:
                conn.executemany(
                    f"INSERT OR IGNORE INTO {table} ({col_list}) VALUES ({placeholders})",
                    [tuple(r[c] for c in common) for r in rows],
                )
        conn.execute(
            "INSERT INTO local_settings (key, value) VALUES (?, '1')"
            " ON CONFLICT(key) DO UPDATE SET value='1'",
            (marker_key,),
        )
        conn.commit()
    except sqlite3.Error:
        pass
    finally:
        src.close()


def connect() -> sqlite3.Connection:
    global _ready_path
    path = sidecar_path()
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    conn = sqlite3.connect(path, timeout=10)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA busy_timeout = 5000")
    if _ready_path != path:
        with _lock:
            if _ready_path != path:
                for statement in _DDL:
                    conn.execute(statement)
                conn.commit()
                _migrate_legacy_sidecar_if_needed(conn, path)
                _migrate_legacy_pine_storage(conn)
                _ready_path = path
    return conn


def get_setting(key: str, default: str = "") -> str:
    conn = connect()
    try:
        row = conn.execute(
            "SELECT value FROM local_settings WHERE key=?",
            (key,)).fetchone()
        return row["value"] if row else default
    finally:
        conn.close()


def set_setting(key: str, value: str) -> None:
    conn = connect()
    try:
        conn.execute(
            "INSERT INTO local_settings (key, value) VALUES (?, ?)"
            " ON CONFLICT(key) DO UPDATE SET value=excluded.value",
            (key, value))
        conn.commit()
    finally:
        conn.close()


def save_message_reasoning(message_id: int, reasoning: str) -> None:
    """持久化单条助手消息的思考过程(存于边车库,不改动旧库 AiMessages 表)。"""
    text = (reasoning or "").strip()
    if not message_id or not text:
        return
    conn = connect()
    try:
        conn.execute(
            "INSERT INTO assistant_message_reasoning (message_id, reasoning)"
            " VALUES (?, ?)"
            " ON CONFLICT(message_id) DO UPDATE SET reasoning=excluded.reasoning",
            (int(message_id), text))
        conn.commit()
    finally:
        conn.close()


def load_message_reasonings(message_ids: list[int]) -> dict[int, str]:
    """按消息编号批量读取边车库中保存的思考过程。"""
    ids = [int(mid) for mid in message_ids if mid]
    if not ids:
        return {}
    conn = connect()
    try:
        placeholders = ",".join("?" for _ in ids)
        rows = conn.execute(
            f"SELECT message_id, reasoning FROM assistant_message_reasoning"
            f" WHERE message_id IN ({placeholders})",
            ids).fetchall()
        return {int(r["message_id"]): r["reasoning"] or "" for r in rows}
    finally:
        conn.close()


def delete_message_reasonings(message_ids: list[int]) -> None:
    """删除指定消息在边车库中对应的思考过程记录。"""
    ids = [int(mid) for mid in message_ids if mid]
    if not ids:
        return
    conn = connect()
    try:
        placeholders = ",".join("?" for _ in ids)
        conn.execute(
            f"DELETE FROM assistant_message_reasoning"
            f" WHERE message_id IN ({placeholders})",
            ids)
        conn.commit()
    finally:
        conn.close()


def save_message_tool_calls(message_id: int, tool_calls: list[dict]) -> None:
    """持久化单条助手消息的 MCP 工具调用记录(存于边车库,不改动旧库)。"""
    if not message_id or not tool_calls:
        return
    payload = json.dumps(tool_calls, ensure_ascii=False)
    conn = connect()
    try:
        conn.execute(
            "INSERT INTO assistant_message_tool_calls"
            " (message_id, tool_calls_json) VALUES (?, ?)"
            " ON CONFLICT(message_id) DO UPDATE"
            " SET tool_calls_json=excluded.tool_calls_json",
            (int(message_id), payload))
        conn.commit()
    finally:
        conn.close()


def load_message_tool_calls(message_ids: list[int]) -> dict[int, list[dict]]:
    """按消息编号批量读取边车库中保存的 MCP 工具调用记录。"""
    ids = [int(mid) for mid in message_ids if mid]
    if not ids:
        return {}
    conn = connect()
    try:
        placeholders = ",".join("?" for _ in ids)
        rows = conn.execute(
            f"SELECT message_id, tool_calls_json"
            f" FROM assistant_message_tool_calls"
            f" WHERE message_id IN ({placeholders})",
            ids).fetchall()
        out: dict[int, list[dict]] = {}
        for r in rows:
            try:
                parsed = json.loads(r["tool_calls_json"] or "[]")
                if isinstance(parsed, list):
                    out[int(r["message_id"])] = parsed
            except (ValueError, TypeError):
                pass
        return out
    finally:
        conn.close()


def delete_message_tool_calls(message_ids: list[int]) -> None:
    """删除指定消息在边车库中对应的 MCP 工具调用记录。"""
    ids = [int(mid) for mid in message_ids if mid]
    if not ids:
        return
    conn = connect()
    try:
        placeholders = ",".join("?" for _ in ids)
        conn.execute(
            f"DELETE FROM assistant_message_tool_calls"
            f" WHERE message_id IN ({placeholders})",
            ids)
        conn.commit()
    finally:
        conn.close()


VALID_REASONING_EFFORTS = (
    "none", "minimal", "low", "medium", "high", "xhigh", "max", "ultra",
)


def normalize_reasoning_efforts(efforts) -> list[str]:
    """清洗并按标准顺序保留有效的思考等级列表。"""
    if not isinstance(efforts, (list, tuple)):
        return []
    seen = set()
    cleaned = []
    for item in efforts:
        val = str(item or "").strip().lower()
        if val in VALID_REASONING_EFFORTS and val not in seen:
            seen.add(val)
            cleaned.append(val)
    return cleaned


def load_provider_model_settings(provider_id: int) -> dict[str, dict]:
    """读取某供应方全部模型的扩展设置(显示名、上下文窗口、思考等级)。"""
    if not provider_id:
        return {}
    conn = connect()
    try:
        rows = conn.execute(
            "SELECT model_name, display_name, context_window,"
            " reasoning_efforts_json, default_reasoning_effort"
            " FROM provider_model_settings WHERE provider_id=?",
            (int(provider_id),)).fetchall()
        out: dict[str, dict] = {}
        for r in rows:
            try:
                efforts = normalize_reasoning_efforts(
                    json.loads(r["reasoning_efforts_json"] or "[]"))
            except (ValueError, TypeError):
                efforts = []
            default_eff = str(r["default_reasoning_effort"] or "").strip().lower()
            if default_eff not in VALID_REASONING_EFFORTS:
                default_eff = ""
            out[r["model_name"]] = {
                "display_name": r["display_name"] or "",
                "context_window": int(r["context_window"] or 0),
                "reasoning_efforts": efforts,
                "default_reasoning_effort": default_eff,
            }
        return out
    finally:
        conn.close()


def save_provider_model_settings(provider_id: int, items: list[dict]) -> None:
    """整表替换某供应方的模型扩展设置(显示名、上下文窗口、思考等级与默认等级)。"""
    if not provider_id:
        return
    conn = connect()
    try:
        conn.execute(
            "DELETE FROM provider_model_settings WHERE provider_id=?",
            (int(provider_id),))
        seen = set()
        for item in items or []:
            if not isinstance(item, dict):
                continue
            name = str(item.get("name") or "").strip()
            if not name or name in seen:
                continue
            seen.add(name)
            display_name = str(item.get("display_name") or "").strip()
            try:
                ctx = max(0, int(item.get("context_window") or 0))
            except (TypeError, ValueError):
                ctx = 0
            efforts = normalize_reasoning_efforts(
                item.get("reasoning_efforts") or [])
            default_eff = str(
                item.get("default_reasoning_effort") or "").strip().lower()
            if default_eff not in VALID_REASONING_EFFORTS:
                default_eff = ""
            conn.execute(
                "INSERT INTO provider_model_settings"
                " (provider_id, model_name, display_name, context_window,"
                "  reasoning_efforts_json, default_reasoning_effort)"
                " VALUES (?, ?, ?, ?, ?, ?)",
                (int(provider_id), name, display_name, ctx,
                 json.dumps(efforts, ensure_ascii=False), default_eff))
        conn.commit()
    finally:
        conn.close()


def delete_provider_model_settings(provider_id: int) -> None:
    """删除供应方时同步清理边车库中的模型扩展设置。"""
    if not provider_id:
        return
    conn = connect()
    try:
        conn.execute(
            "DELETE FROM provider_model_settings WHERE provider_id=?",
            (int(provider_id),))
        conn.commit()
    finally:
        conn.close()


# ---------------- Pine Script 持久化（pine_scripts / pine_script_drafts 表） ----------------

_PINE_VER_RE = re.compile(r"//\s*@version\s*=\s*(\d+)")
_PINE_LEGACY_KEY = "tradex_pine_storage"
_PINE_MIGRATED_KEY = "_pine_scripts_table_migrated_v1"
_PINE_DEFAULT_USER = "__default__"


def detect_pine_version(source: str, fallback: int = 1) -> int:
    m = _PINE_VER_RE.search(source or "")
    if m:
        try:
            v = int(m.group(1))
            if 1 <= v <= 10:
                return v
        except ValueError:
            pass
    return fallback


def _pine_row_to_dict(row: sqlite3.Row) -> dict:
    return {
        "id": row["id"],
        "name": row["name"] or "Untitled script",
        "source": row["source"] or "",
        "pine": int(row["pine_version"] or 1),
        "created": int(row["created_at"] or 0),
        "updated": int(row["updated_at"] or 0),
    }


def _migrate_legacy_pine_storage(conn: sqlite3.Connection) -> None:
    """把早期存在 local_settings['tradex_pine_storage'] 的整块 JSON 无损迁移到
    pine_scripts / pine_script_drafts 独立数据库表。"""
    marker = conn.execute(
        "SELECT value FROM local_settings WHERE key=?",
        (_PINE_MIGRATED_KEY,),
    ).fetchone()
    if marker is not None and marker["value"] == "1":
        return
    row = conn.execute(
        "SELECT value FROM local_settings WHERE key=?",
        (_PINE_LEGACY_KEY,),
    ).fetchone()
    now_ms = int(time.time() * 1000)
    if row and row["value"]:
        try:
            data = json.loads(row["value"])
        except (ValueError, TypeError):
            data = None
        if isinstance(data, dict):
            scripts = data.get("scripts")
            if isinstance(scripts, list):
                for item in scripts:
                    if not isinstance(item, dict):
                        continue
                    sid = str(item.get("id") or "").strip()
                    if not sid:
                        continue
                    name = str(item.get("name") or "").strip() or "Untitled script"
                    source = str(item.get("source") or "")
                    try:
                        pine_ver = int(item.get("pine") or detect_pine_version(source))
                    except (TypeError, ValueError):
                        pine_ver = detect_pine_version(source)
                    try:
                        updated = int(item.get("updated") or now_ms)
                    except (TypeError, ValueError):
                        updated = now_ms
                    try:
                        created = int(item.get("created") or updated or now_ms)
                    except (TypeError, ValueError):
                        created = updated or now_ms
                    conn.execute(
                        "INSERT OR IGNORE INTO pine_scripts"
                        " (id, name, source, pine_version, created_at, updated_at)"
                        " VALUES (?, ?, ?, ?, ?, ?)",
                        (sid, name, source, pine_ver, created, updated),
                    )
            draft = data.get("draft")
            if isinstance(draft, dict):
                try:
                    draft_ts = int(data.get("draftTs") or now_ms)
                except (TypeError, ValueError):
                    draft_ts = now_ms
                script_id = str(draft.get("id") or "").strip() or None
                d_name = str(draft.get("name") or "").strip() or "Untitled script"
                d_source = str(draft.get("source") or "")
                conn.execute(
                    "INSERT OR IGNORE INTO pine_script_drafts"
                    " (username, script_id, name, source, updated_at)"
                    " VALUES (?, ?, ?, ?, ?)",
                    (_PINE_DEFAULT_USER, script_id, d_name, d_source, draft_ts),
                )
    conn.execute(
        "INSERT INTO local_settings (key, value) VALUES (?, '1')"
        " ON CONFLICT(key) DO UPDATE SET value='1'",
        (_PINE_MIGRATED_KEY,),
    )
    conn.commit()


def list_pine_scripts() -> list[dict]:
    conn = connect()
    try:
        rows = conn.execute(
            "SELECT id, name, source, pine_version, created_at, updated_at"
            " FROM pine_scripts ORDER BY created_at ASC, id ASC"
        ).fetchall()
        return [_pine_row_to_dict(r) for r in rows]
    finally:
        conn.close()


def get_pine_script(script_id: str) -> dict | None:
    sid = (script_id or "").strip()
    if not sid:
        return None
    conn = connect()
    try:
        row = conn.execute(
            "SELECT id, name, source, pine_version, created_at, updated_at"
            " FROM pine_scripts WHERE id=?",
            (sid,),
        ).fetchone()
        return _pine_row_to_dict(row) if row else None
    finally:
        conn.close()


def upsert_pine_script(
    script_id: str,
    name: str,
    source: str,
    pine_version: int | None = None,
    updated_at: int | None = None,
    created_at: int | None = None,
) -> dict:
    sid = (script_id or "").strip()
    if not sid:
        raise ValueError("脚本 id 不能为空")
    clean_name = (name or "").strip() or "Untitled script"
    clean_source = source if isinstance(source, str) else str(source or "")
    ver = int(pine_version) if pine_version else detect_pine_version(clean_source)
    now_ms = int(time.time() * 1000)
    upd = int(updated_at) if updated_at else now_ms
    crt = int(created_at) if created_at else upd
    conn = connect()
    try:
        conn.execute(
            "INSERT INTO pine_scripts"
            " (id, name, source, pine_version, created_at, updated_at)"
            " VALUES (?, ?, ?, ?, ?, ?)"
            " ON CONFLICT(id) DO UPDATE SET"
            "  name=excluded.name,"
            "  source=excluded.source,"
            "  pine_version=excluded.pine_version,"
            "  updated_at=excluded.updated_at",
            (sid, clean_name, clean_source, ver, crt, upd),
        )
        conn.commit()
        row = conn.execute(
            "SELECT id, name, source, pine_version, created_at, updated_at"
            " FROM pine_scripts WHERE id=?",
            (sid,),
        ).fetchone()
        return _pine_row_to_dict(row)
    finally:
        conn.close()


def delete_pine_script(script_id: str) -> bool:
    sid = (script_id or "").strip()
    if not sid:
        return False
    conn = connect()
    try:
        cur = conn.execute("DELETE FROM pine_scripts WHERE id=?", (sid,))
        conn.execute(
            "UPDATE pine_script_drafts SET script_id=NULL WHERE script_id=?",
            (sid,),
        )
        conn.commit()
        return cur.rowcount > 0
    finally:
        conn.close()


def import_pine_scripts(items: list[dict]) -> int:
    """将浏览器旧 localStorage 中的脚本按 updated_at 取新合入 pine_scripts 表。"""
    now_ms = int(time.time() * 1000)
    imported = 0
    conn = connect()
    try:
        for item in items or []:
            if not isinstance(item, dict):
                continue
            sid = str(item.get("id") or "").strip()
            if not sid:
                continue
            name = str(item.get("name") or "").strip() or "Untitled script"
            source = str(item.get("source") or "")
            try:
                ver = int(item.get("pine") or detect_pine_version(source))
            except (TypeError, ValueError):
                ver = detect_pine_version(source)
            try:
                upd = int(item.get("updated") or now_ms)
            except (TypeError, ValueError):
                upd = now_ms
            try:
                crt = int(item.get("created") or upd)
            except (TypeError, ValueError):
                crt = upd
            existing = conn.execute(
                "SELECT updated_at FROM pine_scripts WHERE id=?",
                (sid,),
            ).fetchone()
            if existing is None:
                conn.execute(
                    "INSERT INTO pine_scripts"
                    " (id, name, source, pine_version, created_at, updated_at)"
                    " VALUES (?, ?, ?, ?, ?, ?)",
                    (sid, name, source, ver, crt, upd),
                )
                imported += 1
            elif upd > int(existing["updated_at"] or 0):
                conn.execute(
                    "UPDATE pine_scripts"
                    " SET name=?, source=?, pine_version=?, updated_at=?"
                    " WHERE id=?",
                    (name, source, ver, upd, sid),
                )
                imported += 1
        conn.commit()
        return imported
    finally:
        conn.close()


def replace_all_pine_scripts(items: list[dict]) -> int:
    """全量替换 pine_scripts 表（供兼容旧 /api/tradex/pine-storage PUT 调用）。"""
    now_ms = int(time.time() * 1000)
    conn = connect()
    try:
        existing_created = {
            r["id"]: int(r["created_at"] or now_ms)
            for r in conn.execute("SELECT id, created_at FROM pine_scripts").fetchall()
        }
        conn.execute("DELETE FROM pine_scripts")
        seen: set[str] = set()
        count = 0
        for idx, item in enumerate(items or []):
            if not isinstance(item, dict):
                continue
            sid = str(item.get("id") or "").strip()
            if not sid or sid in seen:
                continue
            seen.add(sid)
            name = str(item.get("name") or "").strip() or "Untitled script"
            source = str(item.get("source") or "")
            try:
                ver = int(item.get("pine") or detect_pine_version(source))
            except (TypeError, ValueError):
                ver = detect_pine_version(source)
            try:
                upd = int(item.get("updated") or now_ms)
            except (TypeError, ValueError):
                upd = now_ms
            crt = existing_created.get(sid, now_ms + idx)
            conn.execute(
                "INSERT INTO pine_scripts"
                " (id, name, source, pine_version, created_at, updated_at)"
                " VALUES (?, ?, ?, ?, ?, ?)",
                (sid, name, source, ver, crt, upd),
            )
            count += 1
        conn.commit()
        return count
    finally:
        conn.close()


def get_pine_draft(username: str = "") -> tuple[dict | None, int]:
    user = (username or "").strip() or _PINE_DEFAULT_USER
    conn = connect()
    try:
        row = conn.execute(
            "SELECT script_id, name, source, updated_at"
            " FROM pine_script_drafts WHERE username=?",
            (user,),
        ).fetchone()
        if row is None and user != _PINE_DEFAULT_USER:
            row = conn.execute(
                "SELECT script_id, name, source, updated_at"
                " FROM pine_script_drafts WHERE username=?",
                (_PINE_DEFAULT_USER,),
            ).fetchone()
        if row is None:
            return None, 0
        draft = {
            "id": row["script_id"] or None,
            "name": row["name"] or "Untitled script",
            "source": row["source"] or "",
        }
        return draft, int(row["updated_at"] or 0)
    finally:
        conn.close()


def save_pine_draft(
    username: str,
    draft: dict | None,
    updated_at: int | None = None,
) -> int:
    user = (username or "").strip() or _PINE_DEFAULT_USER
    conn = connect()
    try:
        if draft is None:
            conn.execute(
                "DELETE FROM pine_script_drafts WHERE username=?",
                (user,),
            )
            conn.commit()
            return 0
        now_ms = int(time.time() * 1000)
        upd = int(updated_at) if updated_at else now_ms
        script_id = str(draft.get("id") or "").strip() or None
        name = str(draft.get("name") or "").strip() or "Untitled script"
        source = str(draft.get("source") or "")
        conn.execute(
            "INSERT INTO pine_script_drafts"
            " (username, script_id, name, source, updated_at)"
            " VALUES (?, ?, ?, ?, ?)"
            " ON CONFLICT(username) DO UPDATE SET"
            "  script_id=excluded.script_id,"
            "  name=excluded.name,"
            "  source=excluded.source,"
            "  updated_at=excluded.updated_at",
            (user, script_id, name, source, upd),
        )
        conn.commit()
        return upd
    finally:
        conn.close()


# ---------------- TradeX K 线图布局与指标模板（tradex_chart_layouts 表） ----------------

_LAYOUT_KINDS = ("layouts", "templates")
_LAYOUT_MAX_DOC = 2_000_000
_LAYOUT_ID_RE = re.compile(r"^[0-9a-zA-Z_-]{1,40}$")
_LAYOUT_CTRL_RE = re.compile(r"[\x00-\x1f]")


def migrate_legacy_tradex_layouts(json_path: str | Path) -> int:
    """将早期落在磁盘 TRADEX_DATA/layouts.json 中的 K 线图布局与指标模板
    一次性无损迁移到数据库 tradex_chart_layouts 表。"""
    p = Path(json_path)
    if not p.is_file():
        return 0
    abs_path = os.path.abspath(str(p))
    marker_key = f"_tradex_layouts_migrated_v1:{abs_path.lower()}"
    conn = connect()
    try:
        marker = conn.execute(
            "SELECT value FROM local_settings WHERE key=?",
            (marker_key,),
        ).fetchone()
        if marker is not None and marker["value"] == "1":
            return 0
        try:
            data = json.loads(p.read_text(encoding="utf-8"))
        except (OSError, ValueError):
            data = None
        imported = 0
        now_s = int(time.time())
        if isinstance(data, dict):
            for kind in _LAYOUT_KINDS:
                bucket = data.get(kind)
                if not isinstance(bucket, dict):
                    continue
                for item_id, item in bucket.items():
                    sid = str(item_id or "").strip()
                    if not sid or not isinstance(item, dict):
                        continue
                    name = _LAYOUT_CTRL_RE.sub(
                        "", str(item.get("name") or "").strip()
                    )[:60] or "Untitled"
                    summary = str(item.get("summary") or "")[:120]
                    doc = item.get("doc")
                    if not isinstance(doc, dict):
                        doc = {}
                    doc_json = json.dumps(doc, ensure_ascii=False)
                    try:
                        saved_at = int(item.get("saved_at") or now_s)
                    except (TypeError, ValueError):
                        saved_at = now_s
                    cur = conn.execute(
                        "INSERT OR IGNORE INTO tradex_chart_layouts"
                        " (kind, id, name, summary, doc_json, saved_at)"
                        " VALUES (?, ?, ?, ?, ?, ?)",
                        (kind, sid, name, summary, doc_json, saved_at),
                    )
                    if cur.rowcount > 0:
                        imported += 1
        conn.execute(
            "INSERT INTO local_settings (key, value) VALUES (?, '1')"
            " ON CONFLICT(key) DO UPDATE SET value='1'",
            (marker_key,),
        )
        conn.commit()
        return imported
    finally:
        conn.close()


def list_tradex_layouts() -> dict:
    """按 TradeX /api/layouts 口径返回全部布局与指标模板摘要（不含重文档）。"""
    conn = connect()
    try:
        out: dict[str, list[dict]] = {k: [] for k in _LAYOUT_KINDS}
        rows = conn.execute(
            "SELECT kind, id, name, summary, saved_at"
            " FROM tradex_chart_layouts"
            " ORDER BY saved_at DESC, id ASC"
        ).fetchall()
        for r in rows:
            kind = r["kind"]
            if kind in out:
                out[kind].append({
                    "id": r["id"],
                    "name": r["name"] or "",
                    "saved_at": int(r["saved_at"] or 0),
                    "summary": r["summary"] or "",
                })
        return out
    finally:
        conn.close()


def get_tradex_layout(kind: str, layout_id: str) -> dict | None:
    """读取单个布局或指标模板完整文档（与 layouts_store.get 返回结构一致）。"""
    k = (kind or "layouts").strip()
    sid = (layout_id or "").strip()
    if k not in _LAYOUT_KINDS or not sid:
        return None
    conn = connect()
    try:
        row = conn.execute(
            "SELECT name, summary, doc_json, saved_at"
            " FROM tradex_chart_layouts WHERE kind=? AND id=?",
            (k, sid),
        ).fetchone()
        if row is None:
            return None
        try:
            doc = json.loads(row["doc_json"] or "{}")
        except (ValueError, TypeError):
            doc = {}
        return {
            "name": row["name"] or "",
            "saved_at": int(row["saved_at"] or 0),
            "summary": row["summary"] or "",
            "doc": doc,
        }
    finally:
        conn.close()


def handle_tradex_layouts_post(path: str, body: bytes) -> tuple[int, dict]:
    """处理 POST /api/layouts/save 与 /api/layouts/delete（与 layouts_store.handle_post 同口径）。"""
    if len(body or b"") > 2_100_000:
        return 413, {"error": "too large"}
    try:
        req = json.loads(body or b"{}")
    except ValueError:
        return 400, {"error": "bad JSON"}
    if not isinstance(req, dict):
        return 400, {"error": "bad JSON"}
    kind = str(req.get("kind") or "layouts")
    if kind not in _LAYOUT_KINDS:
        return 400, {"error": "kind must be layouts or templates"}
    clean_path = (path or "").rstrip("/")
    conn = connect()
    try:
        if clean_path.endswith("/delete") or clean_path == "delete":
            sid = str(req.get("id") or "")
            conn.execute(
                "DELETE FROM tradex_chart_layouts WHERE kind=? AND id=?",
                (kind, sid),
            )
            if kind == "layouts" and sid:
                conn.execute(
                    "DELETE FROM local_settings"
                    " WHERE key LIKE 'tradex_active_layout:%' AND value=?",
                    (sid,),
                )
            conn.commit()
            return 200, {"ok": True}
        if clean_path.endswith("/save") or clean_path == "save":
            name = _LAYOUT_CTRL_RE.sub(
                "", str(req.get("name") or "").strip()
            )[:60] or "Untitled"
            doc = req.get("doc")
            if not isinstance(doc, dict):
                return 400, {"error": "doc must be an object"}
            doc_json = json.dumps(doc, ensure_ascii=False)
            if len(doc_json.encode("utf-8")) > _LAYOUT_MAX_DOC:
                return 413, {"error": "layout too large (over 2 MB)"}
            sid = str(req.get("id") or "").strip() or uuid.uuid4().hex[:12]
            if not _LAYOUT_ID_RE.fullmatch(sid):
                return 400, {"error": "bad id"}
            summary = str(req.get("summary") or "")[:120]
            saved_at = int(time.time())
            conn.execute(
                "INSERT INTO tradex_chart_layouts"
                " (kind, id, name, summary, doc_json, saved_at)"
                " VALUES (?, ?, ?, ?, ?, ?)"
                " ON CONFLICT(kind, id) DO UPDATE SET"
                "  name=excluded.name,"
                "  summary=excluded.summary,"
                "  doc_json=excluded.doc_json,"
                "  saved_at=excluded.saved_at",
                (kind, sid, name, summary, doc_json, saved_at),
            )
            conn.commit()
            return 200, {"ok": True, "id": sid}
        return 404, {"error": "not found"}
    finally:
        conn.close()


_ACTIVE_LAYOUT_PREFIX = "tradex_active_layout:"
_ACTIVE_LAYOUT_DEFAULT_USER = "__default__"


def _active_layout_key(username: str = "") -> str:
    user = (username or "").strip() or _ACTIVE_LAYOUT_DEFAULT_USER
    return _ACTIVE_LAYOUT_PREFIX + user


def get_active_tradex_layout_id(username: str = "") -> str:
    """读取用户最近激活的 TradeX 图表布局 ID（未设置返回空串）。"""
    key = _active_layout_key(username)
    fallback_key = _active_layout_key("")
    conn = connect()
    try:
        row = conn.execute(
            "SELECT value FROM local_settings WHERE key=?",
            (key,),
        ).fetchone()
        if (row is None or not (row["value"] or "").strip()) and key != fallback_key:
            row = conn.execute(
                "SELECT value FROM local_settings WHERE key=?",
                (fallback_key,),
            ).fetchone()
        return (row["value"] or "").strip() if row else ""
    finally:
        conn.close()


def set_active_tradex_layout_id(username: str, layout_id: str) -> bool:
    """持久化用户当前激活的 TradeX 图表布局 ID。空串表示清除；非空须存在。"""
    key = _active_layout_key(username)
    sid = (layout_id or "").strip()
    conn = connect()
    try:
        if not sid:
            conn.execute("DELETE FROM local_settings WHERE key=?", (key,))
            conn.commit()
            return True
        exists = conn.execute(
            "SELECT 1 FROM tradex_chart_layouts WHERE kind='layouts' AND id=?",
            (sid,),
        ).fetchone()
        if exists is None:
            return False
        conn.execute(
            "INSERT INTO local_settings (key, value) VALUES (?, ?)"
            " ON CONFLICT(key) DO UPDATE SET value=excluded.value",
            (key, sid),
        )
        conn.commit()
        return True
    finally:
        conn.close()


def resolve_active_tradex_layout(username: str = "") -> dict | None:
    """解析页面打开/刷新时应自动加载的权威 TradeX 布局：
      1. 数据库中记录的当前用户激活布局（若仍存在）；
      2. 否则优先名为 default（忽略大小写）的最新布局；
      3. 否则取最近保存的一条布局；无布局返回 None。
    """
    key = _active_layout_key(username)
    fallback_key = _active_layout_key("")
    conn = connect()
    try:
        row = None
        for k in (key,) if key == fallback_key else (key, fallback_key):
            pref = conn.execute(
                "SELECT value FROM local_settings WHERE key=?",
                (k,),
            ).fetchone()
            cand_id = (pref["value"] or "").strip() if pref else ""
            if cand_id:
                row = conn.execute(
                    "SELECT id, name, summary, doc_json, saved_at"
                    " FROM tradex_chart_layouts WHERE kind='layouts' AND id=?",
                    (cand_id,),
                ).fetchone()
                if row is not None:
                    break
        if row is None:
            row = conn.execute(
                "SELECT id, name, summary, doc_json, saved_at"
                " FROM tradex_chart_layouts"
                " WHERE kind='layouts' AND LOWER(TRIM(name)) = 'default'"
                " ORDER BY saved_at DESC, id ASC LIMIT 1"
            ).fetchone()
        if row is None:
            row = conn.execute(
                "SELECT id, name, summary, doc_json, saved_at"
                " FROM tradex_chart_layouts"
                " WHERE kind='layouts'"
                " ORDER BY saved_at DESC, id ASC LIMIT 1"
            ).fetchone()
        if row is None:
            return None
        try:
            doc = json.loads(row["doc_json"] or "{}")
        except (ValueError, TypeError):
            doc = {}
        return {
            "id": row["id"],
            "name": row["name"] or "",
            "summary": row["summary"] or "",
            "saved_at": int(row["saved_at"] or 0),
            "doc": doc if isinstance(doc, dict) else {},
        }
    finally:
        conn.close()

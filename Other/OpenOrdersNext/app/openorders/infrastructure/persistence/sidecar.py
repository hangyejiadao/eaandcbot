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
import sqlite3
import threading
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

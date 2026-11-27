# -*- coding: utf-8 -*-
"""Python 独有数据的边车库(与共享的旧库严格分开)。

旧 .NET 库里没有对应实体的 Python 独有功能——AI 信号台账、
信号定时任务、微信待发队列、磁盘阈值等本机设置——存放在应用
目录下的 openorders-next.db(可用 OPENORDERS_SIDECAR_DB 指定)。
共享库(OPENORDERS_DB)只按 EF 架构读写,永不在其中建表。
"""

from __future__ import annotations

import os
import sqlite3
import threading
from pathlib import Path

DEFAULT_SIDECAR = str(
    Path(__file__).resolve().parent.parent.parent.parent
    / "data" / "openorders-next.db")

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
]

_lock = threading.Lock()
_ready = False


def sidecar_path() -> str:
    return os.environ.get("OPENORDERS_SIDECAR_DB", DEFAULT_SIDECAR)


def connect() -> sqlite3.Connection:
    global _ready
    path = sidecar_path()
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    conn = sqlite3.connect(path, timeout=10)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA busy_timeout = 5000")
    if not _ready:
        with _lock:
            if not _ready:
                for statement in _DDL:
                    conn.execute(statement)
                conn.commit()
                _ready = True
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

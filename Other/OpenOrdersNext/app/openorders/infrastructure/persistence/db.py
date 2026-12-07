# -*- coding: utf-8 -*-
"""数据层:统一单库 SQLite(默认 data/openorders-next.db)。

业务主表(与原 .NET EF Core 架构逐列兼容)、应用日志表(SerilogEvents)与
OpenOrdersNext 自有表(见 sidecar.py)默认全部保存在同一个 SQLite 文件中，
路径经 OPENORDERS_DB 指定(默认 data/openorders-next.db)。

- 全新服务器首次启动时自动创建数据库文件并建齐全部表与索引(IF NOT EXISTS)；
- 已有旧服升级时(例如 OPENORDERS_DB 指向旧库 OpenOrders.db)保留全部原有数据，
  仅无损补齐缺失表(如 SerilogEvents、Mt5AccountProfiles、LogMcpSettings)。
- 如显式设置环境变量 OPENORDERS_LOG_DB，仍支持将应用日志单独存放。
"""

from __future__ import annotations

import os
import sqlite3
import threading
from datetime import datetime, timezone
from pathlib import Path

from .schema import SCHEMA_DDL

DEFAULT_DB = str(Path(__file__).resolve().parent.parent.parent.parent
                 / "data" / "openorders-next.db")

_init_lock = threading.Lock()
_initialized_path: str | None = None


def db_path() -> str:
    return os.environ.get("OPENORDERS_DB") or DEFAULT_DB


def log_db_path() -> str:
    configured = os.environ.get("OPENORDERS_LOG_DB", "").strip()
    if configured:
        return configured
    return db_path()


def connect() -> sqlite3.Connection:
    path = db_path()
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    conn = sqlite3.connect(path, timeout=10)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA busy_timeout = 5000")
    try:
        conn.execute("PRAGMA journal_size_limit = 67108864")
        conn.execute("PRAGMA synchronous = NORMAL")
    except sqlite3.Error:
        pass
    return conn


def connect_log() -> sqlite3.Connection:
    path = log_db_path()
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    conn = sqlite3.connect(path, timeout=10)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA busy_timeout = 5000")
    try:
        # 同 .NET ApplicationLogConnectionInterceptor:WAL 封顶
        # 64MB + WAL 推荐同步等级,避免 -wal 长期膨胀
        conn.execute("PRAGMA journal_size_limit = 67108864")
        conn.execute("PRAGMA synchronous = NORMAL")
    except sqlite3.Error:
        pass
    return conn


def init() -> list[int]:
    """初始化单库(自动建表/无损补表并启用 WAL 模式)。"""
    global _initialized_path
    with _init_lock:
        path = db_path()
        if _initialized_path == path and Path(path).exists():
            return []
        conn = connect()
        try:
            for statement in SCHEMA_DDL:
                conn.execute(statement)
            conn.commit()
            try:
                conn.execute("PRAGMA journal_mode = WAL")
                conn.execute("PRAGMA journal_size_limit = 67108864")
            except sqlite3.Error:
                pass
        finally:
            conn.close()
        # 如显式配置了独立日志库，确保其中也有 SerilogEvents 表
        log_path = log_db_path()
        if os.path.abspath(log_path) != os.path.abspath(path):
            lconn = connect_log()
            try:
                for statement in SCHEMA_DDL:
                    if "SerilogEvents" in statement:
                        lconn.execute(statement)
                lconn.commit()
            finally:
                lconn.close()
        _initialized_path = path
        return []


def now_str() -> str:
    """本地时间文本(仅展示用途;落库时间一律走 ef.utc_text)。"""
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


_LEVEL_NAMES = {"info": "Information", "warn": "Warning",
                "error": "Error", "debug": "Debug"}


def log(message: str, level: str = "info") -> None:
    """写一行应用日志到共享日志库(serilog-log.db 的 SerilogEvents 表)。"""
    try:
        conn = connect_log()
        try:
            stamp = datetime.now(timezone.utc).strftime(
                "%Y-%m-%d %H:%M:%S.%f")
            conn.execute(
                "INSERT INTO SerilogEvents (Timestamp, Level,"
                " MessageTemplate, Message, Exception, Properties)"
                " VALUES (?, ?, ?, ?, NULL, '{}')",
                (stamp, _LEVEL_NAMES.get(level, "Information"),
                 message, message))
            conn.commit()
        finally:
            conn.close()
    except sqlite3.Error:
        # 日志库不可用时不中断业务(例如本机开发未部署日志库)
        pass

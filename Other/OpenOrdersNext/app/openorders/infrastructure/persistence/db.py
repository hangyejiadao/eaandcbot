# -*- coding: utf-8 -*-
"""数据层:直连旧 OpenOrders(.NET)的现有数据库,不建新库、不搬数据。

主库是 .NET 版一直在用的 OpenOrders.db(EF Core 架构),路径经
OPENORDERS_DB 指定(47 上为 App_Data/OpenOrders.db);本模块只建
连接并校验它确实是旧库,表结构一概不动——架构演进仍归 .NET 的
EF Migrations,Python 侧按 EF 实体读写(见 ef.py 的口径)。
日志库是同目录/日志目录下的 serilog-log.db(SerilogEvents 表),与 .NET
共用:db.log 写进去的行,旧系统的日志页与日志 MCP 同样能查。
"""

from __future__ import annotations

import os
import sqlite3
import threading
from datetime import datetime, timezone
from pathlib import Path

DEFAULT_DB = str(Path(__file__).resolve().parent.parent.parent.parent
                 / "data" / "OpenOrders.db")

# 旧库的标志性表:启动校验用,缺了说明 OPENORDERS_DB 指错了地方
_EF_TABLES = ("Users", "AiConfigurations", "SuperEaStrategyConfigs",
              "SuperEaStrategyEntries", "EaCommunicationSettings",
              "LicenseSettings", "Mt5AccountProfiles")

_init_lock = threading.Lock()
_initialized = False


def db_path() -> str:
    return os.environ.get("OPENORDERS_DB", DEFAULT_DB)


def log_db_path() -> str:
    configured = os.environ.get("OPENORDERS_LOG_DB", "")
    if configured:
        return configured
    return str(Path(db_path()).parent / "serilog-log.db")


def connect() -> sqlite3.Connection:
    path = db_path()
    conn = sqlite3.connect(path, timeout=10)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA busy_timeout = 5000")
    return conn


def connect_log() -> sqlite3.Connection:
    conn = sqlite3.connect(log_db_path(), timeout=10)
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
    """启动校验:确认 OPENORDERS_DB 指向旧 .NET 库(不做任何建表)。"""
    global _initialized
    with _init_lock:
        if _initialized:
            return []
        path = db_path()
        if not Path(path).exists():
            raise RuntimeError(
                f"数据库不存在:{path}。新系统直连旧 OpenOrders 的"
                "现有数据库,请把 OPENORDERS_DB 指向旧库的"
                " OpenOrders.db(47 上在 App_Data 目录)")
        conn = connect()
        try:
            tables = {row["name"] for row in conn.execute(
                "SELECT name FROM sqlite_master WHERE type='table'")}
        finally:
            conn.close()
        missing = [t for t in _EF_TABLES if t not in tables]
        if missing:
            raise RuntimeError(
                f"{path} 不像旧 OpenOrders 数据库,缺少表:{missing}")
        # 主库切 WAL:每个 API 请求都要写一条请求日志,回滚日志
        # 模式下写事务会把读挡在外面排队(busy_timeout 5 秒,列表
        # 接口能被拖到约 5 秒);WAL 下读写互不阻塞。journal_mode
        # 是数据库文件属性、不是表结构,设置一次即持久生效;
        # -wal 封顶 64MB 与日志库/保留清理的口径一致。设置失败
        # (如文件系统不支持)不拦启动,下次启动会再试。
        conn = connect()
        try:
            conn.execute("PRAGMA journal_mode = WAL")
            conn.execute("PRAGMA journal_size_limit = 67108864")
        except sqlite3.Error:
            pass
        finally:
            conn.close()
        _initialized = True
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

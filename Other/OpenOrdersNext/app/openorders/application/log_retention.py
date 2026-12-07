# -*- coding: utf-8 -*-
"""
日志保留清理(应用服务,对应 .NET 版 LogRetentionService +
LogRetentionJob,提交 e1a42f6 的治理口径):

  - 请求日志(主库 RequestLogs)与应用日志(日志库 SerilogEvents)各自
    只保留最新 10,000 条,超出的最旧记录删除;
  - 清理后对两个库执行 wal_checkpoint(TRUNCATE),并给连接设置
    journal_size_limit=64MB,避免 -wal 文件长期膨胀;
  - 文件日志只留 3 天:共享日志目录里的 web-log-*.txt(老系统
    Serilog 按天滚动文件)按修改时间删除 3 天前的;
  - 调度:进程启动时先跑一次,之后每天北京时间 03:00 跑一次
    (对应 .NET TickerQ 的每日 03:00 任务);页面上有手动
    「立即清理」入口调用同一服务函数。
"""

from __future__ import annotations

import time
from datetime import datetime, timedelta
from pathlib import Path
from zoneinfo import ZoneInfo

from ..domain.tz import get_tz
from ..infrastructure.persistence import db

KEEP_LATEST = 10000
FILE_LOG_KEEP_DAYS = 3
JOURNAL_SIZE_LIMIT = 67108864  # 64MB,同 .NET 拦截器
_BEIJING = get_tz("Asia/Shanghai")


def _trim_table(conn, table: str, keep_latest: int) -> int:
    """把表裁到最新 keep_latest 条(Id 最大者最新),返回删除数。"""
    row = conn.execute(
        f"SELECT Id FROM {table} ORDER BY Id DESC LIMIT 1 OFFSET ?",
        (keep_latest,)).fetchone()
    if row is None:
        return 0
    cutoff = row[0]
    cur = conn.execute(f"DELETE FROM {table} WHERE Id <= ?", (cutoff,))
    return cur.rowcount if cur.rowcount is not None else 0


def _truncate_wal(conn) -> None:
    try:
        conn.execute(f"PRAGMA journal_size_limit = {JOURNAL_SIZE_LIMIT}")
        conn.execute("PRAGMA wal_checkpoint(TRUNCATE)")
    except Exception:
        pass  # 有读连接阻塞时只截断可截断部分,失败不影响清理结果


def cleanup_file_logs(log_dir: Path, keep_days: int = FILE_LOG_KEEP_DAYS,
                      now: float | None = None) -> int:
    """删除日志目录里超过保留天数的 web-log-*.txt 文件日志。"""
    if not log_dir or not log_dir.exists():
        return 0
    cutoff = (now if now is not None else time.time()) \
        - keep_days * 86400
    deleted = 0
    for path in log_dir.glob("web-log-*.txt"):
        try:
            if path.stat().st_mtime < cutoff:
                path.unlink()
                deleted += 1
        except OSError:
            pass
    return deleted


def cleanup_logs(keep_latest: int = KEEP_LATEST) -> dict:
    """执行一次完整保留清理,返回各类删除计数。"""
    if keep_latest < 0:
        raise ValueError("keep_latest 不能为负数")
    result = {"request_logs_deleted": 0, "app_logs_deleted": 0,
              "file_logs_deleted": 0, "keep_latest": keep_latest}
    same_db = Path(db.log_db_path()).resolve() == Path(db.db_path()).resolve()
    conn = db.connect()
    try:
        try:
            result["request_logs_deleted"] = _trim_table(
                conn, "RequestLogs", keep_latest)
            conn.commit()
        except Exception:
            conn.rollback()
        if same_db:
            try:
                result["app_logs_deleted"] = _trim_table(
                    conn, "SerilogEvents", keep_latest)
                conn.commit()
            except Exception:
                conn.rollback()
        _truncate_wal(conn)
    finally:
        conn.close()
    if not same_db:
        log_conn = db.connect_log()
        try:
            try:
                result["app_logs_deleted"] = _trim_table(
                    log_conn, "SerilogEvents", keep_latest)
                log_conn.commit()
            except Exception:
                log_conn.rollback()
            _truncate_wal(log_conn)
        finally:
            log_conn.close()
    log_dir = Path(db.log_db_path()).parent
    result["file_logs_deleted"] = cleanup_file_logs(log_dir)
    return result


def _seconds_until_next_run(now: datetime | None = None) -> float:
    """距下一次北京时间 03:00 的秒数。"""
    now = now or datetime.now(_BEIJING)
    target = now.replace(hour=3, minute=0, second=0, microsecond=0)
    if target <= now:
        target += timedelta(days=1)
    return max(60.0, (target - now).total_seconds())


def run_log_retention_loop(log) -> None:
    """后台循环:启动先清理一次,之后每天北京时间 03:00 清理。"""
    while True:
        try:
            result = cleanup_logs()
            log(f"日志保留清理完成:请求日志删除 "
                f"{result['request_logs_deleted']} 条,应用日志删除 "
                f"{result['app_logs_deleted']} 条,文件日志删除 "
                f"{result['file_logs_deleted']} 个")
        except Exception as e:
            log(f"日志保留清理异常:{e}", "warn")
        time.sleep(_seconds_until_next_run())

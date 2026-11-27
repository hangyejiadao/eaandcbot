# -*- coding: utf-8 -*-
"""
服务器信息与磁盘监控(应用服务,对应 .NET 版 ServerInfo 页 +
DiskMonitorService,提交 e1a42f6):

  - 服务器信息:系统/Python/运行时长/内存/磁盘/数据库体积等;
  - 磁盘监控:每小时检查一次数据盘使用率,达到阈值(系统设置
    disk_threshold_percent,默认 90)时写 warn 日志告警,同一轮
    超标 24 小时内不重复,回落到阈值下自动重新布防(口径同 .NET)。
    微信/邮件双通道告警在相应子系统接入后挂到同一触发点。
"""

from __future__ import annotations

from ..infrastructure.persistence import sidecar

import os
import platform
import shutil
import sys
import time
from pathlib import Path

from ..infrastructure.persistence.db import now_str

_STARTED_AT = time.time()
_THRESHOLD_KEY = "disk_threshold_percent"
_LAST_ALERT_KEY = "disk_last_alert_at"
_ALERT_ACTIVE_KEY = "disk_alert_active"


def _memory_info() -> dict:
    info = {}
    try:
        meminfo = {}
        for line in Path("/proc/meminfo").read_text().splitlines():
            parts = line.split(":")
            if len(parts) == 2:
                meminfo[parts[0].strip()] = parts[1].strip()
        total_kb = int(meminfo.get("MemTotal", "0").split()[0])
        avail_kb = int(meminfo.get("MemAvailable", "0").split()[0])
        info["total_mb"] = round(total_kb / 1024)
        info["available_mb"] = round(avail_kb / 1024)
        info["used_percent"] = round(
            (1 - avail_kb / total_kb) * 100, 1) if total_kb else None
    except Exception:
        pass
    return info


class SystemInfoService:
    def __init__(self, connect, db_path: str):
        self._connect = connect
        self._db_path = db_path
        # 告警通知钩子(宿主注入):fn(text),微信/邮件双通道
        self.notify = None

    def _setting(self, conn, key: str, default: str = "") -> str:
        return sidecar.get_setting(key, default)

    def _set_setting(self, conn, key: str, value: str) -> None:
        sidecar.set_setting(key, value)

    def disk_threshold(self) -> int:
        conn = self._connect()
        try:
            raw = self._setting(conn, _THRESHOLD_KEY, "90")
            try:
                return max(1, min(99, int(raw)))
            except ValueError:
                return 90
        finally:
            conn.close()

    def set_disk_threshold(self, percent: int) -> int:
        percent = max(1, min(99, int(percent)))
        conn = self._connect()
        try:
            self._set_setting(conn, _THRESHOLD_KEY, str(percent))
            conn.commit()
        finally:
            conn.close()
        return percent

    def collect(self) -> dict:
        anchor = Path(self._db_path).resolve()
        disk = shutil.disk_usage(anchor.parent if anchor.parent.exists()
                                 else Path.cwd())
        db_size = anchor.stat().st_size if anchor.exists() else 0
        conn = self._connect()
        try:
            counts = {}
            for label, table in (("策略配置", "strategy_configs"),
                                 ("AI 定时任务", "ai_scheduled_tasks"),
                                 ("应用日志", "app_logs"),
                                 ("请求日志", "request_logs"),
                                 ("用户", "users")):
                try:
                    counts[label] = conn.execute(
                        f"SELECT COUNT(*) AS n FROM {table}").fetchone()["n"]
                except Exception:
                    counts[label] = None
        finally:
            conn.close()
        return {
            "hostname": platform.node(),
            "os": f"{platform.system()} {platform.release()}",
            "machine": platform.machine(),
            "python": sys.version.split()[0],
            "cpu_count": os.cpu_count(),
            "memory": _memory_info(),
            "disk": {
                "path": str(anchor.parent),
                "total_gb": round(disk.total / 1e9, 2),
                "used_gb": round(disk.used / 1e9, 2),
                "free_gb": round(disk.free / 1e9, 2),
                "used_percent": round(disk.used / disk.total * 100, 1)
                if disk.total else None,
            },
            "db_size_mb": round(db_size / 1e6, 2),
            "uptime_minutes": round((time.time() - _STARTED_AT) / 60, 1),
            "now": now_str(),
            "disk_threshold_percent": self.disk_threshold(),
            "counts": counts,
        }

    def check_disk_once(self, log) -> None:
        """磁盘监控单次检查(宿主每小时调用):超标告警 + 24 小时去重
        + 回落重新布防。"""
        info = self.collect()
        percent = info["disk"]["used_percent"]
        threshold = info["disk_threshold_percent"]
        if percent is None:
            return
        conn = self._connect()
        try:
            active = self._setting(conn, _ALERT_ACTIVE_KEY, "0") == "1"
            last_alert = self._setting(conn, _LAST_ALERT_KEY, "")
            if percent >= threshold:
                due = True
                if active and last_alert:
                    from datetime import datetime
                    try:
                        last_dt = datetime.strptime(
                            last_alert, "%Y-%m-%d %H:%M:%S")
                        now_dt = datetime.strptime(
                            now_str(), "%Y-%m-%d %H:%M:%S")
                        due = (now_dt - last_dt).total_seconds() >= 24 * 3600
                    except ValueError:
                        due = True
                if due:
                    alert_text = (
                        f"磁盘空间告警:数据盘使用率 {percent}% 已达到"
                        f"阈值 {threshold}%(路径 {info['disk']['path']}),"
                        f"请及时清理")
                    log(alert_text, "warn")
                    if self.notify is not None:
                        try:
                            self.notify(alert_text)
                        except Exception:
                            pass
                    self._set_setting(conn, _LAST_ALERT_KEY, now_str())
                    self._set_setting(conn, _ALERT_ACTIVE_KEY, "1")
                    conn.commit()
            elif active:
                self._set_setting(conn, _ALERT_ACTIVE_KEY, "0")
                conn.commit()
        finally:
            conn.close()


def run_disk_monitor_loop(service: SystemInfoService, log,
                          interval: float = 3600.0) -> None:
    while True:
        try:
            service.check_disk_once(log)
        except Exception:
            pass  # 监控异常不退出循环
        time.sleep(interval)

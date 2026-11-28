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


def _memory_bytes() -> tuple[int, int]:
    """物理内存 (总量, 可用) 字节:Windows 走 GlobalMemoryStatusEx,
    Linux 读 /proc/meminfo,再退 psutil(若可用);失败返回 (-1, -1)。
    口径同 .NET ServerInfoService.GetMemoryBytes。"""
    try:
        if os.name == "nt":
            import ctypes

            class _MemoryStatusEx(ctypes.Structure):
                _fields_ = [
                    ("dwLength", ctypes.c_ulong),
                    ("dwMemoryLoad", ctypes.c_ulong),
                    ("ullTotalPhys", ctypes.c_ulonglong),
                    ("ullAvailPhys", ctypes.c_ulonglong),
                    ("ullTotalPageFile", ctypes.c_ulonglong),
                    ("ullAvailPageFile", ctypes.c_ulonglong),
                    ("ullTotalVirtual", ctypes.c_ulonglong),
                    ("ullAvailVirtual", ctypes.c_ulonglong),
                    ("ullAvailExtendedVirtual", ctypes.c_ulonglong),
                ]

            status = _MemoryStatusEx()
            status.dwLength = ctypes.sizeof(_MemoryStatusEx)
            if ctypes.windll.kernel32.GlobalMemoryStatusEx(
                    ctypes.byref(status)):
                return int(status.ullTotalPhys), int(status.ullAvailPhys)
            return -1, -1
        meminfo = {}
        for line in Path("/proc/meminfo").read_text().splitlines():
            parts = line.split(":")
            if len(parts) == 2:
                meminfo[parts[0].strip()] = parts[1].strip()
        total_kb = int(meminfo.get("MemTotal", "0").split()[0])
        avail_kb = int(meminfo.get("MemAvailable", "0").split()[0])
        return total_kb * 1024, avail_kb * 1024
    except Exception:
        pass
    try:
        import psutil
        vm = psutil.virtual_memory()
        return int(vm.total), int(vm.available)
    except Exception:
        return -1, -1


def _memory_info() -> dict:
    info = {}
    total, avail = _memory_bytes()
    if total > 0:
        info["total_mb"] = round(total / 1024 / 1024)
        info["available_mb"] = round(avail / 1024 / 1024)
        info["used_percent"] = round((1 - avail / total) * 100, 1)
    return info


def _cpu_name() -> str:
    """CPU 型号:Windows 注册表 ProcessorNameString,Linux
    /proc/cpuinfo 的 model name,其他平台 platform.processor()。"""
    try:
        if os.name == "nt":
            import winreg
            with winreg.OpenKey(
                    winreg.HKEY_LOCAL_MACHINE,
                    r"HARDWARE\DESCRIPTION\System\CentralProcessor\0") as key:
                name, _ = winreg.QueryValueEx(key, "ProcessorNameString")
            return str(name).strip()
        for line in Path("/proc/cpuinfo").read_text().splitlines():
            if line.lower().startswith("model name") and ":" in line:
                return line.split(":", 1)[1].strip()
    except Exception:
        pass
    return platform.processor() or ""


def _cpu_times() -> tuple[int, int] | None:
    """(空闲, 总计) CPU 时间计数:Windows GetSystemTimes,
    Linux /proc/stat 首行。"""
    try:
        if os.name == "nt":
            import ctypes

            class _FileTime(ctypes.Structure):
                _fields_ = [("dwLowDateTime", ctypes.c_ulong),
                            ("dwHighDateTime", ctypes.c_ulong)]

                def value(self) -> int:
                    return (self.dwHighDateTime << 32) | self.dwLowDateTime

            idle, kernel, user = _FileTime(), _FileTime(), _FileTime()
            ok = ctypes.windll.kernel32.GetSystemTimes(
                ctypes.byref(idle), ctypes.byref(kernel),
                ctypes.byref(user))
            if not ok:
                return None
            idle_v = idle.value()
            return idle_v, kernel.value() + user.value()
        first = Path("/proc/stat").read_text().splitlines()[0]
        parts = [int(x) for x in first.split()[1:]]
        idle = parts[3] + (parts[4] if len(parts) > 4 else 0)
        return idle, sum(parts)
    except Exception:
        return None


def _cpu_usage_percent(sample_seconds: float = 0.3) -> float | None:
    """两次采样间隔算整机 CPU 使用率(同 .NET 的 500ms 采样口径,
    这里用 300ms 折中页面响应)。"""
    first = _cpu_times()
    if first is None:
        return None
    time.sleep(sample_seconds)
    second = _cpu_times()
    if second is None:
        return None
    idle_delta = second[0] - first[0]
    total_delta = second[1] - first[1]
    if total_delta <= 0:
        return None
    usage = (1 - idle_delta / total_delta) * 100
    return round(max(0.0, min(100.0, usage)), 1)


def _system_uptime_seconds() -> int | None:
    try:
        if os.name == "nt":
            import ctypes
            return int(ctypes.windll.kernel32.GetTickCount64() // 1000)
        return int(float(
            Path("/proc/uptime").read_text().split()[0]))
    except Exception:
        return None


def _process_info() -> dict:
    """当前进程指标:PID、工作集/私有内存、启动时间。"""
    info = {"pid": os.getpid(),
            "started_at": time.strftime(
                "%Y-%m-%d %H:%M:%S", time.localtime(_STARTED_AT)),
            "uptime_minutes": round((time.time() - _STARTED_AT) / 60, 1)}
    working_set = private = None
    try:
        if os.name == "nt":
            import ctypes

            class _Counters(ctypes.Structure):
                _fields_ = [
                    ("cb", ctypes.c_ulong),
                    ("PageFaultCount", ctypes.c_ulong),
                    ("PeakWorkingSetSize", ctypes.c_size_t),
                    ("WorkingSetSize", ctypes.c_size_t),
                    ("QuotaPeakPagedPoolUsage", ctypes.c_size_t),
                    ("QuotaPagedPoolUsage", ctypes.c_size_t),
                    ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t),
                    ("QuotaNonPagedPoolUsage", ctypes.c_size_t),
                    ("PagefileUsage", ctypes.c_size_t),
                    ("PeakPagefileUsage", ctypes.c_size_t),
                    ("PrivateUsage", ctypes.c_size_t),
                ]

            counters = _Counters()
            counters.cb = ctypes.sizeof(_Counters)
            handle = ctypes.windll.kernel32.GetCurrentProcess()
            if ctypes.windll.psapi.GetProcessMemoryInfo(
                    handle, ctypes.byref(counters), counters.cb):
                working_set = int(counters.WorkingSetSize)
                private = int(counters.PrivateUsage)
        else:
            status = {}
            for line in Path("/proc/self/status").read_text().splitlines():
                if ":" in line:
                    key, value = line.split(":", 1)
                    status[key.strip()] = value.strip()
            if "VmRSS" in status:
                working_set = int(status["VmRSS"].split()[0]) * 1024
            if "VmSwap" in status and "VmRSS" in status:
                pass
            try:
                import resource
                private = int(resource.getrusage(
                    resource.RUSAGE_SELF).ru_maxrss) * 1024
            except Exception:
                pass
    except Exception:
        pass
    if working_set is None or private is None:
        try:
            import psutil
            proc = psutil.Process()
            mem = proc.memory_info()
            if working_set is None:
                working_set = int(mem.rss)
            if private is None:
                private = int(getattr(mem, "private", mem.rss))
        except Exception:
            pass
    if working_set is not None:
        info["working_set_mb"] = round(working_set / 1024 / 1024, 1)
    if private is not None:
        info["private_mb"] = round(private / 1024 / 1024, 1)
    return info


def _drives_info() -> list[dict]:
    """全部固定磁盘(同 .NET DriveInfo 口径):Windows 枚举盘符,
    其他平台退回根分区 + psutil 分区(若可用)。"""
    drives = []

    def _add(name: str, label: str, path: str) -> None:
        try:
            usage = shutil.disk_usage(path)
        except Exception:
            return
        drives.append({
            "name": name, "label": label,
            "total_gb": round(usage.total / 1e9, 2),
            "free_gb": round(usage.free / 1e9, 2),
            "used_percent": round(usage.used / usage.total * 100, 1)
            if usage.total else None,
        })

    if os.name == "nt":
        import ctypes
        for letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ":
            root = f"{letter}:\\"
            try:
                drive_type = ctypes.windll.kernel32.GetDriveTypeW(root)
            except Exception:
                continue
            if drive_type != 3:  # DRIVE_FIXED
                continue
            label_buf = ctypes.create_unicode_buffer(261)
            try:
                ctypes.windll.kernel32.GetVolumeInformationW(
                    root, label_buf, len(label_buf), None, None, None,
                    None, 0)
                label = label_buf.value
            except Exception:
                label = ""
            _add(root, label, root)
        return drives
    try:
        import psutil
        seen = set()
        for part in psutil.disk_partitions(all=False):
            if part.mountpoint in seen:
                continue
            seen.add(part.mountpoint)
            _add(part.device or part.mountpoint, part.fstype,
                 part.mountpoint)
        if drives:
            return drives
    except Exception:
        pass
    _add("/", "", "/")
    return drives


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
            "cpu_name": _cpu_name(),
            "cpu_usage_percent": _cpu_usage_percent(),
            "system_uptime_seconds": _system_uptime_seconds(),
            "process": _process_info(),
            "drives": _drives_info(),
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

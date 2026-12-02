# -*- coding: utf-8 -*-
"""时区获取:冻结环境(Windows 无系统时区库)缺 tzdata 时的安全兜底。

生产包已随附 tzdata(requirements + spec 的 collect_all),正常路径走
ZoneInfo;万一时区库仍不可用,Asia/Shanghai 退到固定 +08:00——上海自
1991 年起无夏令时,与 ZoneInfo("Asia/Shanghai") 语义等价——避免模块
导入期或定时任务运行时因缺时区库整体崩溃。其它时区名照常抛错,不
静默给错偏移。
"""

from __future__ import annotations

from datetime import timedelta, timezone, tzinfo
from zoneinfo import ZoneInfo, ZoneInfoNotFoundError

_SHANGHAI_FALLBACK = timezone(timedelta(hours=8), "Asia/Shanghai")


def get_tz(name: str) -> tzinfo:
    """按 IANA 名取时区;缺 tzdata 时仅 Asia/Shanghai 走固定偏移兜底。"""
    try:
        return ZoneInfo(name)
    except ZoneInfoNotFoundError:
        if name == "Asia/Shanghai":
            return _SHANGHAI_FALLBACK
        raise

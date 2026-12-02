# -*- coding: utf-8 -*-
"""
五段 cron 表达式(分 时 日 月 周)求下一次触发时刻,纯函数,对应 .NET 版
AiScheduledTaskService.NextOccurrence(NCrontab 口径):

  - 字段支持 *、单值、区间 a-b、步长 */n 与 a-b/n、逗号列表;
  - 周字段 0-7(0 与 7 都是周日);
  - 日与周的组合按标准 cron 的 OR 语义(两者都受限时任一命中即可);
  - 在给定 IANA 时区内求值,返回带时区的 datetime;一年内无触发返回
    None。表达式不合法抛 ValueError(中文说明)。
"""

from __future__ import annotations

from datetime import datetime, timedelta
from zoneinfo import ZoneInfo

from .tz import get_tz

_FIELDS = (
    ("分钟", 0, 59),
    ("小时", 0, 23),
    ("日", 1, 31),
    ("月", 1, 12),
    ("周", 0, 7),
)


def _parse_field(text: str, name: str, low: int, high: int) -> set[int]:
    values: set[int] = set()
    for part in text.split(","):
        part = part.strip()
        if not part:
            raise ValueError(f"cron {name}字段格式不正确")
        step = 1
        if "/" in part:
            base, _, step_text = part.partition("/")
            try:
                step = int(step_text)
            except ValueError:
                raise ValueError(f"cron {name}字段步长不正确")
            if step < 1:
                raise ValueError(f"cron {name}字段步长必须大于 0")
        else:
            base = part
        if base == "*":
            start, end = low, high
        elif "-" in base:
            a, _, b = base.partition("-")
            try:
                start, end = int(a), int(b)
            except ValueError:
                raise ValueError(f"cron {name}字段区间不正确")
        else:
            try:
                start = end = int(base)
            except ValueError:
                raise ValueError(f"cron {name}字段数值不正确")
        if start < low or end > high or start > end:
            raise ValueError(f"cron {name}字段超出范围 {low}-{high}")
        values.update(range(start, end + 1, step))
    return values


def parse_cron(expression: str) -> list[set[int]]:
    parts = (expression or "").split()
    if len(parts) != 5:
        raise ValueError("cron 表达式必须是五段(分 时 日 月 周)")
    parsed = [_parse_field(text, name, low, high)
              for text, (name, low, high) in zip(parts, _FIELDS)]
    # 周字段:7 归一为 0(周日)
    parsed[4] = {0 if v == 7 else v for v in parsed[4]}
    return parsed


def validate_cron(expression: str) -> None:
    parse_cron(expression)


def next_occurrence(expression: str, after: datetime,
                    tz_name: str = "Asia/Shanghai") -> datetime | None:
    """after 之后(不含 after 本身)的下一次触发时刻(带时区)。"""
    fields = parse_cron(expression)
    minutes, hours, doms, months, dows = fields
    dom_restricted = doms != set(range(1, 32))
    dow_restricted = dows != set(range(0, 7))
    tz = get_tz(tz_name)
    candidate = after.astimezone(tz).replace(second=0, microsecond=0)
    candidate += timedelta(minutes=1)
    limit = candidate + timedelta(days=366)
    while candidate <= limit:
        if (candidate.minute in minutes and candidate.hour in hours
                and candidate.month in months):
            dom_hit = candidate.day in doms
            dow_hit = (candidate.weekday() + 1) % 7 in dows  # 周日=0
            if dom_restricted and dow_restricted:
                day_hit = dom_hit or dow_hit
            elif dom_restricted:
                day_hit = dom_hit
            elif dow_restricted:
                day_hit = dow_hit
            else:
                day_hit = True
            if day_hit:
                return candidate
        candidate += timedelta(minutes=1)
    return None


if __name__ == "__main__":
    tz = get_tz("Asia/Shanghai")
    base = datetime(2026, 11, 27, 22, 55, tzinfo=tz)  # 周五
    assert next_occurrence("0 9 * * *", base) == datetime(2026, 11, 28, 9, 0, tzinfo=tz)
    assert next_occurrence("*/15 * * * *", base) == datetime(2026, 11, 27, 23, 0, tzinfo=tz)
    assert next_occurrence("30 8 * * 1", base) == datetime(2026, 11, 30, 8, 30, tzinfo=tz)
    assert next_occurrence("0 0 1 * *", base) == datetime(2026, 12, 1, 0, 0, tzinfo=tz)
    assert next_occurrence("0 12 15 * 5", base) == datetime(2026, 12, 4, 12, 0, tzinfo=tz)
    try:
        parse_cron("61 * * * *")
        raise AssertionError("should raise")
    except ValueError:
        pass
    print("cron self-check ok")

# -*- coding: utf-8 -*-
"""
价格提醒检查(应用服务,直连旧库 PriceAlerts):每轮读启用的提醒,
经网关取现价,触发即禁用(fire-once)+ 记录触发时间与触发价 +
写 warn 日志。终端不可用时静默跳过该条,不刷日志。
宿主以守护线程周期调用 run_loop。
"""

from __future__ import annotations

import time

from ..infrastructure.persistence import ef


def check_once(connect, gateway_factory, log, now_str) -> None:
    conn = connect()
    try:
        rows = conn.execute(
            "SELECT * FROM PriceAlerts WHERE IsActive=1").fetchall()
    finally:
        conn.close()
    for row in rows:
        try:
            bid = gateway_factory(row["Symbol"]).tick()["bid"]
        except Exception:
            continue  # 终端不可用时静默跳过,不刷日志
        direction = "above" if row["Condition"] == "Above" else "below"
        target = float(row["TargetPrice"])
        hit = ((direction == "above" and bid >= target)
               or (direction == "below" and bid <= target))
        if hit:
            conn = connect()
            try:
                conn.execute(
                    "UPDATE PriceAlerts SET IsActive=0, TriggeredUtc=?,"
                    " TriggeredPrice=? WHERE Id=?",
                    (ef.utc_text(), bid, row["Id"]))
                conn.commit()
            finally:
                conn.close()
            log(f"价格提醒触发:{row['Symbol']} "
                f"{'上破' if direction == 'above' else '下破'}"
                f" {target}(现价 {bid}) {row['Note']}", "warn")


def run_loop(connect, gateway_factory, log, now_str,
             interval: float = 20.0) -> None:
    while True:
        try:
            check_once(connect, gateway_factory, log, now_str)
        except Exception:
            pass  # 单轮异常不退出循环
        time.sleep(interval)

# -*- coding: utf-8 -*-
"""
四档阶梯移动止损(与旧背离 bot 的 TrailingStopManager 同一口径,
距离单位为价格;XAUUSD 下 100 点 = $1.00):
  浮盈 >= $1.00 -> 止损移到保本
  浮盈 >= $2.00 -> 止损锁到 +$1.00
  浮盈 >= $3.00 -> 止损锁到 +$2.00
  浮盈 >= $4.00 -> 止损锁到 +$3.00
止损只向前移。引擎与行情源无关:离线模拟和实盘 runner 共用。
"""

from __future__ import annotations

from dataclasses import dataclass, field

TIERS: list[tuple[float, float]] = [
    (1.00, 0.00),
    (2.00, 1.00),
    (3.00, 2.00),
    (4.00, 3.00),
]

INITIAL_SL_DISTANCE = 3.00


@dataclass
class TrailingStop:
    entry: float
    direction: int              # +1 多 / -1 空
    tiers: list[tuple[float, float]] = field(default_factory=lambda: list(TIERS))
    initial_sl_distance: float = INITIAL_SL_DISTANCE

    def __post_init__(self) -> None:
        self.best_price = self.entry
        self.stop_loss = self.entry - self.direction * self.initial_sl_distance

    def desired_stop(self) -> float:
        profit = (self.best_price - self.entry) * self.direction
        sl = self.stop_loss
        for trigger, lock in self.tiers:
            if profit >= trigger:
                candidate = self.entry + self.direction * lock
                if (candidate - sl) * self.direction > 0:
                    sl = candidate
        return sl

    def on_price(self, price: float) -> tuple[bool, float | None]:
        """
        喂入最新可平仓价(多头 bid / 空头 ask)。
        返回 (是否触及止损, 新止损价或 None)。
        """
        if (price - self.best_price) * self.direction > 0:
            self.best_price = price
        new_sl = self.desired_stop()
        changed = new_sl != self.stop_loss
        if changed:
            self.stop_loss = new_sl
        hit = (price - self.stop_loss) * self.direction <= 0
        return hit, (new_sl if changed else None)

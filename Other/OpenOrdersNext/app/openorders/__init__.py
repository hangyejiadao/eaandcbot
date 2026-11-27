# -*- coding: utf-8 -*-
"""openorders —— SuperEa/OpenOrders 的 Python 重写(去掉 EA,直连 MT5 终端)。

模块:
  models     配置模型(兼容旧 {Symbol}Config.json)
  indicators EMA/MACD/RSI/均线
  engine     策略条件判定 + 仓位/止损止盈计算
  trailing   四档阶梯移动止损
  gateway    MetaTrader5 库封装(Windows + 终端)
  simulator  历史 K 线离线模拟
  runner     实盘/前向主循环(默认 dry-run)
"""

__version__ = "0.1.0"

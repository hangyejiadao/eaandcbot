# -*- coding: utf-8 -*-
"""Web 管理端 —— OpenOrders 的 Python 对应物(FastAPI)。

启动:python -m openorders.web.app(默认 http://127.0.0.1:8899)
环境变量:
  OPENORDERS_ADMIN_PASSWORD  管理密码(默认 admin,部署时务必修改)
  (交易接口一直开启,原 OPENORDERS_TRADE_ENABLED 开关已于 2026-12-01 去掉)
  OPENORDERS_DB              SQLite 路径(默认 项目/data/openorders.db)
"""

# OpenOrdersNext —— OpenOrders 全量迁移(Python + Vue)

.NET 版 OpenOrders 的全量迁移:后端 FastAPI、前端 Vue 3,**保留全部已有
功能**,迁移完成后看图替换为 TradeX。迁移方案与进度见 MIGRATION_PLAN.md。
交易双通道与 .NET 版一致:MetaTrader5 库直连 + **EA WebSocket 通道**
(EA 本体继续挂在 MT5 图表上,通信由 Python 复刻)。

## 架构(DDD 分层,对应 .NET 版 Domain/Application/Infrastructure)

| 层 | 目录 | 职责 |
|---|---|---|
| 领域层 | `openorders/domain/` | 纯业务规则,无框架/IO 依赖:策略配置模型(`models`,兼容 `{Symbol}Config.json`)、指标、信号引擎、四档移动止损、EA 协议规则(`ea_protocol`:校验/成帧/命令白名单) |
| 应用层 | `openorders/application/` | 用例编排:MT5 账号服务(切换/对账/闸门)、EA 订单服务、自动交易托管、价格提醒检查、AI 信号与多因子面板 |
| 基础设施层 | `openorders/infrastructure/` | MT5 网关、EA WebSocket 客户端、MCP 客户端、LLM 客户端、持久化(直连旧 .NET 库的 EF 架构,见 `persistence/db.py`/`ef.py`;Python 独有数据存边车库 `persistence/sidecar.py`) |
| 表现层 | `openorders/web/` | FastAPI 宿主:组装服务(组合根)、路由、鉴权、DTO 翻译;前端 `frontend/`(Vue 3 + Element Plus) |
| 入口/工具 | `openorders/runner.py`、`openorders/simulator.py` | 前向运行主循环(默认 dry-run)、离线 K 线模拟 |

依赖方向:表现层 → 应用层 → 领域层;基础设施实现应用层所需通道,
在 web/app.py 的组合根处注入。应用服务不依赖 Web 框架,异常统一为
`application/errors.py` 的 ServiceError(带建议 HTTP 状态码)。

## 环境要求

- 引擎/模拟/Web:Python 3.11+,跨平台,引擎部分只用标准库。
- 实盘 runner 与 Web 交易接口:**Windows + 已登录的 MT5 终端** +
  `pip install MetaTrader5`(该库仅 Windows;一个进程绑定一个终端)。

## 快速开始

```bash
# 自检
python3 tests/test_openorders.py

# 离线模拟
python3 -m openorders.simulator --config examples/XAUUSDConfig.json \
    --csv /path/to/XAUUSD_H4.csv [--trailing]

# Web 管理端
python3 -m venv .venv && .venv/bin/pip install -r requirements.txt
OPENORDERS_ADMIN_PASSWORD=改成你的密码 .venv/bin/python -m openorders.web.app
# http://127.0.0.1:8899(默认密码 admin,仅供本地首测)

# 前向运行(Windows,终端已登录;先 dry-run!)
python -m openorders.runner --config XAUUSDConfig.json --symbol XAUUSD
python -m openorders.runner --config XAUUSDConfig.json --symbol XAUUSD --send --trailing
```

## 安全默认

- runner 不加 `--send` 只打印不下单;Web 交易接口需 `OPENORDERS_TRADE_ENABLED=1`。
- 定时任务只产信号入台账,永不自动下单。
- 本系统持仓以 magic `881000 + 策略Id` 标记,与手动单、其他 EA 隔离。

## 验证状态(2026-11-24)

- 自检 5 项全过;Web 接口本地实测通过(登录/配置/因子面板/信号/回验/统计),
  无终端时 MT5 接口返回明确的 503 说明。
- 真实数据模拟:XAUUSD H4 2010–2026 共 25,365 根,示例 MACD 双向策略
  2,128 笔:固定止盈止损 PF 1.04 / 净 +$342(0.01 手);开四档移动止损
  PF 2.42 / 净 +$2,134。**移动止损为 K 线级近似,数字偏乐观,需 tick 复核;
  示例策略只是演示配置,不是可交易策略。**
- gateway/runner 真实下单路径未实测(需 Windows 终端),上线前先在模拟账户
  dry-run 验证。

部署说明：OpenOrdersNext 与 TradeX 看图引擎已合并为单个 Windows 服务（`OpenOrdersNext.exe`，共享同一 MT5 连接与端口，不再单独部署 `TradeXHub` 服务和 8770/8765 端口）；生产构建经 PyInstaller 打包，服务器无需预装 Python，更新失败自动回滚。

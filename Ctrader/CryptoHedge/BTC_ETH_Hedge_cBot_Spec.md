# BTCUSD / ETHUSD 均值回归对冲 cBot 技术规格

本文档现在作为总入口和模块索引使用。完整规格已拆分到 `docs/spec/` 下，每个模块只负责自己的边界，避免后续实现时把信号、仓位、订单执行和恢复逻辑混在一起。

## 模块导航

| 模块 | 文档 | 主要边界 |
| --- | --- | --- |
| 01 | [总览与模块边界](docs/spec/01-overview-and-boundaries.md) | 定义策略目标、全局假设、模块依赖方向和禁止跨界规则。 |
| 02 | [参数与配置模块](docs/spec/02-configuration.md) | 只负责参数默认值、校验和不可变配置对象。 |
| 03 | [行情数据与信号模块](docs/spec/03-market-data-and-signal.md) | 只负责 K 线对齐、公式计算和 Z-score 快照。 |
| 04 | [状态机与交易规则模块](docs/spec/04-state-machine-and-rules.md) | 只负责从状态与信号生成交易决策，不计算仓位、不下单。 |
| 05 | [仓位、风险与 volume 模块](docs/spec/05-position-sizing-and-risk.md) | 只负责风险预算、对冲比例、符号规格和合法 volume。 |
| 06 | [订单执行与恢复模块](docs/spec/06-order-execution-and-recovery.md) | 只负责批量开平仓、标签、部分失败和保护性恢复。 |
| 07 | [日志、测试与验收模块](docs/spec/07-logging-testing-and-acceptance.md) | 只负责日志字段、测试场景、验收标准和实盘前检查。 |

## 全局模块边界

- 策略主流程只做编排：读取配置、拉取信号、解析状态、请求决策、请求仓位、请求执行、记录结果。
- 信号模块必须是纯计算模块，不读取账户权益、不读取持仓、不提交订单。
- 交易规则模块只生成动作意图，不计算 volume、不访问 cTrader 下单 API。
- 仓位模块只输出合法 volume 和风控校验结果，不判断是否入场或平仓。
- 订单执行模块只执行已批准的订单计划，不重新解释 Z-score 或改变交易方向。
- 日志模块不得产生交易副作用。
- 所有开仓、平仓、修改和取消订单都必须通过批量语义封装，返回可表达部分成功和部分失败的结果。

## 默认参数摘要

| 参数 | 默认值 |
| --- | --- |
| `BtcSymbolName` | `BTCUSD` |
| `EthSymbolName` | `ETHUSD` |
| `SignalTimeFrame` | `Hour` |
| `LookbackBars` | `180` |
| `MinBarsRequired` | `181` |
| `EntryZScore` | `2.0` |
| `ExitZScore` | `0.3` |
| `StopZScore` | `3.0` |
| `RiskPercent` | `0.5` |
| `HedgeBeta` | `1.25` |
| `MaxHoldingBars` | `240` |
| `TradeLabel` | `BTC_ETH_Z_HEDGE` |

## 实现顺序建议

1. 先实现参数配置与校验模块。
2. 再实现行情对齐和 Z-score 计算模块，并用离线数据测试公式。
3. 接着实现状态解析和交易规则模块，确保不触碰真实订单。
4. 然后实现仓位与 volume 转换模块，独立验证符号规格。
5. 最后接入批量订单执行、保护性恢复、日志和验收测试。

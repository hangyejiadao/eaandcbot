# 07. 日志、测试与验收模块

## 模块职责

日志、测试与验收模块负责定义结构化日志字段、测试场景和实盘前检查标准。该模块不参与交易决策，不得产生订单副作用。

## 日志边界

| 项目 | 说明 |
| --- | --- |
| 拥有 | 日志字段、错误原因、验收记录。 |
| 输入 | 配置、信号快照、状态快照、交易决策、仓位结果、批量执行结果。 |
| 输出 | 可读、可检索、可还原交易过程的日志。 |
| 不拥有 | 信号计算、状态判断、仓位计算、订单执行。 |
| 失败行为 | 日志失败不得导致重复下单；交易错误必须优先保留。 |

## 必须记录的日志字段

每次策略检查至少记录：

| 字段 | 说明 |
| --- | --- |
| `timestampUtc` | 当前检查时间，UTC。 |
| `btcSymbol` | BTC 品种名。 |
| `ethSymbol` | ETH 品种名。 |
| `state` | 当前状态机状态。 |
| `ratio` | ETH/BTC 原始比率。 |
| `logRatio` | `ln(ratio)`。 |
| `zScore` | 当前 Z-score。 |
| `mean` | 滚动均值。 |
| `std` | 滚动标准差。 |
| `action` | `None`、`OpenPair`、`ClosePair`、`StopPair`、`ProtectiveClose`。 |
| `reason` | 触发动作或跳过交易的原因。 |
| `pairId` | 当前配对交易标识。 |
| `ethVolume` | ETH 下单或持仓 volume。 |
| `btcVolume` | BTC 下单或持仓 volume。 |
| `batchResult` | 批量执行结果，包含部分成功和部分失败。 |

## 标准跳过原因

建议统一使用以下原因码：

```text
InsufficientBars
InvalidPrice
InvalidStd
TimestampMismatch
SpreadTooWide
MarketClosed
MarginInsufficient
InvalidVolume
BrokenPair
ExistingPendingOrder
NoSignal
TimeExit
ExitZScoreReached
StopZScoreReached
PartialExecutionFailure
ProtectiveCloseRequired
```

## 单元测试与回测场景

| 场景 | 输入条件 | 预期结果 |
| --- | --- | --- |
| 数据不足 | K 线数量少于 `MinBarsRequired` | 不交易，记录 `InsufficientBars`。 |
| 价格无效 | BTC 或 ETH 收盘价小于等于 `0` | 不交易，记录 `InvalidPrice`。 |
| 标准差无效 | `std <= 0` 或非数值 | 不交易，记录 `InvalidStd`。 |
| 时间不齐 | BTC/ETH K 线时间戳无法对齐 | 不交易，记录 `TimestampMismatch`。 |
| ETH 偏弱入场 | `Flat` 且 `Z <= -2.0` | 生成 Buy ETH + Sell BTC 批量开仓请求。 |
| ETH 偏强入场 | `Flat` 且 `Z >= 2.0` | 生成 Sell ETH + Buy BTC 批量开仓请求。 |
| 均值回归平仓 | 持仓中且 `abs(Z) <= 0.3` | 批量关闭两腿。 |
| 统计止损 | `LongEthShortBtc` 且 `Z <= -3.0` | 批量止损平仓。 |
| 统计止损 | `ShortEthLongBtc` 且 `Z >= 3.0` | 批量止损平仓。 |
| 时间止损 | 持仓 K 线数达到 `MaxHoldingBars` | 批量平仓，记录 `TimeExit`。 |
| 点差超限 | 任一品种点差超过 `MaxSpreadPercent` | 不新开仓；若已有仓位，仍允许风险性平仓。 |
| 市场关闭 | 任一品种不可交易 | 不新开仓，记录 `MarketClosed`。 |
| volume 不合法 | volume 小于最小值或无法对齐步进 | 不生成订单计划，记录 `InvalidVolume`。 |
| 部分开仓失败 | 一腿成功、一腿失败 | 返回部分失败结果，并触发保护性平仓。 |
| cBot 重启 | 已存在完整同标签双腿仓位 | 恢复正确状态，不重复开仓。 |
| 残缺仓位 | 只存在同标签单腿仓位 | 进入保护模式，不开新仓。 |

## 验收标准

- 回测和实盘使用同一套信号公式。
- 每根已收盘 H1 K 线最多触发一次策略动作。
- 同一时间只存在一组由本策略管理的配对仓位。
- 所有订单都有可追踪的 `TradeLabel` 和 `pairId`。
- 所有多订单操作通过批量 helper 执行。
- 部分成功和部分失败必须能从 `PairBatchResult` 中恢复。
- cBot 重启后能从真实仓位恢复状态。
- 任何跳过交易、异常、部分失败都必须有可读日志。

## 实盘前检查清单

- 确认券商实际 BTC 和 ETH 符号名称，并通过参数配置。
- 确认两个品种的交易时间、最小 volume、最大 volume、volume step 和保证金规则。
- 在模拟盘完成完整开仓、均值回归平仓、统计止损和保护性平仓测试。
- 回测覆盖趋势行情、震荡行情和加密货币快速波动行情。
- 检查日志是否足以还原每次信号、仓位和订单执行结果。
- 确认 cBot 重启后不会重复开仓。

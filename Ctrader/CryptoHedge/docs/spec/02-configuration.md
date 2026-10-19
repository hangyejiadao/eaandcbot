# 02. 参数与配置模块

## 模块职责

参数与配置模块负责把 cBot 参数转换成一个已校验、不可变的 `StrategyConfig`。其他模块只能读取 `StrategyConfig`，不得自行读取原始参数或重复定义默认值。

## 边界

| 项目 | 说明 |
| --- | --- |
| 拥有 | 参数默认值、参数校验、配置对象创建。 |
| 输入 | cTrader cBot 参数面板中的用户配置。 |
| 输出 | `StrategyConfig` 或明确的配置错误。 |
| 不拥有 | 行情读取、信号计算、状态解析、仓位计算、订单执行。 |
| 失败行为 | 参数无效时禁止启动策略主循环，并记录配置错误。 |

## 参数表

| 参数 | 类型 | 默认值 | 说明 |
| --- | --- | --- | --- |
| `BtcSymbolName` | `string` | `BTCUSD` | BTC 对美元品种名，允许按券商实际符号修改。 |
| `EthSymbolName` | `string` | `ETHUSD` | ETH 对美元品种名，允许按券商实际符号修改。 |
| `SignalTimeFrame` | `TimeFrame` | `Hour` | 信号计算周期。 |
| `LookbackBars` | `int` | `180` | 计算均值和标准差的已收盘 K 线数量。 |
| `MinBarsRequired` | `int` | `181` | 允许计算信号的最少 K 线数量。 |
| `EntryZScore` | `double` | `2.0` | 入场阈值。 |
| `ExitZScore` | `double` | `0.3` | 均值回归平仓阈值。 |
| `StopZScore` | `double` | `3.0` | 统计止损阈值。 |
| `RiskPercent` | `double` | `0.5` | 单组配对最大风险占账户权益百分比。 |
| `HedgeBeta` | `double` | `1.25` | BTC 名义金额相对 ETH 名义金额的对冲系数。 |
| `MaxHoldingBars` | `int` | `240` | 最大持仓 H1 K 线数量。 |
| `MaxSpreadPercent` | `double` | 实现方配置 | 单个品种允许的最大点差百分比。 |
| `TradeLabel` | `string` | `BTC_ETH_Z_HEDGE` | cBot 识别仓位和订单的统一标签前缀。 |

## 参数校验

启动策略主循环前必须完成以下校验：

```text
BtcSymbolName not empty
EthSymbolName not empty
BtcSymbolName != EthSymbolName
LookbackBars >= 30
MinBarsRequired >= LookbackBars + 1
EntryZScore > ExitZScore > 0
StopZScore > EntryZScore
RiskPercent > 0 and RiskPercent <= 2.0
HedgeBeta > 0
MaxHoldingBars > 0
TradeLabel not empty
```

## 配置对象边界

`StrategyConfig` 应作为只读对象传入其他模块：

```text
StrategyConfig
  BtcSymbolName
  EthSymbolName
  SignalTimeFrame
  LookbackBars
  MinBarsRequired
  EntryZScore
  ExitZScore
  StopZScore
  RiskPercent
  HedgeBeta
  MaxHoldingBars
  MaxSpreadPercent
  TradeLabel
```

约束：

- 其他模块不得修改 `StrategyConfig`。
- 默认值只允许在配置模块中定义。
- 后续新增参数必须先进入配置模块，再被其他模块消费。
- 参数校验错误必须带有参数名、当前值和失败原因。

## 与其他模块的契约

- 向行情模块提供品种名、周期和最小 K 线数量。
- 向信号模块提供 `LookbackBars`。
- 向交易规则模块提供入场、出场、止损和最大持仓阈值。
- 向仓位模块提供 `RiskPercent` 和 `HedgeBeta`。
- 向订单模块和状态模块提供 `TradeLabel`。

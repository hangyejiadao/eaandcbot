# 03. 行情数据与信号模块

## 模块职责

行情数据与信号模块负责获取 BTC/ETH 已收盘 K 线、按时间戳对齐数据，并计算 ETH/BTC 比率的 Z-score。该模块必须保持纯信号职责，不读取账户权益、不读取真实持仓、不提交订单。

## 边界

| 项目 | `MarketDataProvider` | `SignalCalculator` |
| --- | --- | --- |
| 拥有 | K 线读取、时间对齐、价格有效性初筛。 | ratio、log ratio、mean、std、Z-score 计算。 |
| 输入 | `StrategyConfig`、cTrader Bars。 | 已对齐的 BTC/ETH 已收盘 K 线序列。 |
| 输出 | `AlignedMarketSeries`。 | `SignalSnapshot`。 |
| 不拥有 | 状态判断、仓位计算、订单执行。 | 交易方向、风控、订单执行。 |
| 失败行为 | 返回缺失数据、时间不齐或价格无效原因。 | 返回标准差无效或样本不足原因。 |

## 数据要求

- 只使用已收盘 K 线。
- 默认周期为 `H1`。
- BTC 和 ETH 的 K 线必须按开盘时间对齐。
- 同一时间戳下任一品种缺失 K 线时，本轮跳过。
- 禁止用不同时间戳的最近价格拼接信号。
- 至少需要 `MinBarsRequired` 根完整数据。

## 核心公式

使用两个品种同一根已收盘 K 线的收盘价计算 ETH/BTC 相对比率：

```text
ratio[t] = ETHUSD_Close[t] / BTCUSD_Close[t]
x[t] = ln(ratio[t])
```

默认使用最近 `LookbackBars = 180` 根已收盘 K 线的 `x` 序列计算均值和标准差：

```text
mean[t] = average(x[t - LookbackBars + 1], ..., x[t])
std[t] = standardDeviation(x[t - LookbackBars + 1], ..., x[t])
Z[t] = (x[t] - mean[t]) / std[t]
```

## 无效数据处理

本轮不生成可交易信号，并返回失败原因：

- BTC 或 ETH 收盘价小于或等于 `0`。
- 样本数量小于 `MinBarsRequired`。
- `std <= 0`。
- `std`、`mean`、`Z` 为非数值。
- BTC/ETH K 线时间戳无法对齐。

## `SignalSnapshot` 输出

信号模块输出对象至少包含：

```text
SignalSnapshot
  TimestampUtc
  BtcClose
  EthClose
  Ratio
  LogRatio
  Mean
  StandardDeviation
  ZScore
  LookbackBars
```

约束：

- `TimestampUtc` 必须对应已收盘 K 线时间。
- `ZScore` 只表示偏离程度，不表示交易动作。
- 信号模块不得根据 `ZScore` 生成 Buy/Sell。

## 与下游模块的契约

- 状态机与交易规则模块只消费 `SignalSnapshot`，不得重新计算公式。
- 日志模块可直接记录 `SignalSnapshot` 的字段。
- 回测和实盘必须调用同一套信号计算逻辑。

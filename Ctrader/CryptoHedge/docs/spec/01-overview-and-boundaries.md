# 01. 总览与模块边界

## 策略目标

本策略为 cTrader C# cBot 的 BTCUSD / ETHUSD 配对对冲策略。核心逻辑是使用 ETH/BTC 比率的 Z-score 做均值回归：

- ETH 相对 BTC 显著偏弱时：Buy ETHUSD + Sell BTCUSD。
- ETH 相对 BTC 显著偏强时：Sell ETHUSD + Buy BTCUSD。
- 比率回归到均值附近时：批量关闭两腿。

本文档只描述公式、参数、边界和实现规则，不包含账户净值、当前价格或具体手数示例。实际运行前必须完成回测、模拟盘验证和券商合约规格确认。

## 适用范围

- 目标平台：cTrader cBot。
- 目标语言：C#。
- 默认品种名：`BTCUSD` 和 `ETHUSD`。
- 品种名必须可通过参数替换，以适配不同券商。
- 策略类型：ETH/BTC 比率统计套利、均值回归、双腿对冲。
- 信号周期：`H1`。
- 信号数据：只使用已收盘 K 线。
- 同一时间只允许存在一组由本策略管理的 BTC/ETH 配对仓位。

## 模块依赖方向

依赖方向必须保持单向：

```text
Configuration
  -> MarketData + Signal
  -> StateResolver + TradeRuleEngine
  -> PositionSizing + Risk
  -> OrderExecution + Recovery
  -> Logging + Acceptance
```

允许策略主流程编排所有模块，但普通业务模块不得反向调用上游模块。例如，订单执行模块不得调用信号计算模块，信号计算模块不得读取账户仓位。

## 全局边界规则

| 模块 | 拥有职责 | 禁止职责 |
| --- | --- | --- |
| `StrategyOrchestrator` | 编排每根已收盘 K 线的执行顺序。 | 不写公式、不计算 volume、不直接下单。 |
| `StrategyConfig` | 参数默认值、校验、不可变配置。 | 不读取行情、不读取持仓、不下单。 |
| `MarketDataProvider` | 获取和对齐 BTC/ETH K 线。 | 不解释信号、不判断交易方向。 |
| `SignalCalculator` | 计算 ratio、log ratio、mean、std、Z-score。 | 不读取账户权益、不访问订单。 |
| `PairStateResolver` | 从真实持仓恢复策略状态。 | 不开仓、不平仓、不计算信号。 |
| `TradeRuleEngine` | 把状态和信号转换成交易决策。 | 不计算 volume、不执行订单。 |
| `PositionSizer` | 计算风险预算、名义比例和合法 volume。 | 不判断入场、不提交订单。 |
| `PairOrderExecutor` | 执行批量开仓、批量平仓和保护性平仓。 | 不改变策略信号、不改变仓位公式。 |
| `StrategyLogger` | 输出结构化日志。 | 不产生交易副作用。 |

## 公共领域对象

实现时建议使用以下领域对象在模块之间传递数据：

| 对象 | 用途 |
| --- | --- |
| `StrategyConfig` | 已校验的策略参数。 |
| `SignalSnapshot` | 当前已收盘 K 线的 ratio、log ratio、mean、std、Z-score。 |
| `PairStateSnapshot` | 当前真实仓位恢复出的策略状态和 pair id。 |
| `TradeDecision` | 交易规则模块输出的动作意图。 |
| `PairSizingResult` | 仓位模块输出的合法 BTC/ETH volume。 |
| `PairOrderPlan` | 等待执行的双腿订单计划。 |
| `PairBatchResult` | 批量执行结果，支持部分成功和部分失败。 |
| `StrategyLogEvent` | 每次检查和执行的结构化日志。 |

## 全局异常原则

- 任一模块发现输入无效时，返回明确失败原因，不静默吞掉错误。
- 只有订单执行与恢复模块允许产生交易副作用。
- 已有仓位的风险性平仓优先级高于点差过滤。
- 新开仓必须满足所有保护条件。
- cBot 重启后必须用真实持仓恢复状态，不能只依赖内存。

## C# 代码规范边界

- 新增或修改的 C# 类、接口、枚举、方法、构造函数、属性、事件和字段都必须写 XML documentation comments。
- 交易值注释必须说明价格单位、volume 单位、风险参数含义、止损语义、UTC 时间和部分失败处理。
- 多订单开仓、平仓、修改、取消都必须通过批量 helper 集中处理。

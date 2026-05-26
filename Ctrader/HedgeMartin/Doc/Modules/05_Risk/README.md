# 风控模块

## 职责

风控模块负责决定当前是否允许开仓、加仓、对冲和平仓。它不产生交易方向，只提供风险许可和强制保护。

## 输入依赖

- Symbol：点差、PipSize、交易量限制。
- Account：余额、净值、保证金比例。
- PositionStatsManager：当前订单数、总手数、浮盈浮亏、净敞口。
- StrategyStateManager：当前策略状态。

## 关键参数

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| MaxSpreadPips | 35 | 最大允许点差 |
| MaxTotalLots | 0.20 | 基础仓位容量池，不是额外对冲后的最终总仓上限 |
| ReserveLotsForHedge | 0.10 | 从基础容量池中预留给锁仓保护的手数 |
| MaxTradingLots | 0.10 | 普通开仓和加仓最大可用手数，通常等于 MaxTotalLots - ReserveLotsForHedge |
| MaxHedgeLots | 0.20 | 额外允许的最大对冲手数 |
| MaxOrders | 12 | 最大订单数 |
| MaxFloatingLossMoney | 150 | 最大浮亏 |
| DailyLossLimit | 200 | 日内最大亏损 |
| MinMarginLevel | 300 | 最低保证金比例 |
| TradeStartHour | 1 | 允许交易开始小时 |
| TradeEndHour | 23 | 允许交易结束小时 |

后续计划：

| 参数 | 当前口径 |
| --- | --- |
| DisableNewsTrading | 当前未实现独立新闻过滤；可后续接入财经日历后加入 |

## 开仓许可

允许开仓需要满足：

- 当前点差 <= MaxSpreadPips。
- 当前没有达到 DailyLossLimit。
- 保证金比例安全。
- 当前状态为 Idle。
- 当前时间在允许交易时段。
- 当前不是重大新闻禁开时间。此项当前属于后续计划。

## 加仓许可

允许加仓需要满足：

- 当前点差 <= MaxSpreadPips。
- 总订单数 < MaxOrders。
- 普通交易总手数 < MaxTradingLots。
- 浮亏未达到 MaxFloatingLossMoney 的 80%。
- 状态不是 HedgeActive、HedgePending、Closing、Stopped。

## 对冲许可

允许对冲需要满足：

- 总订单数 < MaxOrders。
- 总手数在最终容量 `MaxTotalLots + MaxHedgeLots` 内仍有空间。
- 当前存在净敞口。
- 没有在同一根 K 线重复对冲。
- 对冲手数不超过 MaxHedgeLots。
- 即使普通交易总手数达到 MaxTradingLots，仍允许在 MaxHedgeLots 内执行锁仓对冲。

## 强制保护

以下情况应禁止新交易，并交给平仓模块处理：

- 浮亏 >= MaxFloatingLossMoney。
- 保证金比例 < MinMarginLevel。
- 当日亏损 >= DailyLossLimit。
- 交易商点差异常扩大。
- Symbol 停止报价或报价异常。

## 执行流程

```text
1. 计算当前点差 pips。
2. 读取账户净值、保证金比例。
3. 读取仓位统计。
4. 返回 CanOpen、CanAdd、CanHedge。
5. 如果触发硬风控，设置 ShouldStopTrading。
```

## 类设计建议

```csharp
public sealed class RiskManager
{
    public RiskState Evaluate(Robot robot, StrategyConfig config, PositionStats stats, StrategyStateManager state);

    // 当前 CanOpen、CanAdd、CanHedge 是 RiskState 上的结果字段。
}
```

## 注意事项

- 风控模块必须被所有交易模块调用。
- 风控拒绝交易时应打印拒绝原因。
- 重大新闻过滤可以第二阶段再实现。
- 普通开仓和加仓必须给锁仓预留 ReserveLotsForHedge，不能把基础容量池 MaxTotalLots 全部用完。
- 对冲单不受 `MaxTradingLots` 限制，但必须同时满足 `MaxHedgeLots` 和 `MaxTotalLots + MaxHedgeLots` 的最终容量限制。

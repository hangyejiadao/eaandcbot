# 平仓模块

## 职责

平仓模块负责所有退出动作，包括整体盈利平仓、单侧减仓、配对平仓和风控强平。

## 输入依赖

- PositionStatsManager：读取组合净利润、组合等效 pips、最大盈利单、最大亏损单。
- RiskManager：判断是否触发硬止损或保证金保护。
- StrategyStateManager：判断当前是否处于 HedgeActive、Recovery、Closing。

## 关键参数

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| TargetProfitMoney | 20 | 组合目标盈利 |
| TargetProfitPips | 300 | 组合等效盈利 pips |
| PartialCloseProfitMoney | 5 | 单笔减仓盈利 |
| MinPairCloseProfitMoney | 1 | 配对平仓最小净利润 |
| MaxFloatingLossMoney | 150 | 最大浮亏 |
| DailyLossLimit | 200 | 日内最大亏损，来自 RiskManager |
| MinMarginLevel | 300 | 最低保证金比例 |

## 整体盈利平仓

满足任一条件时关闭同 Label、同 Symbol 的全部仓位：

- 组合净利润 >= TargetProfitMoney。
- 组合等效盈利 pips >= TargetProfitPips。
- 对冲状态下组合净利润恢复为正，并覆盖手续费和滑点缓冲。
- 达到日内目标收益后需要停止交易。

组合等效 pips：

```text
净多：equivalentPips = (Bid - netBreakEvenPrice) / PipSize
净空：equivalentPips = (netBreakEvenPrice - Ask) / PipSize
净敞口为 0：不使用 pips，使用账户货币净利润
```

## 单侧减仓

适用于订单较多但整体未达到全平目标时：

- 优先关闭盈利超过 PartialCloseProfitMoney 的订单。
- 优先关闭小手数订单，降低订单数量。
- 可保留首仓或成本最优订单。
- 每次减仓后重新计算仓位统计。

## 配对平仓

适用于 HedgeActive 或 Recovery 状态：

```text
pairProfit = bestProfitPosition.NetProfit + worstLossPosition.NetProfit
```

满足以下条件则配对平仓：

- 两个订单方向相反。
- pairProfit >= MinPairCloseProfitMoney。
- 平仓后不会让净敞口超过风险限制。

## 风控强平

满足以下条件必须处理：

- 浮亏超过 MaxFloatingLossMoney。
- 保证金比例低于 MinMarginLevel。
- 当日亏损达到 DailyLossLimit。
- 交易环境异常且风险继续扩大。

强平优先级：

```text
1. 尝试配对平仓。
2. 关闭盈利对冲单落袋。
3. 减掉最大手数订单。
4. 达到硬止损时关闭全部策略订单。
```

## 执行流程

```text
1. 读取仓位统计。
2. 如果无持仓，返回。
3. 先检查硬风控。
4. 检查整体盈利平仓。
5. 检查配对平仓。
6. 检查单侧减仓。
7. 通过 ClosePositionAsync 提交平仓，并聚合每笔回调结果。
8. 下一次统计无持仓时，状态管理模块同步回 Idle。
```

## 类设计建议

```csharp
public sealed class ClosePositionStrategy
{
    public bool Execute(Robot robot, StrategyConfig config, PositionStats stats, StrategyStateManager state);
}
```

## 注意事项

- ClosePositionAsync 回调后必须检查 TradeResult.IsSuccessful。
- 异步平仓不能默认成功。
- 不要在同一个 Tick 内重复提交同一批平仓。
- 所有平仓必须过滤 Label 和 SymbolName。

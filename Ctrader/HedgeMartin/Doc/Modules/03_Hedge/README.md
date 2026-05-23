# 对冲模块

## 职责

对冲模块负责在单边风险扩大时建立反向仓位，降低净敞口。对冲不是为了无限锁仓，而是为了把账户风险从失控状态拉回可管理状态。

## 输入依赖

- PositionStatsManager：读取 buyLots、sellLots、netLots、组合浮亏、最大亏损单。
- RiskManager：判断是否达到对冲触发区间。
- StrategyStateManager：判断是否已处于 HedgeActive。
- ClosePositionStrategy：对冲后需要配对平仓和回收亏损单。

## 关键参数

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| HedgeTriggerLossPips | 500 | 净敞口亏损达到该值时启动对冲 |
| MaxFloatingLossMoney | 150 | 最大浮亏 |
| HedgeRatio | 0.6 | 对冲比例 |
| MinHedgeProfitMoney | 5 | 对冲单单独止盈金额 |
| MaxTotalLots | 0.20 | 最大总手数 |
| MaxOrders | 12 | 最大订单数 |

## 对冲触发条件

满足任一条件可进入对冲：

- 组合等效亏损超过 HedgeTriggerLossPips。
- 账户货币浮亏超过 MaxFloatingLossMoney 的 70%。
- 最大亏损单亏损超过单笔风险阈值。
- 加仓层数达到 MaxAddLayers 后，价格继续不利移动 AddStepPips。
- 高周期趋势明确反向。

## 对冲方向

```text
netLots = buyLots - sellLots
```

- netLots > 0：当前净多，开 Sell 对冲。
- netLots < 0：当前净空，开 Buy 对冲。
- netLots = 0：已经完全锁仓，不新增对冲。

## 对冲手数

```text
hedgeLots = abs(netLots) * HedgeRatio
hedgeLots = min(hedgeLots, MaxTotalLots - currentTotalLots)
```

建议 HedgeRatio 使用 0.5 到 0.8。默认不建议 1.0 完全锁死，因为完全锁仓后解锁困难，还会持续消耗点差和隔夜费。

## 对冲后管理

进入 HedgeActive 状态后：

- 暂停逆势补仓。
- 允许盈利对冲单单独落袋。
- 允许盈利单和最大亏损单配对平仓。
- 若组合净利润恢复到正值，交给平仓模块整体退出。
- 若高周期趋势反转确认，可逐步关闭原亏损方向订单。

## 盈利单处理最大亏损单

配对逻辑：

```text
1. 找出盈利最大的订单。
2. 找出亏损最大的反向订单。
3. 判断两单净利润相加是否 >= MinPairCloseProfitMoney。
4. 满足条件则同时平掉。
5. 平仓后重新计算仓位统计。
```

## 执行流程

```text
1. 读取仓位统计。
2. 如果无持仓，不执行。
3. 如果净敞口为 0，不新增对冲。
4. 判断是否达到对冲触发条件。
5. 计算对冲方向和手数。
6. 检查 MaxTotalLots 和 MaxOrders。
7. ExecuteMarketOrder 建立反向仓位。
8. 设置状态为 HedgeActive。
9. 交给平仓模块做回收和配对平仓。
```

## 类设计建议

```csharp
public sealed class HedgeStrategy
{
    public HedgeDecision Evaluate(Robot robot, PositionStats stats, StrategyState state);

    public TradeResult Execute(Robot robot, HedgeDecision decision);
}
```

## 注意事项

- 对冲不是加仓，不能因为亏损扩大而不断反向开仓。
- 对冲后必须禁止逆势补仓。
- 每次对冲后必须重新计算净敞口。
- 对冲订单也必须使用同一个 Label，或者使用可识别的子标签。

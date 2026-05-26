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
| HedgeTriggerLossMoney | 100 | 组合浮亏达到该金额后启动锁仓 |
| HedgeTriggerLossPercent | 5 | 组合浮亏达到净值百分比后启动锁仓 |
| HedgeTriggerMode | MoneyOrPercent | 触发模式：Money、Percent、MoneyOrPercent、MoneyAndPercent |
| HedgeLossPercentBase | Balance | 亏损百分比基准：Balance、Equity、StartEquity |
| HedgeCooldownBars | 3 | 两次对冲之间的最小 K 线间隔 |
| MaxFloatingLossMoney | 150 | 最大浮亏 |
| PartialHedgeRatio | 0.6 | 部分对冲比例 |
| HedgeLockRatio | 1.0 | 完全锁仓比例，按净敞口 100% 对冲 |
| UseFullLockHedge | true | 达到亏损阈值时是否完全锁仓 |
| ReserveLotsForHedge | 0.10 | 从基础容量池中预留给锁仓保护的手数空间 |
| MaxHedgeLots | 0.20 | 额外允许的最大对冲手数 |
| MinHedgeProfitMoney | 5 | 对冲单单独止盈金额 |
| MaxTotalLots | 0.20 | 基础仓位容量池，不是额外对冲后的最终总仓上限 |
| MaxOrders | 12 | 最大订单数 |

## 对冲触发条件

满足任一条件可进入对冲：

- 组合等效亏损超过 HedgeTriggerLossPips。
- 组合浮亏金额超过 HedgeTriggerLossMoney。
- 组合浮亏百分比超过 HedgeTriggerLossPercent。
- 账户货币浮亏超过 MaxFloatingLossMoney 的 70%。
- 最大亏损单亏损超过单笔风险阈值。
- 加仓层数达到 MaxAddLayers 后，价格继续不利移动 AddStepPips。
- 高周期趋势明确反向。

浮亏百分比计算：

```text
floatingLossMoney = abs(min(stats.NetProfit, 0))

Balance:
lossPercent = floatingLossMoney / Account.Balance * 100

Equity:
lossPercent = floatingLossMoney / Account.Equity * 100

StartEquity:
lossPercent = floatingLossMoney / state.StartEquity * 100
```

推荐默认使用 `Balance` 或 `StartEquity` 作为百分比基准，避免浮亏扩大时当前 Equity 下降导致触发过于敏感。

## 对冲方向

```text
netLots = buyLots - sellLots
```

- netLots > 0：当前净多，开 Sell 对冲。
- netLots < 0：当前净空，开 Buy 对冲。
- netLots = 0：已经完全锁仓，不新增对冲。

## 对冲手数

```text
if UseFullLockHedge:
    hedgeLots = abs(netLots) * HedgeLockRatio
else:
    hedgeLots = abs(netLots) * PartialHedgeRatio

hedgeLots = min(hedgeLots, MaxHedgeLots)
hedgeLots = min(hedgeLots, MaxTotalLots + MaxHedgeLots - currentTotalLots)
```

亏损金额或亏损百分比触发时，可以使用 `UseFullLockHedge = true` 做完全锁仓。普通风险扩大触发时，建议 PartialHedgeRatio 使用 0.5 到 0.8，避免完全锁死后解锁困难。

### 容量模型

当前实现把仓位容量拆成两层：

```text
基础容量池：MaxTotalLots
普通交易容量：MaxTradingLots <= MaxTotalLots - ReserveLotsForHedge
额外对冲容量：MaxHedgeLots
最终总仓位容量：MaxTotalLots + MaxHedgeLots
```

所以 `MaxTotalLots` 不表示“包含对冲单后的最终绝对总仓位上限”。锁仓单不能简单使用 `MaxTotalLots - currentTotalLots` 限制，否则在普通仓位已经接近基础容量池时会无法开出保护性对冲。

当前实现会先限制 `hedgeLots <= MaxHedgeLots`，再限制整体容量：

```text
hedgeLots <= MaxTotalLots + MaxHedgeLots - currentTotalLots
```

同时建议风控模块提前预留 `ReserveLotsForHedge`：

```text
普通开仓和加仓最多只能使用：
MaxTradingLots = MaxTotalLots - ReserveLotsForHedge

对冲锁仓最多只能使用：
MaxHedgeLots
```

如果没有剩余普通交易手数，应禁止继续加仓，但仍允许在 `MaxHedgeLots` 和最终总仓位容量内开锁仓单。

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
4. 检查 HedgeCooldownBars，避免短时间重复提交对冲。
5. 判断是否达到对冲触发条件。
6. 计算对冲方向和手数。
7. 检查 MaxOrders、MaxHedgeLots 和 `MaxTotalLots + MaxHedgeLots` 总容量。
8. 主流程先记录 HedgePending 和 HedgeRequestedLots。
9. ExecuteMarketOrderAsync 建立反向仓位。
10. 异步回调成功后设置状态为 HedgeActive。
11. 交给平仓模块做回收和配对平仓。
```

## 类设计建议

```csharp
public sealed class HedgeStrategy
{
    public HedgeDecision Evaluate(Robot robot, StrategyConfig config, PositionStats stats, StrategyStateManager state);

    public bool Execute(Robot robot, StrategyConfig config, HedgeDecision decision, StrategyStateManager state);
}
```

## 注意事项

- 对冲不是加仓，不能因为亏损扩大而不断反向开仓。
- 对冲后必须禁止逆势补仓。
- 每次对冲后必须重新计算净敞口。
- 对冲订单也必须使用同一个 Label，或者使用可识别的子标签。

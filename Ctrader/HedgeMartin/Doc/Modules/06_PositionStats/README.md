# 仓位统计模块

## 职责

仓位统计模块负责把当前策略持仓转换为统一的数据结构，供开仓、加仓、对冲、平仓和风控模块使用。

## 输入依赖

- Robot.Positions。
- Label。
- SymbolName。
- Symbol.PipSize。
- Symbol.VolumeInUnitsToQuantity。

## 输出字段

| 字段 | 说明 |
| --- | --- |
| OrderCount | 当前策略订单数 |
| BuyVolumeInUnits | 多单总交易量 |
| SellVolumeInUnits | 空单总交易量 |
| BuyLots | 多单总手数 |
| SellLots | 空单总手数 |
| TotalLots | 多空合计手数 |
| NetLots | 净敞口手数 |
| NetTradeType | 净方向 |
| NetDirection | 净方向，映射为 Bullish、Bearish 或 None |
| BuyAveragePrice | 多单加权均价 |
| SellAveragePrice | 空单加权均价 |
| NetBreakEvenPrice | 净敞口盈亏平衡价 |
| NetProfit | 总净利润 |
| EquivalentProfitPips | 组合等效 pips |
| BestProfitPosition | 当前盈利最大订单 |
| WorstLossPosition | 当前亏损最大订单 |

## 统计规则

所有订单查询必须过滤：

```text
position.Label == Label
position.SymbolName == SymbolName
```

多单均价：

```text
buyAveragePrice = sum(buy.EntryPrice * buy.VolumeInUnits) / buyVolumeInUnits
```

空单均价：

```text
sellAveragePrice = sum(sell.EntryPrice * sell.VolumeInUnits) / sellVolumeInUnits
```

净敞口：

```text
netVolume = buyVolumeInUnits - sellVolumeInUnits
```

净盈亏平衡价：

```text
netBreakEvenPrice = (buyCostAmount - sellCostAmount) / netVolume
```

组合等效 pips：

```text
净多：(Bid - netBreakEvenPrice) / PipSize
净空：(netBreakEvenPrice - Ask) / PipSize
净敞口为 0：返回 null
```

## 执行流程

```text
1. 过滤当前策略订单。
2. 分离 Buy 和 Sell。
3. 计算多空总量和总手数。
4. 计算多空均价。
5. 计算净敞口和净方向。
6. 计算组合盈亏平衡价。
7. 计算组合净利润和等效 pips。
8. 找出最大盈利单和最大亏损单。
9. 返回 PositionStats。
```

## 类设计建议

```csharp
public sealed class PositionStatsManager
{
    public PositionStats Calculate(Robot robot, string label);
}

public sealed class PositionStats
{
    public Position[] Positions { get; init; }
    public bool HasNoPositions { get; init; }
    public int OrderCount { get; init; }
    public double BuyLots { get; init; }
    public double SellLots { get; init; }
    public double NetLots { get; init; }
    public TradeType? NetTradeType { get; init; }
    public double? NetBreakEvenPrice { get; init; }
    public double NetProfit { get; init; }
    public double? EquivalentProfitPips { get; init; }
    public Position? BestProfitPosition { get; init; }
    public Position? WorstLossPosition { get; init; }
    public Direction NetDirection { get; }
}
```

## 注意事项

- 当前项目已经统一使用 `PositionStatsManager.Calculate`。
- 每次开仓、平仓、对冲后都要重新统计。

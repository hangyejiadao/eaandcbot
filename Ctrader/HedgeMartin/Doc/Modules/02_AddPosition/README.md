# 加仓模块

## 职责

加仓模块负责在已有持仓后扩展仓位。它分为顺势加仓和逆势补仓。

顺势加仓用于趋势继续时扩大盈利仓位。逆势补仓用于价格回撤时降低组合均价，但必须有严格层数、订单数和总手数限制。

## 输入依赖

- PositionStatsManager：读取当前多空手数、均价、净方向、浮盈浮亏。
- RiskManager：判断是否允许继续加仓。
- StrategyStateManager：读取当前层数、最后加仓价、是否处于 HedgeActive。
- EntryStrategy 或趋势模块：判断当前方向是否仍然有效。

## 关键参数

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| BaseLot | 0.01 | 基础手数 |
| MaxTotalLots | 0.20 | 最大总手数 |
| MaxTradingLots | 0.10 | 普通开仓和加仓最大可用手数，需预留锁仓空间 |
| MaxOrders | 12 | 最大订单数 |
| MaxAddLayers | 6 | 最大加仓层数 |
| AddStepPips | 150 | 逆势补仓间距 |
| TrendAddStepPips | 250 | 顺势加仓间距 |
| LotMultiplier | 1.2 | 逆势补仓倍率 |
| CooldownBars | 1 | 加仓冷却 K 线数 |
| AddLotMode | FixedMultiplier | 加仓手数模式：CustomLayers、FixedMultiplier、FixedLot |
| FixedAddLot | 0.01 | 固定手数模式下每层加仓手数 |
| CustomRecoveryLayerLots | 0.01,0.02,0.03,0.05 | 逆势补仓每层自定义手数 |
| CustomTrendLayerLots | 0.01,0.01,0.01,0.01 | 顺势加仓每层自定义手数 |
| CustomRecoveryLayerStepsPips | 150,200,250,300 | 逆势补仓每层自定义间距 |
| CustomTrendLayerStepsPips | 250,300,350,500 | 顺势加仓每层自定义间距 |
| UseCustomStepPips | false | 是否按层使用自定义间距 |
| MaxSingleAddLot | 0.05 | 单次最大加仓手数 |

## 顺势加仓

多单顺势加仓条件：

- 当前净方向为 Buy。
- 组合浮盈大于 0。
- Bid 高于最近一次顺势加仓价 TrendAddStepPips。
- MACD 或均线方向仍然偏多。
- 未超过 MaxAddLayers、MaxOrders、MaxTotalLots。
- 当前状态不是 HedgeActive。

空单顺势加仓条件：

- 当前净方向为 Sell。
- 组合浮盈大于 0。
- Ask 低于最近一次顺势加仓价 TrendAddStepPips。
- MACD 或均线方向仍然偏空。
- 其他限制一致。

顺势加仓手数：

```text
nextLot = min(BaseLot, MaxTradingLots - currentTradingLots)
```

如果 AddLotMode = CustomLayers，顺势加仓读取 `CustomTrendLayerLots`。顺势和逆势必须分开配置，避免盈利加仓和补亏加仓共用同一套层数。

## 逆势补仓

多单逆势补仓条件：

- 当前净方向为 Buy。
- Bid 低于最近一次补仓价 AddStepPips，或低于多单均价 AddStepPips。
- 组合浮亏没有达到风控阈值。
- 当前没有启动对冲。
- 未超过 MaxAddLayers、MaxOrders、MaxTotalLots。

空单逆势补仓条件：

- 当前净方向为 Sell。
- Ask 高于最近一次补仓价 AddStepPips，或高于空单均价 AddStepPips。
- 其他限制一致。

逆势补仓手数：

```text
nextLot = BaseLot * pow(LotMultiplier, currentLayer)
nextLot = min(nextLot, MaxTradingLots - currentTradingLots)
```

## 加仓手数模式

加仓模块支持三种手数模式。

### 1. 自定义每层手数

适合想精确控制每一层风险的情况。

参数示例：

```text
AddLotMode = CustomLayers
MaxAddLayers = 6
CustomRecoveryLayerLots = 0.01,0.01,0.02,0.03,0.05,0.08
CustomTrendLayerLots = 0.01,0.01,0.01,0.02
```

计算规则：

```text
layerIndex = 当前准备开的加仓层，从 0 开始
如果是逆势补仓：
nextLot = CustomRecoveryLayerLots[layerIndex]

如果是顺势加仓：
nextLot = CustomTrendLayerLots[layerIndex]

nextLot = min(nextLot, MaxSingleAddLot)
nextLot = min(nextLot, MaxTradingLots - currentTradingLots)
```

如果层数超过对应自定义数组数量：

```text
方案 A：拒绝继续加仓，推荐。
方案 B：使用最后一层手数，风险更高。
```

推荐默认使用方案 A，这样文档里的层数就是硬限制。

### 2. 固定倍率加仓

适合半马丁或温和网格。

参数示例：

```text
AddLotMode = FixedMultiplier
BaseLot = 0.01
LotMultiplier = 1.2
MaxAddLayers = 6
```

计算规则：

```text
nextLot = BaseLot * pow(LotMultiplier, layerIndex)
nextLot = min(nextLot, MaxSingleAddLot)
nextLot = min(nextLot, MaxTradingLots - currentTradingLots)
```

示例：

```text
第 1 层：0.01
第 2 层：0.012
第 3 层：0.0144
第 4 层：0.01728
```

实际下单前必须使用 Symbol.NormalizeVolumeInUnits 或同类方法按交易商最小交易量校准。

### 3. 固定手数加仓

适合保守账户或测试阶段。

参数示例：

```text
AddLotMode = FixedLot
FixedAddLot = 0.01
MaxAddLayers = 6
```

计算规则：

```text
nextLot = FixedAddLot
nextLot = min(nextLot, MaxSingleAddLot)
nextLot = min(nextLot, MaxTradingLots - currentTradingLots)
```

## 加仓层距模式

默认所有层使用同一个 AddStepPips。

如果 `UseCustomStepPips = true`，则每一层使用对应方向的自定义间距。

示例：

```text
CustomRecoveryLayerStepsPips = 150,200,250,350,500,700
CustomTrendLayerStepsPips = 250,300,350,500
```

含义：

```text
第 1 层：价格逆向移动 150 pips 后加仓
第 2 层：再逆向移动 200 pips 后加仓
第 3 层：再逆向移动 250 pips 后加仓
后续层距逐步放大
```

黄金更推荐层距逐步放大，而不是固定小间距密集加仓。

## 手数计算优先级

```text
1. 按 AddLotMode 计算理论 nextLot。
2. 限制 nextLot <= MaxSingleAddLot。
3. 限制 currentTradingLots + nextLot <= MaxTradingLots。
4. 如果 nextLot 小于交易商最小手数，则拒绝加仓。
5. 使用 Symbol.QuantityToVolumeInUnits 转换为 volumeInUnits。
6. 使用 Symbol.NormalizeVolumeInUnits 校准 volumeInUnits。
```

建议单独封装：

```csharp
public sealed class AddLotCalculator
{
    public double? CalculateNextLot(AddInput input, PositionStats stats, StrategyState state);
}
```

## 加仓拒绝条件

- 点差超过 MaxSpreadPips。
- 当前订单数达到 MaxOrders。
- 当前普通交易手数达到 MaxTradingLots。
- 当前浮亏达到 MaxFloatingLossMoney 的 80%。
- 当前状态为 HedgeActive 或 Closing。
- 当前 K 线距离上次加仓不足 CooldownBars。
- 当前 K 线未收线。

## 执行流程

```text
1. 读取仓位统计。
2. 判断当前净方向。
3. 先检查是否允许加仓。
4. 判断顺势加仓条件。
5. 判断逆势补仓条件。
6. 按 AddLotMode 计算 nextLot。
7. 检查 MaxSingleAddLot、MaxTradingLots、最小交易量。
8. 校准交易量。
9. 下单。
10. 更新层数、最后加仓价、最后交易 K 线。
```

## 类设计建议

```csharp
public sealed class AddPositionStrategy
{
    public AddDecision Evaluate(Robot robot, PositionStats stats, StrategyState state);

    public TradeResult Execute(Robot robot, AddDecision decision);
}
```

```csharp
public enum AddLotMode
{
    CustomLayers,
    FixedMultiplier,
    FixedLot
}
```

## 注意事项

- 黄金不建议使用 2 倍马丁。
- 逆势补仓只能作为有限恢复手段，不能替代止损和对冲。
- 顺势加仓建议固定 BaseLot，不建议倍率扩大。
- 自定义层数和手数必须与 MaxTradingLots、MaxTotalLots 一起使用，避免配置错误导致总仓位失控。
- 如果 CustomRecoveryLayerLots 或 CustomTrendLayerLots 配置为空或格式错误，应拒绝启动策略，而不是回退到危险默认值。

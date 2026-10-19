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
| MaxTotalLots | 0.20 | 基础仓位容量池，不是额外对冲后的最终总仓上限 |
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
| EnableAddTimeFrameResonance | true | 是否启用加仓周期共振 |
| AddSignalTimeFrame | Minute5 | 加仓触发周期 |
| AddMiddleTimeFrame | Minute15 | 加仓确认周期 |
| AddTrendTimeFrame | Hour | 加仓趋势周期 |
| TrendAddResonanceMode | All | 顺势加仓共振模式：All、TwoOfThree、TrendOnly、Score |
| RecoveryAddResonanceMode | TrendNotOpposite | 逆势补仓共振模式：TrendNotOpposite、TwoOfThree、Score、Disabled |
| MinAddResonanceScore | 2 | 加仓共振最低分 |
| EnableAddVolumeFilter | true | 是否启用加仓成交量过滤 |
| AddVolumePeriod | 20 | 加仓量能均线周期 |
| AddVolumeSpikeMultiplier | 1.5 | 加仓放量倍数 |
| AddVolumeDryUpMultiplier | 0.7 | 加仓缩量倍数 |
| RequireVolumeForTrendAdd | true | 顺势加仓是否要求量能确认 |
| BlockRecoveryAddOnHighOppositeVolume | true | 逆势补仓遇到反向放量时是否禁止 |

## 顺势加仓

多单顺势加仓条件：

- 当前净方向为 Buy。
- 组合浮盈大于 0。
- Bid 高于最近一次顺势加仓价 TrendAddStepPips。
- MACD 或均线方向仍然偏多。
- 如果启用周期共振，M15/H1 不能反向，推荐 H1、M15、M5 同多。
- 如果启用成交量过滤，突破或延续 K 线需要放量确认。
- 未超过 MaxAddLayers、MaxOrders、MaxTradingLots。
- 当前状态不是 HedgeActive。

空单顺势加仓条件：

- 当前净方向为 Sell。
- 组合浮盈大于 0。
- Ask 低于最近一次顺势加仓价 TrendAddStepPips。
- MACD 或均线方向仍然偏空。
- 如果启用周期共振，M15/H1 不能反向，推荐 H1、M15、M5 同空。
- 如果启用成交量过滤，跌破或延续 K 线需要放量确认。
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
- 如果启用周期共振，高周期不能与当前净方向强烈反向。
- 如果出现反向放量下跌，禁止继续补多。
- 未超过 MaxAddLayers、MaxOrders、MaxTradingLots。

空单逆势补仓条件：

- 当前净方向为 Sell。
- Ask 高于最近一次补仓价 AddStepPips，或高于空单均价 AddStepPips。
- 如果启用周期共振，高周期不能与当前净方向强烈反向。
- 如果出现反向放量上涨，禁止继续补空。
- 其他限制一致。

逆势补仓手数：

```text
nextLot = BaseLot * pow(LotMultiplier, currentLayer)
nextLot = min(nextLot, MaxTradingLots - currentTradingLots)
```

## 加仓周期共振

加仓共振和开仓共振不同：开仓用于判断是否建立首仓，加仓用于判断是否允许继续扩大已有仓位。顺势加仓可以严格一些，逆势补仓必须更保守。

### 周期定义

```text
AddTrendTimeFrame：大周期方向，例如 H1。
AddMiddleTimeFrame：中周期确认，例如 M15。
AddSignalTimeFrame：加仓触发周期，例如 M5。
```

每个周期输出：

```text
Bullish：偏多
Bearish：偏空
Neutral：无方向
```

### 顺势加仓共振

顺势加仓是在盈利方向继续加码，推荐要求多周期同向。

多单顺势加仓：

```text
All:
H1 = Bullish
M15 = Bullish
M5 = Bullish

TwoOfThree:
三个周期至少两个 Bullish，且 H1 不能 Bearish

TrendOnly:
H1 = Bullish，M5 出现顺势加仓触发
```

空单顺势加仓：

```text
All:
H1 = Bearish
M15 = Bearish
M5 = Bearish

TwoOfThree:
三个周期至少两个 Bearish，且 H1 不能 Bullish

TrendOnly:
H1 = Bearish，M5 出现顺势加仓触发
```

### 逆势补仓共振

逆势补仓是在亏损方向补仓，不能和高周期趋势硬抗。推荐默认使用 `TrendNotOpposite`。

多单逆势补仓：

```text
允许：
H1 = Bullish 或 Neutral
M15 不强烈 Bearish

拒绝：
H1 = Bearish 且 M15 = Bearish
```

空单逆势补仓：

```text
允许：
H1 = Bearish 或 Neutral
M15 不强烈 Bullish

拒绝：
H1 = Bullish 且 M15 = Bullish
```

逆势补仓模式：

| 模式 | 说明 |
| --- | --- |
| TrendNotOpposite | 大周期不反向才允许补仓，推荐默认 |
| TwoOfThree | 三个周期至少两个与当前净方向同向 |
| Score | 共振分达到 MinAddResonanceScore 才允许 |
| Disabled | 禁用逆势补仓，只允许顺势加仓 |

### 加仓共振评分

```text
H1 与当前净方向同向：2 分
M15 与当前净方向同向：1 分
M5 与当前净方向同向：1 分
H1 与当前净方向反向：-3 分
M15 与当前净方向反向：-1 分
```

当分数低于 MinAddResonanceScore 时：

- 顺势加仓：拒绝。
- 逆势补仓：只允许在 TrendNotOpposite 通过时执行，否则拒绝。

## 加仓成交量过滤

加仓成交量过滤用于判断当前加仓是否有量能支持，尤其是防止在反向放量行情里继续逆势补仓。

基础计算：

```text
volume = Bars.TickVolumes[index]
avgVolume = SMA(Bars.TickVolumes, AddVolumePeriod)
volumeRatio = volume / avgVolume
```

顺势加仓量能规则：

```text
多单顺势加仓：
价格向上突破最近顺势加仓价，且 volumeRatio >= AddVolumeSpikeMultiplier

空单顺势加仓：
价格向下跌破最近顺势加仓价，且 volumeRatio >= AddVolumeSpikeMultiplier
```

逆势补仓量能规则：

```text
多单逆势补仓：
如果当前下跌 K 线放量，volumeRatio >= AddVolumeSpikeMultiplier，则禁止补多。
如果下跌过程缩量，volumeRatio <= AddVolumeDryUpMultiplier，可以继续评估补多。

空单逆势补仓：
如果当前上涨 K 线放量，volumeRatio >= AddVolumeSpikeMultiplier，则禁止补空。
如果上涨过程缩量，volumeRatio <= AddVolumeDryUpMultiplier，可以继续评估补空。
```

量能状态建议：

| 状态 | 加仓动作 |
| --- | --- |
| 顺势放量 | 允许顺势加仓 |
| 顺势缩量 | 降低顺势加仓评分或拒绝 |
| 逆势缩量 | 可以评估逆势补仓 |
| 逆势放量 | 禁止逆势补仓，交给对冲模块观察 |
| 放量但实体很小 | 视为分歧，不加仓 |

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
当前实现：返回 0，拒绝本次加仓。
不使用最后一层手数自动延续，避免隐藏扩大风险。
```

这样文档里的自定义层数就是硬限制。后续如果要改成使用最后一层手数，必须在配置里增加显式开关。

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

当前源码在决策阶段限制 `MaxSingleAddLot` 和 `MaxTradingLots`，在执行阶段转换并归一化交易量。启动阶段目前不会因为自定义字符串为空或格式错误而停止，而是让对应层返回 0 并拒绝加仓；如果要改成启动失败，需要在 `StrategyConfig.Normalize` 或配置窗口保存前增加校验。

后续如果要把手数计算从 `AddPositionStrategy` 中拆出，可使用类似封装：

```csharp
public sealed class AddLotCalculator
{
    public double? CalculateNextLot(StrategyConfig config, PositionStats stats, StrategyStateManager state, AddKind kind);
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
6. 如果启用加仓周期共振，按顺势/逆势分别检查共振模式。
7. 如果启用加仓成交量过滤，检查顺势放量或逆势反向放量风险。
8. 按 AddLotMode 计算 nextLot。
9. 检查 MaxSingleAddLot、MaxTradingLots、最小交易量。
10. 校准交易量。
11. 下单。
12. 更新层数、最后加仓价、最后交易 K 线。
```

## 类设计建议

```csharp
public sealed class AddPositionStrategy
{
    public AddPositionStrategy(MarketSignalService signals);

    public AddDecision Evaluate(Robot robot, StrategyConfig config, PositionStats stats, StrategyStateManager state);

    public bool Execute(Robot robot, StrategyConfig config, AddDecision decision, StrategyStateManager state);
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
- 自定义层数和手数必须与 MaxTradingLots、MaxTotalLots 一起使用，避免普通仓位占满基础容量池。
- 如果 CustomRecoveryLayerLots 或 CustomTrendLayerLots 配置为空、格式错误或层数不够，当前实现会让该层返回 0 并拒绝加仓；更严格的启动失败校验可作为后续增强。

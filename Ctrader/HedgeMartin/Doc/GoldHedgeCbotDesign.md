# 黄金对冲 cBot 策略设计

## 1. 目标

本设计用于 XAUUSD 黄金自动交易 cBot。策略以趋势信号开首仓，在价格偏离或趋势延续时分层加仓，在风险扩大时使用反向仓位对冲净敞口，并在组合达到目标收益或风险阈值时统一平仓。

核心模块分为：

- 开仓模块：判断是否允许建立首仓。
- 加仓模块：管理顺势加仓和逆势补仓。
- 对冲模块：当单边风险超限时建立或调整反向仓位。
- 平仓模块：按组合净盈亏、净均价、单组盈利、风控条件平仓。

补充模块：

- 风控模块：限制总手数、最大浮亏、最大订单数、交易时段和点差。
- 仓位统计模块：统计多空均价、净敞口、组合盈亏、最大亏损单。
- 状态管理模块：避免重复信号和混乱加仓。
- 日志模块：记录每次开仓、加仓、对冲和平仓原因。

## 2. 策略原则

黄金波动大，不能使用无限马丁。所有加仓和对冲必须有硬限制。

建议采用“有限网格 + 对冲降风险 + 组合盈利退出”的结构：

- 首仓小手数进入。
- 加仓层数有限。
- 总手数有限。
- 出现极端行情时优先降低净敞口，而不是继续扩大单边仓位。
- 平仓以账户货币净利润或组合等效 pips 为准，不单独依赖每个订单 TP。

## 3. 推荐周期和品种

- 交易品种：XAUUSD。
- 信号周期：M5 或 M15。
- 趋势过滤周期：M30 或 H1。
- 执行频率：主要在 OnBarClosed 执行信号，OnTick 只做紧急风控和平仓。

## 4. 参数设计

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| Label | HedgeMartin | 订单标签 |
| BaseLot | 0.01 | 首仓手数 |
| MaxTotalLots | 0.20 | 最大总手数 |
| MaxOrders | 12 | 最大订单数 |
| MaxAddLayers | 6 | 最大加仓层数 |
| AddStepPips | 150 | 加仓间距，黄金 150 pips 通常约等于 1.5 美元 |
| TrendAddStepPips | 250 | 顺势加仓间距 |
| LotMultiplier | 1.2 | 加仓倍率，建议不超过 1.5 |
| AddLotMode | FixedMultiplier | 加仓手数模式：CustomLayers、FixedMultiplier、FixedLot |
| CustomRecoveryLayerLots | 0.01,0.02,0.03,0.05 | 逆势补仓每层自定义手数 |
| CustomTrendLayerLots | 0.01,0.01,0.01,0.01 | 顺势加仓每层自定义手数 |
| MaxSpreadPips | 35 | 最大允许点差 |
| TargetProfitMoney | 20 | 组合目标盈利，账户货币 |
| TargetProfitPips | 300 | 组合等效盈利 pips |
| MaxFloatingLossMoney | 150 | 最大浮亏止损 |
| HedgeTriggerLossPips | 500 | 净敞口亏损达到该值时启动对冲 |
| HedgeTriggerLossMoney | 100 | 组合浮亏达到该金额后启动锁仓 |
| HedgeTriggerLossPercent | 5 | 组合浮亏达到净值百分比后启动锁仓 |
| HedgeTriggerMode | MoneyOrPercent | 触发模式：Money、Percent、MoneyOrPercent、MoneyAndPercent |
| PartialHedgeRatio | 0.6 | 部分对冲比例 |
| HedgeLockRatio | 1.0 | 完全锁仓比例 |
| ReserveLotsForHedge | 0.10 | 为锁仓预留的手数空间 |
| MaxHedgeLots | 0.20 | 最大允许对冲手数 |
| MinHedgeProfitMoney | 5 | 对冲单最小可单独落袋利润 |
| CooldownBars | 1 | 信号冷却 K 线数 |

## 5. 开仓模块

### 5.1 职责

开仓模块只负责建立首仓，不负责后续补仓。它需要判断市场方向、交易环境和账户风险是否允许开仓。

### 5.2 开多条件

开仓模块支持多种信号，但建议第一阶段只启用 3 类以内信号。当前可选策略包括：

- 趋势类：MACD、均线排列、ADX、SuperTrend 等。
- 震荡反转类：RSI、Stochastic、CCI、布林带回归等。
- 突破类：前高前低、Donchian、亚洲盘区间、前日高低、箱体突破等。
- 裸 K 类：吞没、Pin Bar、孕线、十字星、假突破 Pin Bar 等。
- 黄金场景类：伦敦开盘、纽约开盘、VWAP、扫损反转、高周期趋势低周期入场等。
- 周期共振类：H1 定方向，M15 做确认，M5 找精确入场。
- 成交量类：使用 TickVolume 过滤放量突破、缩量回调、放量吞没和放量 Pin Bar。

默认建议使用当前项目已有 MACD 金叉逻辑作为主信号：

- MACD 发生金叉：上一根 MACD <= Signal，当前已收线 MACD > Signal。
- 可选过滤：快均线 > 中均线 > 慢均线。
- 可选过滤：价格在快均线上方。
- 当前没有同 Label、同品种持仓，或者策略允许多组持仓时没有同方向首仓。
- 点差小于 MaxSpreadPips。
- 当前时间在允许交易时段内。
- 当日亏损没有达到停止交易阈值。

周期共振建议：

```text
TrendTimeFrame = H1
MiddleTimeFrame = M15
SignalTimeFrame = M5
ResonanceMode = TwoOfThree
```

开多时，H1 不能偏空，M15/M5 至少两个周期偏多。开空时，H1 不能偏多，M15/M5 至少两个周期偏空。更稳健的模式是三个周期全部同向。

成交量过滤建议：

```text
volume = Bars.TickVolumes[index]
avgVolume = SMA(Bars.TickVolumes, VolumePeriod)
volumeRatio = volume / avgVolume
```

黄金 cBot 默认使用 TickVolume 作为成交量近似。突破类开仓建议要求 `volumeRatio >= VolumeSpikeMultiplier`；裸 K 反转如果发生在关键位且放量，信号权重更高；如果突破缩量，默认降权或忽略。

### 5.3 开空条件

- MACD 发生死叉：上一根 MACD >= Signal，当前已收线 MACD < Signal。
- 可选过滤：快均线 < 中均线 < 慢均线。
- 可选过滤：价格在快均线下方。
- 其他风控条件与开多一致。

### 5.4 开仓执行

开仓单使用 BaseLot。建议首仓不设置固定 TP，SL 可以不设置或只设置灾难止损，主要由平仓模块统一管理。

执行流程：

1. 检查交易环境。
2. 检查是否已有持仓。
3. 计算首仓手数。
4. 下市价单。
5. 记录 StrategyState：方向、首仓价格、当前层数、最后加仓价格、最后信号 K 线编号。

## 6. 加仓模块

### 6.1 职责

加仓模块管理已有方向的仓位扩展，分为顺势加仓和逆势补仓。顺势加仓用于趋势延续，逆势补仓用于拉近组合均价，但必须限制层数和总手数。

### 6.2 顺势加仓

顺势加仓只在持仓方向盈利时触发。

多单顺势加仓条件：

- 当前净方向为 Buy。
- Bid 高于最近一次顺势加仓价 TrendAddStepPips。
- MACD 或均线方向仍然偏多。
- 如果启用加仓周期共振，H1、M15、M5 推荐同多，至少 H1 不能反向。
- 组合浮盈大于 0。
- 未超过 MaxAddLayers、MaxOrders、MaxTotalLots。

空单顺势加仓条件：

- 当前净方向为 Sell。
- Ask 低于最近一次顺势加仓价 TrendAddStepPips。
- MACD 或均线方向仍然偏空。
- 如果启用加仓周期共振，H1、M15、M5 推荐同空，至少 H1 不能反向。
- 组合浮盈大于 0。
- 未超过风控限制。

顺势加仓手数建议：

```text
nextLot = min(BaseLot, remainingAllowedLots)
```

顺势加仓不建议使用倍率扩大，因为盈利趋势单本身已经增加风险暴露。

### 6.3 逆势补仓

逆势补仓只在价格向不利方向移动 AddStepPips 后触发。

多单逆势补仓条件：

- 当前净方向为 Buy。
- Bid 低于多单加权均价 AddStepPips 或低于最近一次补仓价 AddStepPips。
- 没有启动强对冲状态。
- 高周期不能与当前净方向强烈反向。
- 总浮亏没有超过 MaxFloatingLossMoney。
- 未超过 MaxAddLayers、MaxOrders、MaxTotalLots。

空单逆势补仓条件：

- 当前净方向为 Sell。
- Ask 高于空单加权均价 AddStepPips 或高于最近一次补仓价 AddStepPips。
- 高周期不能与当前净方向强烈反向。
- 其他条件一致。

逆势补仓手数建议：

```text
nextLot = min(BaseLot * pow(LotMultiplier, layerIndex), remainingAllowedLots)
```

建议 LotMultiplier 控制在 1.1 到 1.3。黄金不建议使用 2 倍马丁。

也可以使用自定义每层手数：

```text
AddLotMode = CustomLayers
CustomRecoveryLayerLots = 0.01,0.01,0.02,0.03,0.05,0.08
CustomTrendLayerLots = 0.01,0.01,0.01,0.02
```

顺势加仓和逆势补仓必须分开配置层数，避免盈利加仓和补亏加仓互相污染。

加仓周期共振建议：

```text
AddTrendTimeFrame = H1
AddMiddleTimeFrame = M15
AddSignalTimeFrame = M5
TrendAddResonanceMode = All
RecoveryAddResonanceMode = TrendNotOpposite
```

顺势加仓推荐要求多周期同向。逆势补仓只允许在高周期不反向时执行；如果 H1 和 M15 都与当前净方向相反，应拒绝继续补仓并交给对冲模块处理。

加仓成交量建议：

- 顺势加仓：最好要求顺势突破时放量。
- 逆势补仓：如果亏损方向继续反向放量，应禁止补仓。
- 逆势缩量回撤：可以继续评估补仓，但仍要通过层数、手数、浮亏和周期共振限制。

### 6.4 加仓拒绝条件

以下任一条件满足时禁止加仓：

- 点差过大。
- 总订单数达到 MaxOrders。
- 总手数达到 MaxTotalLots。
- 当前净浮亏达到 MaxFloatingLossMoney 的 80% 以上。
- 已进入 HedgeActive 状态。
- 距离上次开仓不足 CooldownBars。
- 当前 K 线尚未收线。

## 7. 对冲模块

### 7.1 职责

对冲模块用于降低净敞口风险，不用于无限反向开仓。触发后应把账户从单边暴露切换为受控净敞口。

### 7.2 对冲触发条件

满足任一条件可进入对冲：

- 组合等效亏损超过 HedgeTriggerLossPips。
- 账户货币浮亏超过 MaxFloatingLossMoney 的 70%。
- 最大亏损单亏损超过单笔风险阈值。
- 价格突破高周期反向关键位。
- 加仓层数达到 MaxAddLayers 后继续不利移动 AddStepPips。

### 7.3 对冲方向和手数

先计算净敞口：

```text
netLots = buyLots - sellLots
```

- netLots > 0：当前净多，开 Sell 对冲。
- netLots < 0：当前净空，开 Buy 对冲。
- netLots = 0：已经完全锁仓，不再新增对冲。

锁仓或对冲触发条件：

```text
floatingLossMoney = abs(min(stats.NetProfit, 0))
lossPercent = floatingLossMoney / Account.Balance * 100
```

- 组合等效亏损超过 HedgeTriggerLossPips。
- 组合浮亏金额超过 HedgeTriggerLossMoney。
- 组合浮亏百分比超过 HedgeTriggerLossPercent。
- 加仓层数达到 MaxAddLayers 后继续不利移动。

对冲手数：

```text
if UseFullLockHedge:
    hedgeLots = abs(netLots) * HedgeLockRatio
else:
    hedgeLots = abs(netLots) * PartialHedgeRatio

hedgeLots = min(hedgeLots, MaxHedgeLots)
```

亏损金额或亏损百分比触发时，可以使用完全锁仓。普通风险扩大触发时，建议 PartialHedgeRatio 为 0.5 到 0.8。

注意：普通开仓和加仓不能把 MaxTotalLots 全部用完，必须预留 ReserveLotsForHedge 给锁仓单。否则亏损达到阈值时可能无法开出反向锁仓。

### 7.4 对冲单管理

对冲后进入 HedgeActive 状态：

- 暂停逆势补仓。
- 允许对冲单达到 MinHedgeProfitMoney 后单独平掉一部分。
- 若原方向回撤到组合净盈亏接近 0，可执行整体减仓。
- 若趋势确认反转，可逐步关闭亏损方向中最差订单，并保留盈利方向。

### 7.5 用盈利单处理最大亏损单

可实现“盈利单对冲最大亏损单”的配对平仓：

1. 找出当前盈利最大的订单。
2. 找出当前亏损最大的反向订单。
3. 如果盈利订单净利润 + 亏损订单净利润 >= MinPairCloseProfitMoney，则两单同时平仓。
4. 平仓后重新计算净敞口和均价。

这种方式可以逐步清理亏损尾单，避免一直等待全部订单回本。

## 8. 平仓模块

### 8.1 职责

平仓模块统一管理退出。它优先保护账户，其次实现组合盈利落袋。

### 8.2 整体盈利平仓

满足以下任一条件时，关闭同 Label、同品种全部仓位：

- 组合净利润 >= TargetProfitMoney。
- 组合等效盈利 pips >= TargetProfitPips。
- 净敞口方向达到目标价格。
- 对冲状态下组合净利润回到正值并超过手续费、滑点缓冲。

组合等效 pips 可沿用当前 ClosePositonStrategy 的思路：

- 多空都有仓时，按净敞口计算组合盈亏平衡价。
- 净多：`(Bid - breakEvenPrice) / PipSize`。
- 净空：`(breakEvenPrice - Ask) / PipSize`。
- 净敞口为 0 时，不使用 pips 目标，改用账户货币净利润。

### 8.3 单侧减仓

当持仓数量较多时，可以先减掉盈利单：

- 同方向订单中，盈利超过 PartialCloseProfitMoney。
- 保留首仓或最优价订单。
- 优先关闭手数较小、盈利已达标的订单。

### 8.4 配对平仓

适用于对冲状态：

- 盈利单与最大亏损单组合后仍有小幅盈利。
- 同时平掉两单，降低订单数和总手数。
- 每次配对后重新统计，不在同一个 Tick 内连续大量平仓。

### 8.5 风控强平

满足以下条件必须强制处理：

- 账户浮亏超过 MaxFloatingLossMoney。
- 保证金水平低于 MinMarginLevel。
- 价格跳空导致组合风险超过预设阈值。
- 当日亏损超过 DailyLossLimit。

强平优先级：

1. 如果已有对冲单，先评估能否配对平仓。
2. 如果保证金危险，按亏损最大或手数最大订单开始减仓。
3. 如果达到硬止损，关闭全部策略订单。

## 9. 状态机设计

建议维护一个 StrategyState：

| 状态 | 说明 |
| --- | --- |
| Idle | 无持仓，等待首仓信号 |
| InitialPosition | 已有首仓，等待盈利或加仓 |
| Adding | 正在执行加仓逻辑 |
| HedgePending | 浮亏达到锁仓条件，等待对冲模块执行反向单 |
| HedgeActive | 已启动对冲，暂停逆势补仓 |
| Recovery | 对冲后回收亏损单和配对平仓 |
| Closing | 正在统一平仓 |
| Stopped | 达到风控，停止交易 |

状态转换：

```text
Idle -> InitialPosition: 出现开仓信号
InitialPosition -> Adding: 达到顺势或逆势加仓条件
InitialPosition -> HedgePending: 浮亏金额或浮亏百分比达到锁仓条件
Adding -> HedgePending: 浮亏金额、浮亏百分比、层数或 pips 达到对冲条件
HedgePending -> HedgeActive: 对冲模块成功开出反向锁仓单
HedgeActive -> Recovery: 对冲单盈利或行情回撤
Recovery -> Closing: 组合盈利达标
Closing -> Idle: 全部仓位关闭
任意状态 -> Stopped: 触发硬风控
```

## 10. 模块拆分类建议

结合当前项目结构，建议后续按以下类拆分：

| 类名 | 职责 |
| --- | --- |
| EntryStrategy | MACD/均线首仓信号和开仓 |
| AddPositionStrategy | 顺势加仓、逆势补仓 |
| HedgeStrategy | 对冲触发、对冲下单、对冲单管理 |
| ClosePositionStrategy | 整体平仓、配对平仓、单侧减仓 |
| RiskManager | 点差、手数、订单数、浮亏、保证金限制 |
| PositionStatsManager | 多空均价、净敞口、组合盈亏、最大亏损单 |
| StrategyStateManager | 记录状态、层数、最后开仓价格、冷却 K 线 |

当前已有类可以继续复用：

- MacdStrategy：可改造为 EntryStrategy 的信号部分。
- ClosePositonStrategy：可扩展组合盈利、配对平仓和风控强平。
- CanculateLotManager：可重命名为 CalculateLotManager 或 PositionStatsManager，并补充盈利、最大亏损单、最大盈利单统计。

## 11. 主流程伪代码

```csharp
protected override void OnBarClosed()
{
    var stats = positionStats.Calculate(this, Label, SymbolName);

    riskManager.CheckEnvironment(this, stats);
    if (riskManager.ShouldStopTrading)
        return;

    closeStrategy.Execute(this, stats);
    if (stats.HasNoPositions)
    {
        entryStrategy.Execute(this);
        return;
    }

    hedgeStrategy.Execute(this, stats);
    stats = positionStats.Calculate(this, Label, SymbolName);

    if (!state.IsHedgeActive)
        addPositionStrategy.Execute(this, stats);

    closeStrategy.Execute(this, stats);
}

protected override void OnTick()
{
    var stats = positionStats.Calculate(this, Label, SymbolName);
    riskManager.ExecuteEmergencyProtection(this, stats);
    closeStrategy.ExecuteFastExit(this, stats);
}
```

## 12. 回测重点

必须分别回测以下行情：

- 单边上涨：验证顺势加仓和平仓是否有效。
- 单边下跌：验证空头逻辑是否对称。
- 宽幅震荡：验证逆势补仓是否能盈利退出。
- 急涨急跌：验证点差、滑点、对冲和硬止损。
- 非农、CPI、FOMC 时间段：建议默认禁开新仓。

关键观察指标：

- 最大回撤。
- 最大持仓手数。
- 最大订单数。
- 最长持仓时间。
- 对冲状态出现次数。
- 平均每组收益。
- 最大连续亏损天数。

## 13. 默认保守配置

适合小资金先回测的保守配置：

```text
BaseLot = 0.01
MaxTotalLots = 0.20
ReserveLotsForHedge = 0.10
MaxHedgeLots = 0.20
MaxOrders = 8
MaxAddLayers = 4
AddStepPips = 200
TrendAddStepPips = 300
LotMultiplier = 1.2
AddLotMode = FixedMultiplier
TargetProfitMoney = 10
MaxFloatingLossMoney = 80
HedgeTriggerLossPips = 600
HedgeTriggerLossMoney = 100
HedgeTriggerLossPercent = 5
PartialHedgeRatio = 0.6
HedgeLockRatio = 1.0
MaxSpreadPips = 35
```

## 14. 实现注意事项

- 所有 Positions 查询必须过滤 Label 和 SymbolName，避免误处理手工单或其他机器人订单。
- 下单前使用 Symbol.NormalizeVolumeInUnits 校准交易量。
- 不能在一个 Tick 内无限循环开平仓。
- 所有平仓操作后应重新计算统计数据。
- 异步平仓要处理失败结果，不能默认成功。
- 黄金点值、PipSize、VolumeInUnits 与经纪商有关，回测前必须打印确认。
- Debugger.Launch 不建议保留在生产版本 OnStart 中。
- 建议把中文源码文件统一保存为 UTF-8，避免当前项目中出现的中文乱码问题。

## 15. 第一阶段落地范围

建议第一阶段先实现最小可控版本：

1. EntryStrategy：MACD 金叉/死叉开首仓。
2. PositionStatsManager：统计多空手数、均价、净敞口、组合净利润。
3. AddPositionStrategy：只做有限逆势补仓。
4. HedgeStrategy：浮亏达到阈值后按净敞口 60% 对冲。
5. ClosePositionStrategy：组合净利润达标后全平。
6. RiskManager：限制点差、最大总手数、最大订单数、最大浮亏。

第二阶段再加入顺势加仓、配对平仓、新闻过滤和多周期趋势过滤。

# 开仓模块

## 职责

开仓模块负责判断是否可以建立首仓，并执行第一笔 Buy 或 Sell 订单。它不负责加仓、对冲和平仓。

## 输入依赖

- 当前 Symbol：建议 XAUUSD。
- 当前 Bars：建议 M5 或 M15。
- MACD 指标：用于金叉、死叉信号。
- 均线指标：用于趋势过滤。
- RiskManager：判断点差、交易时段、最大亏损等是否允许开仓。
- PositionStatsManager：判断当前是否已有策略持仓。
- StrategyStateManager：判断是否处于冷却期或停用状态。

## 关键参数

以下参数对应当前 `StrategyConfig` 和 `EntryConfig` 已实现字段。

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| BaseLot | 0.01 | 首仓手数 |
| Label | HedgeMartin | 订单标签 |
| ShortCycle | 12 | MACD 快线周期 |
| LongCycle | 26 | MACD 慢线周期 |
| SignalPeriods | 9 | MACD 信号线周期 |
| FastPeriod | 10 | 快均线周期 |
| MediumPeriod | 20 | 中均线周期 |
| SlowPeriod | 50 | 慢均线周期 |
| EntryMode | MacdCross | 默认开仓策略 |
| SignalConfirmMode | AnyOne | 信号确认模式：AnyOne、All、Score |
| EnabledEntryModes | 空 | 多策略组合列表，多个 EntryMode 用逗号、分号或竖线分隔 |
| MinSignalScore | 2 | 评分模式下的最低开仓分数 |
| EnableTimeFrameResonance | true | 是否启用周期共振过滤 |
| EnableVolumeFilter | true | 是否启用成交量过滤 |
| SignalTimeFrame | Minute5 | 入场信号周期 |
| MiddleTimeFrame | Minute15 | 中周期确认 |
| TrendTimeFrame | Hour | 大周期方向 |
| ResonanceMode | TwoOfThree | 共振模式：All、TwoOfThree、TrendOnly、Score |
| MinResonanceScore | 2 | Score 模式下最低共振分 |
| AtrPeriod | 14 | ATR 周期 |
| RsiPeriod | 14 | RSI 周期 |
| BollingerPeriod | 20 | 布林带周期 |
| BollingerDeviation | 2 | 布林带标准差 |
| BreakoutLookbackBars | 20 | 突破回看 K 线数 |
| PullbackLookbackBars | 10 | 回调确认 K 线数 |
| VolumePeriod | 20 | 成交量均线周期 |
| VolumeSpikeMultiplier | 1.5 | 放量倍数，当前 TickVolume 相对均量 |
| VolumeDryUpMultiplier | 0.7 | 缩量倍数，当前 TickVolume 相对均量 |
| RequireVolumeOnBreakout | true | 突破策略是否要求放量确认 |
| RequireVolumeOnReversal | false | 反转策略是否要求量能确认 |

以下属于后续计划或由其他模块实现，不是当前 `EntryConfig` 独立字段：

| 参数 | 当前口径 |
| --- | --- |
| EnableTrendFilter | 趋势过滤由 `EnableTimeFrameResonance`、`TrendTimeFrame` 和具体 EntryMode 共同完成 |
| EnableVolatilityFilter | 暂未作为独立开关实现，ATR 当前用于部分动量 K 线判断 |
| EnableSessionFilter | 独立开关暂未实现，交易时段由 RiskManager 的 `TradeStartHour` 和 `TradeEndHour` 控制 |
| HigherTimeFrame | 已统一使用 `TrendTimeFrame` |
| CooldownBars | 当前没有独立入场冷却参数；首仓只在 OnBarClosed 主流程中评估，并通过异步请求锁避免重复提交 |

## 开仓策略库

开仓模块可以支持多策略，但不建议同时无脑启用全部策略。推荐使用“主信号 + 过滤器 + 风控许可”的结构。

实现来源说明：

- BuiltIn：cTrader 常见内置指标或可直接用 API 创建。
- Derived：用 Bars、价格、时间段和已有统计数据推导，不一定需要独立指标。
- Custom：需要自己实现指标或形态识别逻辑。

信号确认模式：

- AnyOne：任意一个启用策略给出方向即可开仓，适合测试单策略。
- All：所有启用策略方向一致才开仓，信号少但更严格。
- Score：每个策略给分，方向分数达到 MinSignalScore 才开仓，适合多策略组合。

## 周期共振过滤

周期共振用于避免只看单一 M5 信号逆大周期交易。推荐结构是：

```text
TrendTimeFrame：判断大方向，例如 H1。
MiddleTimeFrame：判断中周期是否同向，例如 M15。
SignalTimeFrame：等待精确入场，例如 M5。
```

### 共振方向判断

每个周期独立输出方向：

```text
Bullish：偏多
Bearish：偏空
Neutral：无方向
```

单周期方向可以由以下任一方式得到：

- 均线排列：快线 > 中线 > 慢线为 Bullish，快线 < 中线 < 慢线为 Bearish。
- MACD：MACD > Signal 且柱体为正为 Bullish，MACD < Signal 且柱体为负为 Bearish。
- 价格位置：收盘价在 EMA20/EMA50 上方为 Bullish，下方为 Bearish。
- 裸 K：高周期关键位出现吞没、Pin Bar、孕线突破时给出方向。

### 共振模式

| 模式 | 开多条件 | 开空条件 | 适用场景 |
| --- | --- | --- | --- |
| All | H1、M15、M5 全部 Bullish | H1、M15、M5 全部 Bearish | 稳健趋势跟随 |
| TwoOfThree | 三个周期至少两个 Bullish，且 H1 不能 Bearish | 三个周期至少两个 Bearish，且 H1 不能 Bullish | 常规过滤 |
| TrendOnly | H1 Bullish，M5 出现开多信号 | H1 Bearish，M5 出现开空信号 | 信号更频繁 |
| Score | 周期分数达到 MinResonanceScore | 周期分数达到 MinResonanceScore | 多策略组合 |

评分建议：

```text
H1 同向：2 分
M15 同向：1 分
M5 入场信号同向：1 分
反向高周期信号：直接拒绝
```

开多示例：

```text
H1 三均线多头排列
M15 MACD 在零轴上方且柱体为正
M5 出现看涨吞没、Pin Bar、MACD 金叉或回踩 EMA20 转强
```

开空示例：

```text
H1 三均线空头排列
M15 MACD 在零轴下方且柱体为负
M5 出现看跌吞没、Pin Bar、MACD 死叉或反抽 EMA20 转弱
```

如果 `EnableTimeFrameResonance = true`，开仓信号必须先通过周期共振过滤，再进入风险检查和下单流程。

## 成交量过滤

cTrader 外汇和黄金通常没有真实交易所成交量，策略默认使用 `Bars.TickVolumes` 作为量能近似。成交量策略不建议单独作为方向信号，更适合作为突破、反转和趋势延续的确认过滤。

基础计算：

```text
volume = Bars.TickVolumes[index]
avgVolume = SMA(Bars.TickVolumes, VolumePeriod)
volumeRatio = volume / avgVolume
```

量能状态：

```text
VolumeSpike:
volumeRatio >= VolumeSpikeMultiplier

VolumeDryUp:
volumeRatio <= VolumeDryUpMultiplier

NormalVolume:
VolumeDryUpMultiplier < volumeRatio < VolumeSpikeMultiplier
```

开仓使用建议：

- 突破类开仓：要求放量，避免假突破。
- 裸 K 反转：支撑阻力位附近放量 Pin Bar 或吞没更可靠。
- 回调延续：回调阶段缩量，重新转向时放量更可靠。
- 高点追多、低点追空时，如果放量但实体很小，可能是吸筹/派发或扫损，默认降权。

### V. 成交量类策略

| 编号 | 策略 | 来源 | 开多条件 | 开空条件 |
| --- | --- | --- | --- | --- |
| V01 | 放量突破 | Derived | 向上突破前高且 volumeRatio >= VolumeSpikeMultiplier | 向下跌破前低且 volumeRatio >= VolumeSpikeMultiplier |
| V02 | 缩量回调后放量延续 | Derived | 多头趋势中回调缩量，重新收阳时放量 | 空头趋势中反抽缩量，重新收阴时放量 |
| V03 | 放量吞没 | Derived | 看涨吞没且 volumeRatio >= VolumeSpikeMultiplier | 看跌吞没且 volumeRatio >= VolumeSpikeMultiplier |
| V04 | 放量 Pin Bar | Derived | 支撑位长下影 Pin Bar 且放量 | 阻力位长上影 Pin Bar 且放量 |
| V05 | 量价背离反转 | Custom | 价格创新低但 TickVolume 未创新高，随后收回 | 价格创新高但 TickVolume 未创新高，随后跌回 |
| V06 | 低量假突破 | Derived | 跌破前低但缩量并快速收回 | 突破前高但缩量并快速跌回 |
| V07 | 连续放量趋势 | Derived | 连续 N 根上涨且量能高于均量 | 连续 N 根下跌且量能高于均量 |
| V08 | 亚洲盘低量蓄势突破 | Derived | 亚洲盘低量横盘，伦敦盘放量上破 | 亚洲盘低量横盘，伦敦盘放量下破 |

### A. 趋势类策略

| 编号 | 策略 | 来源 | 开多条件 | 开空条件 |
| --- | --- | --- | --- | --- |
| T01 | MACD 金叉死叉 | BuiltIn | MACD 上穿 Signal | MACD 下穿 Signal |
| T02 | MACD 零轴过滤 | BuiltIn | MACD 金叉且 MACD > 0 | MACD 死叉且 MACD < 0 |
| T03 | MACD 柱体翻正翻负 | BuiltIn | Histogram 由负转正 | Histogram 由正转负 |
| T04 | 双均线交叉 | BuiltIn | 快均线上穿慢均线 | 快均线下穿慢均线 |
| T05 | 三均线排列 | BuiltIn | 快线 > 中线 > 慢线 | 快线 < 中线 < 慢线 |
| T06 | 均线斜率趋势 | Derived | 三条均线斜率向上 | 三条均线斜率向下 |
| T07 | 价格站上均线 | BuiltIn | 收盘价上穿 EMA20 | 收盘价下穿 EMA20 |
| T08 | EMA20 回踩延续 | Derived | 多头趋势中回踩 EMA20 后收阳 | 空头趋势中反抽 EMA20 后收阴 |
| T09 | EMA50 回踩延续 | Derived | 多头趋势中回踩 EMA50 后收阳 | 空头趋势中反抽 EMA50 后收阴 |
| T10 | ADX 趋势启动 | BuiltIn | ADX > 25 且 +DI > -DI | ADX > 25 且 -DI > +DI |
| T11 | Ichimoku 云上云下 | Custom | 价格在云层上方且转换线上穿基准线 | 价格在云层下方且转换线下穿基准线 |
| T12 | SuperTrend 反转 | Custom | SuperTrend 翻多 | SuperTrend 翻空 |

### B. 震荡反转类策略

| 编号 | 策略 | 来源 | 开多条件 | 开空条件 |
| --- | --- | --- | --- | --- |
| R01 | RSI 超卖超买 | BuiltIn | RSI < 30 后上穿 30 | RSI > 70 后下穿 70 |
| R02 | RSI 中轴反转 | BuiltIn | RSI 上穿 50 | RSI 下穿 50 |
| R03 | Stochastic 反转 | BuiltIn | K 线在 20 下方向上穿 D | K 线在 80 上方向下穿 D |
| R04 | CCI 极值回归 | BuiltIn | CCI < -100 后回到 -100 上方 | CCI > 100 后回到 100 下方 |
| R05 | Williams %R 回归 | Custom | %R < -80 后向上回归 | %R > -20 后向下回归 |
| R06 | 布林带下轨反弹 | BuiltIn | 收盘价跌破下轨后重新收回 | 收盘价突破上轨后重新收回 |
| R07 | 布林带中轨回归 | BuiltIn | 下轨反弹后站上中轨 | 上轨回落后跌破中轨 |
| R08 | Keltner 通道回归 | Custom | 跌破下轨后收回通道 | 突破上轨后收回通道 |
| R09 | ATR 偏离回归 | Derived | 价格低于均价 N 倍 ATR 后出现阳线 | 价格高于均价 N 倍 ATR 后出现阴线 |
| R10 | 连续 K 线衰竭 | Derived | 连续 3 根下跌后出现反包阳线 | 连续 3 根上涨后出现反包阴线 |

### C. 突破类策略

| 编号 | 策略 | 来源 | 开多条件 | 开空条件 |
| --- | --- | --- | --- | --- |
| B01 | 前高前低突破 | Derived | 收盘价突破最近 N 根最高点 | 收盘价跌破最近 N 根最低点 |
| B02 | Donchian 突破 | Derived | 收盘价突破 Donchian 上轨 | 收盘价跌破 Donchian 下轨 |
| B03 | 布林带突破 | BuiltIn | 收盘价突破上轨且带宽扩大 | 收盘价跌破下轨且带宽扩大 |
| B04 | 亚洲盘区间突破 | Derived | 伦敦盘突破亚洲盘高点 | 伦敦盘跌破亚洲盘低点 |
| B05 | 前日高低突破 | Derived | 突破昨日高点 | 跌破昨日低点 |
| B06 | 整数关口突破 | Derived | 收盘价突破关键整数价位 | 收盘价跌破关键整数价位 |
| B07 | ATR 放量突破 | Derived | 突破 N 根高点且实体 > ATR * 0.8 | 跌破 N 根低点且实体 > ATR * 0.8 |
| B08 | 假突破反向 | Derived | 跌破低点后快速收回 | 突破高点后快速跌回 |
| B09 | 三角收敛突破 | Custom | 突破收敛上沿 | 跌破收敛下沿 |
| B10 | 横盘箱体突破 | Derived | 突破箱体上沿 | 跌破箱体下沿 |

### D. K 线形态类策略

| 编号 | 策略 | 来源 | 开多条件 | 开空条件 |
| --- | --- | --- | --- | --- |
| C01 | 看涨吞没 | Custom | 当前阳线实体吞没前阴线实体 | 当前阴线实体吞没前阳线实体 |
| C02 | Pin Bar 反转 | Custom | 长下影且收盘靠近高点 | 长上影且收盘靠近低点 |
| C03 | 锤子线 | Custom | 下跌后出现锤子线 | 上涨后出现倒锤或流星线 |
| C04 | 晨星暮星 | Custom | 出现晨星组合 | 出现暮星组合 |
| C05 | 孕线突破 | Custom | 子 K 完全包含在母 K 内，随后向上突破母 K 高点 | 子 K 完全包含在母 K 内，随后向下跌破母 K 低点 |
| C06 | 外包反转 | Custom | 外包阳线突破前高 | 外包阴线跌破前低 |
| C07 | 三连阳三连阴 | Derived | 三连阳且高低点抬高 | 三连阴且高低点降低 |
| C08 | 关键位反包 | Custom | 支撑位附近看涨反包 | 阻力位附近看跌反包 |
| C09 | 看涨孕线反转 | Custom | 下跌后出现小实体子 K，且子 K 在前一根阴线实体内部 | 上涨后出现小实体子 K，且子 K 在前一根阳线实体内部 |
| C10 | 假突破 Pin Bar | Custom | 刺破前低后收回，形成长下影 Pin Bar | 刺破前高后收回，形成长上影 Pin Bar |
| C11 | 双 Pin Bar | Custom | 支撑区连续出现两根长下影拒绝下跌 | 阻力区连续出现两根长上影拒绝上涨 |
| C12 | 吞没后确认 | Custom | 看涨吞没后，下一根 K 线收盘高于吞没 K 高点 | 看跌吞没后，下一根 K 线收盘低于吞没 K 低点 |
| C13 | 孕线假突破反转 | Custom | 孕线向下假破后重新收回母 K 内并上破 | 孕线向上假破后重新收回母 K 内并下破 |
| C14 | 十字星反转 | Custom | 下跌末端出现十字星，下一根阳线确认 | 上涨末端出现十字星，下一根阴线确认 |
| C15 | 长实体动量 K | Derived | 大阳线实体大于 ATR 阈值且收盘接近高点 | 大阴线实体大于 ATR 阈值且收盘接近低点 |
| C16 | 三明治反转 | Custom | 两根阴线夹一根小阳线后向上突破 | 两根阳线夹一根小阴线后向下跌破 |
| C17 | 双底右侧确认 | Custom | 第二次测试低点不破，出现看涨吞没或 Pin Bar | 第二次测试高点不破，出现看跌吞没或 Pin Bar |
| C18 | 破位回踩裸 K | Custom | 突破阻力后回踩，出现看涨 Pin Bar 或吞没 | 跌破支撑后反抽，出现看跌 Pin Bar 或吞没 |

### D1. 裸 K 判定参数

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| MinBodyToRangeRatio | 0.35 | 普通实体最小占整根 K 线比例 |
| MaxSmallBodyToRangeRatio | 0.30 | 孕线、十字星、小实体的最大实体比例 |
| PinBarWickRatio | 2.0 | Pin Bar 主影线至少为实体的倍数 |
| PinBarClosePercent | 0.30 | Pin Bar 收盘价必须靠近高点或低点的范围比例 |
| EngulfBodyOnly | true | 吞没是否只比较实体，不比较上下影线 |
| RequireTrendBeforePattern | true | 形态前是否要求有一段上涨或下跌 |
| PatternLookbackBars | 5 | 判断前置趋势和关键位的回看 K 线数 |
| KeyLevelTolerancePips | 50 | 支撑阻力附近允许误差 |

### D2. 裸 K 形态算法规则

吞没规则：

```text
看涨吞没：
1. 前一根为阴线。
2. 当前为阳线。
3. 当前实体低点 <= 前一根实体低点。
4. 当前实体高点 >= 前一根实体高点。
5. 可选：当前实体 >= 前一根实体 * 1.1。

看跌吞没：
1. 前一根为阳线。
2. 当前为阴线。
3. 当前实体高点 >= 前一根实体高点。
4. 当前实体低点 <= 前一根实体低点。
5. 可选：当前实体 >= 前一根实体 * 1.1。
```

Pin Bar 规则：

```text
看涨 Pin Bar：
1. 下影线 >= 实体 * PinBarWickRatio。
2. 上影线 <= 下影线 * 0.35。
3. 收盘价位于整根 K 线顶部 PinBarClosePercent 区域。
4. 最好出现在支撑位、前低、布林下轨或回踩均线位置。

看跌 Pin Bar：
1. 上影线 >= 实体 * PinBarWickRatio。
2. 下影线 <= 上影线 * 0.35。
3. 收盘价位于整根 K 线底部 PinBarClosePercent 区域。
4. 最好出现在阻力位、前高、布林上轨或反抽均线位置。
```

孕线规则：

```text
看涨孕线：
1. 前一根为大阴线，实体比例 >= MinBodyToRangeRatio。
2. 当前为小实体 K 线，实体比例 <= MaxSmallBodyToRangeRatio。
3. 当前实体高低点完全位于前一根实体内部。
4. 下一根或当前收盘后向上突破母 K 高点才开多，未突破只记录观察。

看跌孕线：
1. 前一根为大阳线，实体比例 >= MinBodyToRangeRatio。
2. 当前为小实体 K 线，实体比例 <= MaxSmallBodyToRangeRatio。
3. 当前实体高低点完全位于前一根实体内部。
4. 下一根或当前收盘后向下跌破母 K 低点才开空，未跌破只记录观察。
```

裸 K 信号过滤：

- 形态必须发生在关键位置，例如前高、前低、整数位、VWAP、EMA20/EMA50、布林上下轨。
- 如果形态出现在区间中间，默认降权或忽略。
- Pin Bar 和孕线最好等待突破确认，避免只凭单根 K 线抢入。
- 吞没形态如果实体很小，不应作为强信号。
- 裸 K 策略必须配合点差过滤，黄金在高点差时形态信号容易失真。

### E. 黄金专用场景策略

| 编号 | 策略 | 来源 | 开多条件 | 开空条件 |
| --- | --- | --- | --- | --- |
| G01 | 伦敦开盘动量 | Derived | 伦敦开盘后突破短周期高点 | 伦敦开盘后跌破短周期低点 |
| G02 | 纽约开盘动量 | Derived | 纽约开盘后突破 M15 高点 | 纽约开盘后跌破 M15 低点 |
| G03 | 美盘回撤延续 | Derived | 美盘趋势多头中回踩 EMA20 | 美盘趋势空头中反抽 EMA20 |
| G04 | 日内 VWAP 回归 | Custom | 价格低于 VWAP 后重新站上 | 价格高于 VWAP 后重新跌破 |
| G05 | 日内 VWAP 趋势 | Custom | 价格在 VWAP 上方且回踩不破 | 价格在 VWAP 下方且反抽不过 |
| G06 | 前日收盘价反应 | Derived | 站上前日收盘价且 MACD 偏多 | 跌破前日收盘价且 MACD 偏空 |
| G07 | 高低点扫损反转 | Derived | 扫前低后收回并出现阳线确认 | 扫前高后跌回并出现阴线确认 |
| G08 | 高波动暂停后突破 | Derived | ATR 收缩后向上突破区间 | ATR 收缩后向下突破区间 |
| G09 | H1 趋势 M5 入场 | Derived | H1 多头，M5 回调后转多 | H1 空头，M5 反抽后转空 |
| G10 | M15 趋势 M5 精准入场 | Derived | M15 多头，M5 金叉 | M15 空头，M5 死叉 |

### F. 组合策略模板

| 编号 | 组合 | 开多条件 | 开空条件 |
| --- | --- | --- | --- |
| M01 | MACD + 均线 | MACD 金叉且三均线多头排列 | MACD 死叉且三均线空头排列 |
| M02 | 突破 + ATR | 突破前高且实体大于 ATR 阈值 | 跌破前低且实体大于 ATR 阈值 |
| M03 | RSI + 布林 | RSI 超卖回升且价格收回下轨 | RSI 超买回落且价格收回上轨 |
| M04 | 高周期趋势 + 低周期回调 | H1 多头，M5 回踩 EMA20 后转强 | H1 空头，M5 反抽 EMA20 后转弱 |
| M05 | 扫损反转 + K 线确认 | 扫前低后看涨吞没 | 扫前高后看跌吞没 |
| M06 | H1/M15/M5 三周期共振 | H1、M15 同多，M5 出现开多信号 | H1、M15 同空，M5 出现开空信号 |
| M07 | H1 趋势 + M15 结构 + M5 裸 K | H1 多头，M15 回调不破，M5 看涨裸 K | H1 空头，M15 反抽不过，M5 看跌裸 K |
| M08 | 大周期过滤 + 小周期突破 | H1 不为空，M5 突破前高 | H1 不为多，M5 跌破前低 |
| M09 | 周期共振 + 放量突破 | H1/M15 偏多，M5 放量突破 | H1/M15 偏空，M5 放量跌破 |
| M10 | 裸 K + 放量确认 | 关键位看涨裸 K 且放量 | 关键位看跌裸 K 且放量 |

## 策略选择建议

建议第一阶段只启用 3 类以内信号：

- 趋势环境：T01、T05、G09、M01。
- 震荡环境：R01、R06、G07、M03。
- 突破环境：B01、B04、B07、M02。

不建议同一时间同时启用趋势突破和震荡反转，除非使用高周期环境识别先判断当前市场类型。

## 开多条件

- MACD 金叉：上一根 MACD <= Signal，当前已收线 MACD > Signal。
- 可选过滤：快均线 > 中均线 > 慢均线。
- 可选过滤：当前收盘价在快均线上方。
- 当前没有同 Label、同 Symbol 的持仓。
- 点差不超过 MaxSpreadPips。
- 当前账户没有触发日内亏损或最大浮亏限制。
- 当前状态为 Idle。
- 当前不是正在等待异步开仓回调的状态。

## 开空条件

- MACD 死叉：上一根 MACD >= Signal，当前已收线 MACD < Signal。
- 可选过滤：快均线 < 中均线 < 慢均线。
- 可选过滤：当前收盘价在快均线下方。
- 其他风控条件与开多一致。

## 执行流程

```text
1. 读取最新已收线 K 线。
2. 检查 RiskManager 是否允许交易。
3. 检查当前是否已有策略持仓。
4. 根据 EntryMode 或启用的策略列表计算信号。
5. 根据 SignalConfirmMode 合并多个信号。
6. 如果启用周期共振，检查 SignalTimeFrame、MiddleTimeFrame、TrendTimeFrame 是否满足 ResonanceMode。
7. 如果启用成交量过滤，检查当前信号是否满足放量、缩量或量价关系要求。
8. 通过多周期共振、成交量和 RiskManager 的交易时段过滤。
9. 使用 BaseLot 计算 volumeInUnits。
10. 校准交易量。
11. ExecuteMarketOrderAsync 下单。
12. 异步回调成功后记录状态和最后开仓 K 线。
```

## 类设计建议

```csharp
public sealed class EntryStrategy
{
    public EntryStrategy(MarketSignalService signals);

    public void OnStart(Robot robot, StrategyConfig config);

    public EntrySignal GetSignal(Robot robot, StrategyConfig config);

    public bool Execute(Robot robot, StrategyConfig config, PositionStats stats, StrategyStateManager state);
}
```

```csharp
public enum EntryMode
{
    MacdCross,
    MacdZeroFilter,
    MacdHistogramFlip,
    MovingAverageCross,
    MovingAverageAlignment,
    RsiReversal,
    BollingerReversal,
    DonchianBreakout,
    PreviousHighLowBreakout,
    AsiaRangeBreakout,
    TimeFrameResonance,
    HigherTimeFrameTrendFilter,
    VolumeBreakout,
    VolumePullbackContinuation,
    VolumeEngulfing,
    VolumePinBar,
    PinBarReversal,
    EngulfingReversal,
    HaramiBreakout,
    InsideBarBreakout,
    FakeBreakPinBar,
    DojiConfirmation,
    GoldLondonMomentum,
    GoldNewYorkMomentum,
    HigherTimeFrameTrendPullback
}
```

## 注意事项

- 首仓不建议使用过大的固定 TP，组合退出应交给平仓模块。
- 生产版本不要保留 Debugger.Launch。
- 所有持仓查询必须过滤 Label 和 SymbolName。
- 同一根 K 线内不能重复开仓。
- 每种策略都必须能单独开关，不能把几十种条件硬编码成一团。
- 多策略同时启用时必须解决信号冲突，例如趋势策略开多但震荡策略开空时应放弃开仓。

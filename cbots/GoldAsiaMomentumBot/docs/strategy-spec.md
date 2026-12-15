# GoldAsiaMomentumBot 策略规格说明

## 1. 策略定位与推荐运行周期
- **目标品种**: 现货黄金 `XAUUSD`
- **默认推荐图表周期**: **M30（30 分钟 `m30`）**
- **时区规范**: 严格使用 **`TimeZones.UTC`（UTC+0）**，完全消除服务器冬夏令时切换偏差。
- **策略类型**: 跨时段日内动量延续（亚洲早盘 00:00–07:00 UTC 净方向动量驱动 07:30 UTC 法兰克福/伦敦早盘延续）。

## 2. 入场与过滤逻辑
1. **日内参考价与亚盘收敛观测**:
   - 每日切换新 UTC 日期时记录当日首根 K 线开盘价 $O_{00}$（00:00 UTC 开盘）。
   - 在 `AsiaStartHourUtc (0)` 至 `AsiaEndHourUtc (6)` 期间（即 `00:00–07:00 UTC`），持续记录最后一根亚盘 M30 K 线收盘价 $C_{\text{asia}}$。
2. **H1 高波动率门控**:
   - 按严格收盘时间边界收集最新已收盘 H1 K 线，要求 $\text{H1\_ATR}(14) / \text{Close} \times 10000 \ge 28.0\text{ bps}$。
   - 若开启可选 `EnableH1TrendFilter`（默认 `false`），额外要求已收盘 `H1 EMA(20)` 与 `H1 EMA(50)` 方向与亚盘动量一致。
3. **固定开盘窗口入场**:
   - 在 **`EntrySignalHourUtc (7)` 的 M30 柱（`07:00–07:30 UTC`）收盘后**评估（对应 `07:30:00 UTC` 市价开仓）：
   - 计算 $\text{AsiaRetBps} = (C_{\text{asia}} - O_{00}) / O_{00} \times 10000$：
     - $\text{AsiaRetBps} \ge +25.0$ → 做多（OpenLong）
     - $\text{AsiaRetBps} \le -25.0$ → 做空（OpenShort）
   - 每个 UTC 自然日最多触发一次交易（重启时自动回放当日已收盘 M30 K 线及历史订单以防重复开仓）。

## 3. 出场规则
- **初始止损**: `StopLossAtrMult (2.0) × M30_ATR(14)`（提交订单后立即 `ModifyPosition(..., ProtectionType.Absolute)` 校验绝对价格止损止盈）。
- **初始止盈**: `TakeProfitAtrMult (2.5) × M30_ATR(14)`。
- **欧盘尾盘强平（EOD）与时间止损**: 当后续已收盘 M30 柱小时数达到 `EodExitHourUtc (16)`（即 `16:00–16:30 UTC` K 线收盘时，`16:30 UTC`），或持仓超过 `MaxHoldBars (24)` 根 K 线时主动市价平仓了结。

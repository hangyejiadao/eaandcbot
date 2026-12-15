# GoldAsiaMomentumBot 风控模型说明

## 1. 仓位定标与硬性隔离
- **固定风险以损定仓**: 每笔交易按 `Account.Equity × RiskPerTradePercent (0.50%) / 100` 计算容许最大亏损金额，使用 `Symbol.VolumeForFixedRisk(riskAmount, stopPips, RoundingMode.Down)` 向下取整并校验 `Symbol.AmountRisked` 误差不超过设定风险上限 `110% + 0.05`。
- **绝对禁止机制**: 无马丁格尔、无网格、无逆势加仓，强制单笔净止损保护；若下单后止损设置失败且无保护位，立即执行安全平仓。
- **隔离边界**: 所有持仓扫描、平仓与日内盈亏统计均严格限定 `Label == BotLabel` (`EAHubs.GoldAsiaMomentum.v1`) 且 `SymbolName == Symbol.Name`。

## 2. 盘前执行门禁（OrderRiskGate）
1. **点差过滤**: `(Symbol.Ask - Symbol.Bid) / Symbol.PipSize <= MaxSpreadPips`（默认 `6.5` pips；当 XAUUSD `PipSize = 0.10` 时对应 `$0.65` 点差上限）。
2. **持仓与频率上限**: 同品种本策略同时持仓不超过 `MaxPositions (1)`，且单日仅允许入场一次（含重启后通过 `History` + `Positions` 恢复状态）。
3. **日内亏损熔断**: 当日已实现净亏损触及 `-DayStartEquity × DailyMaxLossPercent (2.5%) / 100` 时停止当日开仓。
4. **连亏熔断**: 当日连续亏损笔数达到 `MaxConsecutiveLosses (4)` 时停止当日新开仓。
5. **保证金水平下限**: 在存在已用保证金时要求 `Account.MarginLevel >= MinMarginLevelPercent (200%)`。
6. **执行异常断路器**: 连续下单/平仓失败达到 `MaxConsecutiveTradeErrors (3)` 次或遇到 `NoMoney`/`MarketClosed`/`TechnicalError`/`Disconnected` 时激活执行安全锁直至人工重启检查。

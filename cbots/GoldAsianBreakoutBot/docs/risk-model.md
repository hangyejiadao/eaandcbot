# GoldAsianBreakoutBot 风险控制模型说明

## 1. 目标与边界

本文件说明 `GoldAsianBreakoutBot` 在下单前、成交后与盘中生命周期内的强制风控约束，确保不存在无止损裸奔、马丁加仓或跨策略误操作。

## 2. 仓位与标签隔离

- 所有查询、开仓、改单与平仓均严格限定 `Position.Label == Settings.Label && Position.SymbolName == Robot.SymbolName`。
- 禁止对人工单或其他 cBot 仓位执行任何操作。

## 3. 以损定仓与标准化校验

1. 目标单笔风险金额：`RiskAmount = Account.Equity * RiskPerTradePercent / 100.0`（默认 `0.50%`）。
2. 依据箱体止损距离换算 pip：`stopLossPips = (0.65 * BoxRange) / Symbol.PipSize`。
3. 通过 `Symbol.VolumeForFixedRisk(RiskAmount, stopLossPips, RoundingMode.Down)` 与 `Symbol.NormalizeVolumeInUnits(..., RoundingMode.Down)` 向下取整合法手数。
4. 校验标准化后的实际风险 `Symbol.AmountRisked(volume, stopLossPips)` 不超过允许风险 `1.10 * RiskAmount + 0.05`，防止最小手数放大单笔风险。

## 4. 前置门禁与熔断机制

- **点差过滤**：`(Symbol.Ask - Symbol.Bid) / Symbol.PipSize <= MaxSpreadPips`（默认 `6.5 pip`）。
- **日内最大亏损熔断**：基于 UTC 自然日重建并累计当日已实现净盈亏，跌破 `-DailyMaxLossPercent%`（默认 `-2.0%`）后当日禁止开新仓。
- **连续亏损熔断**：日内连续亏损达到 `MaxConsecutiveLosses`（默认 `4` 笔）后停止当日开新仓。
- **保证金检查**：已有持仓占用保证金时，要求 `Account.MarginLevel >= MinMarginLevelPercent`（默认 `200%`）。
- **执行保护锁**：连续下单/平仓错误达到 `MaxConsecutiveTradeErrors`（默认 `3` 次），或触发 `NoMoney` / `MarketClosed` / `TechnicalError` / `Disconnected` 错误码时立即锁定新开仓。

## 5. 成交后保护校验

市价单成交后立即使用 `ModifyPosition(pos, actualSl, actualTp, ProtectionType.Absolute)` 按实际成交价锚定精确 SL/TP；若修改失败且仓位缺失止损，则立即执行保护性市价平仓。

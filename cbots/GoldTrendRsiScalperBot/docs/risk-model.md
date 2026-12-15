# GoldTrendRsiScalperBot 风险控制模型说明

## 1. 标签与品种隔离

所有查询、开仓、保护价格修改和平仓均严格过滤 `Position.Label == "EAHubs.GoldTrendRsiScalper.v1"` 且 `Position.SymbolName == SymbolName`，绝不触碰 `GoldAsianBreakoutBot` 或其他人工/策略持仓（可与 `GoldAsianBreakoutBot` 在同一账户同品种安全并行）。

## 2. 以损定仓与保证金保护

- 单笔最大风险：`Account.Equity * RiskPerTradePercent / 100.0`（默认 `0.50%`）。
- 使用 `Symbol.VolumeForFixedRisk` 结合 `2.5 × M5_ATR(14)` 的实际止损 pip 距离向下取整手数，并校验 `AmountRisked` 不超过设定风险上限 `1.10x + 0.05`。
- 已有保证金占用时要求 `MarginLevel >= 200%`。

## 3. 点差过滤与熔断机制

- 点差上限：`MaxSpreadPips = 6.5`（约 `$0.65/oz`），确保不触发高点差滑点陷阱。
- 单日最大已实现亏损熔断：`2.0%`。
- 当日最大连续亏损熔断：`4` 笔。
- 连续交易异常锁定：`3` 次失败或致命错误码立即停止新开仓。
- 每笔市价单成交后使用 `ModifyPosition(..., ProtectionType.Absolute)` 锁定绝对 SL/TP，缺失止损立即保护性平仓。

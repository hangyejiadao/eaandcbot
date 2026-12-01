# MacdRsiCrossBot 风控模型说明

## 1. 目标与适用范围

本文档定义 `MacdRsiCrossBot` 在本地、cTrader Cloud 及 Docker 容器无人值守环境中的硬性风控约束。

## 2. 边界与硬性风控项

1. **强制止损**：当 `EnableTrading = true` 时，参数校验强制要求 `UseAtrStopLoss = true` 且 `AtrStopMultiplier > 0`；开仓前若 ATR 无效则取消下单，禁止无止损裸单。
2. **标签与品种双重隔离**：所有持仓查询和移动止损修改均通过 `Positions.FindAll(BotLabel, SymbolName)` 过滤，绝不操作人工或其他策略仓位。
3. **最大持仓上限**：默认 `MaxPositions = 1`，持仓数达到上限时跳过新信号。
4. **点差过滤**：默认 `MaxSpreadPips = 5.0`，下单前实时检查 `(Ask - Bid) / PipSize <= MaxSpreadPips`。
5. **滑点控制**：`MaxSlippagePips > 0` 时调用 `ExecuteMarketRangeOrder` 限制成交滑点。
6. **手数合规化**：通过 `Symbol.QuantityToVolumeInUnits` 与 `Symbol.NormalizeVolumeInUnits(..., RoundingMode.Down)` 规范化并校验最小/最大交易量边界。
7. **连续失败与严重错误熔断**：
   - 连续下单失败达到 3 次时自动锁定新开仓（`_executionLocked = true`）。
   - `OnError` 捕获 `NoMoney`、`BadVolume`、`TechnicalError` 时立即锁定新开仓并输出告警日志，避免 Docker 容器在异常状态下循环发单。
8. **容器运行安全边界**：
   - 默认 `EnableTrading = false`、`AccessRights.None`。
   - 账号密码通过只读 Docker Secret 挂载，不进入代码、镜像或日志。

## 3. 参数校验清单

启动阶段 `MacdRsiCrossSettings.Validate()` 自动拦截以下非法配置并调用 `Stop()`：

- `RsiPeriod <= 0` 或不满足 `0 < OversoldLevel < OverboughtLevel < 100`。
- 不满足 `0 < MacdFastPeriod < MacdSlowPeriod` 或 `MacdSignalPeriod <= 0`。
- `LotSize <= 0`、`MaxSlippagePips < 0`、`MaxSpreadPips < 0`、`MaxPositions < 1`、`BotLabel` 为空。
- `EnableTrading && !UseAtrStopLoss`。
- 启用移动止损时三档触发金额未严格递增、锁利金额为负/未递增或锁利金额大于等于对应触发金额。

## 4. 验收门禁与已知限制

- 所有校验规则均由 `ProtectionAndTrailingTests` 自动化单测覆盖。
- 本版本未内置单日最大亏损百分比熔断（沿用原 MQL5 策略模型）；若实盘多实例运行，请在账户层与容器监控层额外设置总净值告警。

## 5. 风险声明

任何程序化风控均无法消除市场跳空、流动性枯竭、断网或服务器故障带来的滑点与超额亏损风险。实盘前必须先在模拟账户完成完整周期验证。

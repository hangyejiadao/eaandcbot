# Changelog

## [1.0.0] - 2026-12-15
### Added
- 新增黄金跨时段动量延续 cBot **GoldAsiaMomentumBot**（Cycle 3 成果，默认推荐运行周期 **`XAUUSD m30`**）。
- 实现纯 C# 核心库 `GoldAsiaMomentumBot.Core`，包含 `GoldAsiaMomentumEngine`、`MomentumIndicators`、`GoldAsiaMomentumSettings` 与 `AsiaMomHistoricalBacktestRunner`。
- 实现前置风控门禁 `OrderRiskGate`（实盘点差过滤、固定 `0.50%` 权益以损定仓、单日亏损熔断、连亏保护、保证金下限检查）、订单执行器 `OrderExecutionService`（含 `ProtectionType.Absolute` 校验及断路锁）、多周期只读已收盘 K 线适配 `MultiTimeFrameAsiaMomFeed`（支持启动早盘状态回放防重单）。
- 添加 `GoldAsiaMomentumBot.Tests` 共 `11` 项 xUnit 测试，覆盖参数验证、状态机重启动恢复及 2026 MT5 + 4 年 DecodeGlobal M30 与 Python 研究端 `0.00R` 误差对账。
- 提供预设文件 `presets/GoldAsiaMomentumBot-XAUUSD-M30.cbotset` 及完整策略与风控文档。

# Changelog

## v1.0.0 (2026-12-15)

- 完成 10 轮黄金短线与剥头皮多因子挖掘（覆盖 M1/M5/M15 周期、45+ 原始因子与 10+ 策略族）。
- 落地 `GoldAsianBreakoutBot`（`TimeZones.UTC`, `AccessRights.None`），默认推荐运行周期 `Minute15 (M15)`，默认参数基于参数高原中心与 1H ATR 波动率门控（`MinH1AtrBps = 28.0`、`SL = 0.65x`、`TP = 1.15x`、`EOD = 16:00 UTC`）。
- 补全 `GoldAsianBreakoutBot.Core` 状态机、`OrderRiskGate` 以损定仓与日内熔断、`OrderExecutionService` 订单执行与标签隔离、以及 10/10 通过的 xUnit 单元测试与 C# 1:1 历史回测一致性测试。

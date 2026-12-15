# Changelog

## v1.0.0 (2026-12-15)

- 完成 Cycle 2（第 11–14 轮）黄金短线与剥头皮新因子挖掘（测试日内锚定 VWAP、美盘/COMEX ORB、假突破反转、H1 趋势对齐剥头皮、VSA 吸筹影线等 460+ 组合）。
- 落地 `GoldTrendRsiScalperBot`（`TimeZones.UTC`, `AccessRights.None`），默认周期 `Minute5 (M5)`，默认规则：`H1 EMA(20/50)` 趋势对齐 + `H1 ATR >= 25 bps` + `09–11 & 14–16 UTC` + `M5 RSI(5) <= 17 / >= 83` + `SL=2.5 ATR, TP=1.5 ATR, MaxHold=6 根 M5`。
- 通过 Release 构建、`Validate-CBotStandards.ps1` 门禁以及 7/7 xUnit 与 65,580 根 M5 C# 1:1 历史回测校验。

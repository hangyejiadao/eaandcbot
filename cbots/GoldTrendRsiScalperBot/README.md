# GoldTrendRsiScalperBot

## 目标

基于 Cycle 2（第 11–14 轮）黄金（`XAUUSD`）短线剥头皮因子挖掘结果，落地一套与第一轮 `GoldAsianBreakoutBot` **日收益近零相关（`r = +0.0455`）** 的高频 M5 剥头皮 cBot（`GoldTrendRsiScalperBot v1.0.0`），实现“1H 顺势结构 + 流动性高峰窗口 + M5 RSI(5) 回调快进快出（最长持仓 30 分钟）”。

## 适用范围与默认运行周期

- **适用平台**：cTrader Algo（C# / .NET 6，`cTrader.Automate 1.0.21`）。
- **核心交易品种**：`XAUUSD`（黄金兑美元）。
- **默认推荐运行周期**：**`Minute5`（5 分钟，M5）**。
  - 经过参数高原（21/27 组邻域通过）、1.5x 成本压测、Top-5 极值剔除、6/6 双月 Walk-Forward、M1 逐分钟盘内路径审计（`82/82` 一致）与 cTrader M5 抽样验证，**`M5`** 在 30 分钟持仓窗口内实现了稳定高频正期望与更低回撤。
- **时间基准**：`TimeZones.UTC`。
- **权限声明**：`AccessRights.None`。

## 边界

- 仅管理 `Label == "EAHubs.GoldTrendRsiScalper.v1"` 且 `SymbolName` 相同的订单与持仓。
- 不使用马丁、网格、亏损加仓或无止损逻辑。
- 全部 M5 RSI(5)/ATR(14) 与 H1 EMA(20/50)/ATR(14) 均严格基于**已收盘 K 线**计算，绝不读取未收盘柱子，不混用跨周期下标。
- 停止 cBot 实例时不会自动强平存量持仓。

## 编译与测试

```powershell
# 编译 Release 并自动运行 Validate-CBotStandards.ps1 规范门禁
dotnet build .\GoldTrendRsiScalperBot.sln -c Release

# 运行全部单元测试与 65,580 根 M5 K 线 C# 1:1 历史回测校验
dotnet test .\GoldTrendRsiScalperBot.Tests\GoldTrendRsiScalperBot.Tests.csproj -c Release
```

默认参数预设文件：`presets/GoldTrendRsiScalperBot-XAUUSD-M5.cbotset`。

## 默认参数表

| 分组 | 参数显示名 | 属性名 | 默认值 | 单位/范围 | 说明 |
| --- | --- | --- | ---: | --- | --- |
| 信号参数 | M5 RSI周期(根) | `RsiPeriod` | `5` | M5 K 线 `[2, 50]` | 短周期 Wilder RSI 周期 |
| 信号参数 | RSI 超卖阈值 | `OversoldLevel` | `17.0` | `[1.0, 49.0]` | H1 多头趋势下 `RSI <= 17` 做多 |
| 信号参数 | RSI 超买阈值 | `OverboughtLevel` | `83.0` | `[51.0, 99.0]` | H1 空头趋势下 `RSI >= 83` 做空 |
| 信号参数 | M5 ATR周期(根) | `M5AtrPeriod` | `14` | M5 K 线 `[2, 200]` | 用于止盈止损自适应缩放 |
| 趋势与波动率过滤 | 1H快线EMA周期(根) | `H1FastEmaPeriod` | `20` | H1 K 线 `[2, 200]` | 已收盘 H1 快线 EMA |
| 趋势与波动率过滤 | 1H慢线EMA周期(根) | `H1SlowEmaPeriod` | `50` | H1 K 线 `[5, 500]` | 已收盘 H1 慢线 EMA |
| 趋势与波动率过滤 | 启用1H波动率门控 | `EnableH1VolGate` | `true` | 布尔 | 过滤低波动率盘整磨损期 |
| 趋势与波动率过滤 | 1H ATR周期(根) | `H1AtrPeriod` | `14` | H1 K 线 `[2, 200]` | 已收盘 H1 Wilder ATR 周期 |
| 趋势与波动率过滤 | 1H最小ATR波动率(基点) | `MinH1AtrBps` | `25.0` | bps `[0.0, 200.0]` | 仅 `H1_ATR/Close*10000 >= 25` 开仓 |
| 交易时段 | 时段1开始小时(UTC) | `Session1StartHourUtc` | `9` | UTC `[0, 23]` | 伦敦早盘反抽窗口起点 |
| 交易时段 | 时段1结束小时(UTC) | `Session1EndHourUtc` | `11` | UTC `[0, 23]` | 伦敦早盘反抽窗口终点（含） |
| 交易时段 | 时段2开始小时(UTC) | `Session2StartHourUtc` | `14` | UTC `[0, 23]` | 美盘中段反抽窗口起点 |
| 交易时段 | 时段2结束小时(UTC) | `Session2EndHourUtc` | `16` | UTC `[0, 23]` | 美盘中段反抽窗口终点（含） |
| 止盈止损 | 止损距离(ATR倍数) | `StopLossAtrMult` | `2.5` | 倍 `[0.5, 10.0]` | 宽止损防微结构插针扫损 |
| 止盈止损 | 止盈距离(ATR倍数) | `TakeProfitAtrMult` | `1.5` | 倍 `[0.3, 10.0]` | 短均值回归目标止盈 |
| 止盈止损 | 最大持仓K线数(根) | `MaxHoldBars` | `6` | 根 `[1, 120]` | 最长持仓 6 根 M5（30 分钟时间止损） |
| 止盈止损 | 平仓后冷却K线数(根) | `CooldownBars` | `1` | 根 `[0, 50]` | 平仓后至少冷却 1 根 M5 |
| 交易与风控 | 启用实际下单 | `EnableTrading` | `true` | 布尔 | 关闭时仅输出信号日志 |
| 交易与风控 | 单笔风险百分比(%) | `RiskPerTradePercent` | `0.50` | `%` `(0, 2.0]` | 按止损距离以损定仓 |
| 交易与风控 | 最大同时持仓数(笔) | `MaxPositions` | `1` | 笔 `[1, 3]` | 同标签同品种最大持仓 |
| 交易与风控 | 最大允许点差(pip) | `MaxSpreadPips` | `6.5` | pip `(0, 200]` | 超过上限不开仓 |
| 交易与风控 | 单日最大亏损百分比(%) | `DailyMaxLossPercent` | `2.0` | `%` `(0, 20.0]` | 日内亏损熔断上限 |
| 交易与风控 | 最大连续亏损笔数(笔) | `MaxConsecutiveLosses` | `4` | 笔 `[1, 50]` | 连亏停盘熔断门槛 |
| 交易与风控 | 最低保证金水平百分比(%) | `MinMarginLevelPercent` | `200.0` | `%` `>= 0` | 保证金安全门禁 |
| 交易与风控 | 最大连续交易错误数(次) | `MaxConsecutiveTradeErrors` | `3` | 次 `[1, 50]` | 连续异常锁定阈值 |
| 交易与风控 | 策略持仓标签 | `BotLabel` | `EAHubs.GoldTrendRsiScalper.v1` | 字符串 | 策略订单/持仓隔离标签 |

## 回测与验证摘要

- **Release 构建与规范检查**：`dotnet build -c Release` 通过 `Validate-CBotStandards.ps1`，0 警告 0 错误，生成 `GoldTrendRsiScalperBot.algo`。
- **xUnit 与 65,580 根 M5 C# 1:1 复核**：`dotnet test` 7/7 全部通过，全样本跑出 `N=265, WR=62.3%, PF=1.426, ExpR=+0.0809, TotalR=+21.45R, MaxDD=4.17R`。
- **Python 全维度审计（`2026.01.12–2026.12.15` M5 65,580 根）**：
  - IS（`2026.01–07`）：`N=157, PF=1.437, E=+0.0882R, WR=63.1%, Sh=2.66`；OOS（`2026.08–12`）：`N=113, PF=1.329, E=+0.0606R, WR=59.3%, Sh=2.13, DD=2.53R`。
  - Top-5 极值剔除后：IS `+0.0718R`，OOS `+0.0373R`；双月滚动 Walk-Forward **6/6 全部为正**。
  - M1 逐分钟盘内精度审计（`N=82`）：M5 与 M1 精确路径出场原因一致率 **`82/82 (100%)`**。
  - cTrader `XAUUSD M5` 实盘历史抽样（`3,997` 根）：`N=9, WR=88.9%, E=+0.2918R`。
  - 与第一轮 `GoldAsianBreakoutBot` 组合：日收益相关性仅 `+0.0455`，组合 OOS 夏普从 `3.21` 提升至 `3.90`（PF `1.57`）。

详细研究与压测数据见 [backtests/factor-mining-and-backtest-report.md](backtests/factor-mining-and-backtest-report.md)。

## 已知限制

- 剥头皮策略对点差、滑点与执行延迟高度敏感。当模拟成本倍增至 MT5 点差的 `2.0x`（相当于单边点差+佣金接近 `$0.80/oz`）时，OOS 期望降至 `-0.0095R`（1.5x 成本仍为 `+0.0256R`）。因此在 cTrader 上运行应优先选择低点差 ECN/Raw 账户（实测 `XAUUSD` 点差约 `$0.12–$0.16`），并保持 `MaxSpreadPips <= 6.5`。
- 当前 M5 分钟级历史回测覆盖 2026 全年（65,580 根 M5）与 2026.09–12 M1 逐分钟复核；2022–2025 多年历史 M5 数据尚未获取，故引入了 `H1 ATR >= 25 bps` 门控在低波期自动空仓，跨多年 M5 表现仍需后续补充数据或模拟盘验证。
- 尚未运行需个人 cTID 与密码文件的原生 `ctrader-cli.exe backtest`。

## 风险声明

自动化剥头皮不保证未来盈利，历史回测不代表实盘表现。请先在 cTrader 回测与模拟盘观察后再谨慎评估风险。

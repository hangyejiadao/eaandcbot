# GoldAsiaMomentumBot（黄金 M30 亚盘动量延续策略）

> 第 3 轮（Cycle 3）黄金短线多因子挖掘最终落地策略 —— 与 Cycle 1 (`GoldAsianBreakoutBot`, M15) 及 Cycle 2 (`GoldTrendRsiScalperBot`, M5) 共同构成低相关三引擎日内黄金组合。

## 核心特点与默认运行周期
- **默认交易品种**: `XAUUSD`
- **默认推荐运行周期**: **`m30`（30 分钟，M30）**
- **时区**: 严格按 `UTC+0`（`TimeZones.UTC`）划分交易时段，不随冬夏令时漂移。
- **核心边缘来源**: 当高波动宏观背景下（`H1 ATR(14) >= 28 bps`），亚洲时段 `00:00–07:00 UTC` 形成 $\ge 25\text{ bps}$ 净方向动量时，在伦敦早盘衔接窗口 `07:30 UTC` 顺势跟进捕捉日内主延续波段，并于 `16:30 UTC` 欧盘尾盘或触发 `2.0 × ATR` 止损 / `2.5 × ATR` 止盈时了结。

## 实盘推荐默认参数（预设已内置）
完整参数可直接加载 [presets/GoldAsiaMomentumBot-XAUUSD-M30.cbotset](./presets/GoldAsiaMomentumBot-XAUUSD-M30.cbotset)：

| 参数分组 | 参数显示名（属性名） | 默认值 | 说明 |
| :--- | :--- | :--- | :--- |
| 信号参数 | 亚盘开始/结束小时(UTC) (`AsiaStartHourUtc`/`AsiaEndHourUtc`) | `0` / `6` | 统计 `00:00–07:00 UTC` 亚洲时段涨幅 |
| 信号参数 | 入场评估小时(UTC) (`EntrySignalHourUtc`) | `7` | `07:00–07:30` K 线收盘（`07:30 UTC`）触发 |
| 信号参数 | 最小亚盘动量(基点) (`MinAsiaReturnBps`) | `25.0` | 触发顺势做多/做空的最小净涨跌幅 |
| 信号参数 | M30 ATR周期(根) (`M30AtrPeriod`) | `14` | Wilder ATR 波动率自适应标尺 |
| 趋势与波动率过滤 | 启用1H波动率门控 (`EnableH1VolGate`) / 最小ATR (`MinH1AtrBps`) | `true` / `28.0` | 过滤低波震荡日 |
| 趋势与波动率过滤 | 启用1H趋势过滤 (`EnableH1TrendFilter`) / EMA (`20/50`) | `false` / `20, 50` | 默认关闭以保留更高交易频次 |
| 止盈止损 | 止损 / 止盈倍数 (`StopLossAtrMult`/`TakeProfitAtrMult`) | `2.0` / `2.5` | 固定 `1.25:1` 盈亏比绝对止损止盈 |
| 止盈止损 | 尾盘强平小时(UTC) (`EodExitHourUtc`) / 最大持仓 (`MaxHoldBars`) | `16` / `24` | `16:30 UTC` 或最多 24 根 M30 平仓 |
| 交易与风控 | 单笔风险 / 点差上限 / 日亏损熔断 / 连亏 / 标签 | `0.50%` / `6.5 pip` / `2.5%` / `4笔` | 固定风险定仓，唯一 `Label` 隔离 |

## 构建与测试
```powershell
dotnet build cbots/GoldAsiaMomentumBot/GoldAsiaMomentumBot.sln -c Release
dotnet test cbots/GoldAsiaMomentumBot/GoldAsiaMomentumBot.sln -c Release --no-build
```
- 构建自动执行 `Validate-CBotStandards.ps1` 并生成 `GoldAsiaMomentumBot.algo`。
- 详情见 [strategy-spec.md](./docs/strategy-spec.md)、[risk-model.md](./docs/risk-model.md) 与 [factor-mining-and-backtest-report.md](./backtests/factor-mining-and-backtest-report.md)。

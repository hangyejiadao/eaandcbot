# GoldAsianBreakoutBot

## 目标

基于多轮黄金（`XAUUSD`）短线与剥头皮量化因子挖掘及样本内外回测筛选，实现一个可编译、可审计、具备严格风控的 cTrader Algo 日内短线突破 cBot（`GoldAsianBreakoutBot v1.0.0`）。

## 适用范围与默认运行周期

- **适用平台**：cTrader Algo（C# / .NET 6，`cTrader.Automate 1.0.21`）。
- **核心交易品种**：`XAUUSD`（黄金兑美元）。
- **默认推荐运行周期**：**`Minute15`（15 分钟，M15）**。
  - **为什么选择 M15 而非 M1 / M5**：在真实点差、往返佣金（70 USD/百万名义金额）与保守滑点下，M1 全部 14 类剥头皮规则均被点差吞噬（净期望 -0.10R 至 -0.41R）；M5 在 2026 OOS 上剔除前 5 笔盈利后期望跌至 +0.0018R；而 **M15** 收盘突破在 2026 样本内外、6 个双月滚动 Walk-Forward、2 倍成本压测、M1 逐分钟路径审计（57/57 一致）及 2022–2026 四年跨期验证上全部保持显著正期望。
- **时间基准**：`TimeZones.UTC`（不依赖经纪商服务器夏令时偏移）。
- **权限声明**：`AccessRights.None`。

## 边界

- 仅管理 `Label == "EAHubs.GoldAsianBreakout.v1"` 且 `SymbolName` 相同的订单与持仓。
- 不使用马丁、网格、亏损加仓或无止损逻辑。
- 所有信号、箱体统计、1H ATR 波动率门控及日内强平均基于**已收盘 K 线**（`OnBarClosed()`），不使用未收盘 K 线或未来数据。
- 1H ATR 门控通过 `MarketData.GetBars(TimeFrame.Hour)` 按收盘时间边界 `OpenTime + 1h <= ChartBarCloseUtc` 提取已收盘 1H K 线，不混用跨周期索引。
- 停止 cBot 实例时不会自动强平存量持仓。

## 编译与测试

```powershell
# 编译 Release 并自动运行 Validate-CBotStandards.ps1 规范门禁
dotnet build .\GoldAsianBreakoutBot.sln -c Release

# 运行全部单元测试与 C# 历史回测一致性验证
dotnet test .\GoldAsianBreakoutBot.Tests\GoldAsianBreakoutBot.Tests.csproj -c Release
```

默认参数预设文件位于：`presets/GoldAsianBreakoutBot-XAUUSD-M15.cbotset`。

## 默认参数表

| 分组 | 参数显示名 | 属性名 | 默认值 | 单位/范围 | 说明 |
| --- | --- | --- | ---: | --- | --- |
| 箱体与时段 | 亚盘箱体开始小时(UTC) | `BoxStartHourUtc` | `0` | UTC 小时 `[0, 23]` | 亚盘箱体统计起点（含） |
| 箱体与时段 | 亚盘箱体结束小时(UTC) | `BoxEndHourUtc` | `5` | UTC 小时 `[0, 23]` | 统计 00:00–05:59 UTC 高低点 |
| 箱体与时段 | 突破入场开始小时(UTC) | `EntryStartHourUtc` | `6` | UTC 小时 `[0, 23]` | 必须大于 `BoxEndHourUtc` |
| 箱体与时段 | 突破入场结束小时(UTC) | `EntryEndHourUtc` | `15` | UTC 小时 `[0, 23]` | 覆盖 06:00–15:59 UTC 欧盘至美盘窗口 |
| 箱体与时段 | 启用日内定时强平 | `EnableEodClose` | `true` | 布尔 | 到点未触及 SL/TP 时收盘平仓 |
| 箱体与时段 | 日内强平小时(UTC) | `EodCloseHourUtc` | `16` | UTC 小时 `[0, 23]` | 必须大于 `EntryEndHourUtc` |
| 箱体与时段 | 最小箱体振幅(基点) | `MinBoxRangeBps` | `18.0` | bps `[1.0, 200.0]` | 过滤亚盘死水窄幅震荡日 |
| 箱体与时段 | 最大箱体振幅(基点) | `MaxBoxRangeBps` | `220.0` | bps `[20.0, 1000.0]` | 过滤极端跳空或突发事件日 |
| 波动率过滤 | 启用1H波动率门控 | `EnableH1VolGate` | `true` | 布尔 | 过滤 2022–2023 低波震荡损耗期 |
| 波动率过滤 | 1H ATR周期(根) | `H1AtrPeriod` | `14` | H1 K 线 `[2, 200]` | 1 小时 Wilder ATR 周期 |
| 波动率过滤 | 1H最小ATR波动率(基点) | `MinH1AtrBps` | `28.0` | bps `[0.0, 200.0]` | 仅当 `H1_ATR / Close * 10000 >= 28` 允许突破 |
| 止盈止损 | 止损箱体倍数(倍) | `StopLossBoxRatio` | `0.65` | 倍 `[0.2, 5.0]` | `SL = 0.65 × AsiaRange` |
| 止盈止损 | 止盈箱体倍数(倍) | `TakeProfitBoxRatio` | `1.15` | 倍 `[0.2, 10.0]` | `TP = 1.15 × AsiaRange` |
| 交易与风控 | 每日最大开仓次数(笔) | `MaxTradesPerDay` | `1` | 笔 `[1, 5]` | 每个 UTC 自然日最多开仓次数 |
| 交易与风控 | 启用实际下单 | `EnableTrading` | `true` | 布尔 | 关闭时仅打印信号日志，不发实盘单 |
| 交易与风控 | 单笔风险百分比(%) | `RiskPerTradePercent` | `0.50` | `%` `(0, 2.0]` | 按账户净值与止损距离以损定仓 |
| 交易与风控 | 最大同时持仓数(笔) | `MaxPositions` | `1` | 笔 `[1, 3]` | 同标签同品种最大持仓上限 |
| 交易与风控 | 最大允许点差(pip) | `MaxSpreadPips` | `6.5` | pip `(0, 200]` | XAUUSD 上 `6.5 pip = $0.65` |
| 交易与风控 | 单日最大亏损百分比(%) | `DailyMaxLossPercent` | `2.0` | `%` `(0, 20.0]` | 触发日内熔断阈值 |
| 交易与风控 | 最大连续亏损笔数(笔) | `MaxConsecutiveLosses` | `4` | 笔 `[1, 50]` | 日内连亏达到上限后暂停开仓 |
| 交易与风控 | 最低保证金水平百分比(%) | `MinMarginLevelPercent` | `200.0` | `%` `>= 0` | 已用保证金时开仓最低保证金比例 |
| 交易与风控 | 最大连续交易错误数(次) | `MaxConsecutiveTradeErrors` | `3` | 次 `[1, 50]` | 连续下单失败达到上限后激活保护锁 |
| 交易与风控 | 策略持仓标签 | `BotLabel` | `EAHubs.GoldAsianBreakout.v1` | 字符串 | 策略订单/持仓隔离标识 |

## 验证门禁与回测摘要

1. **规范与编译门禁**：`dotnet build -c Release` 通过（含 `Validate-CBotStandards.ps1` 强制检查），0 警告 0 错误，生成 `GoldAsianBreakoutBot.algo`。
2. **单元测试与 C# 1:1 历史回测校验**：`dotnet test` 10/10 全部通过：
   - **2026 MT5 XAUUSD M15（21,871 根）**：`N=196` 笔，胜率 `57.1%`，PF `1.679`，净期望 `+0.2311R`（IS `+0.2344R` / OOS `+0.2262R`），总收益 `+45.30R`，最大回撤 `4.69R`，2 倍成本压测仍保持 PF `1.586`（`+40.38R`），M1 逐分钟盘内路径与 M15 回测结果 `57/57 (100%)` 一致。
   - **2022–2026 四年跨期 M15（99,000 根）**：`N=508` 笔，胜率 `49.2%`，PF `1.249`，净期望 `+0.1013R`，总收益 `+51.45R`（4/5 年份为正，OOS 2025.07–2026.11 PF `1.433`、`+41.75R`）。
   - **cTrader XAUUSD M15 跨经纪商同步验证**：与 MT5 在重叠交易日突破方向 `24/24 (100%)` 一致，单笔净期望 `+0.321R`、胜率 `66.7%`。

详细多轮挖掘对比、被证伪因子列表及稳健性检验见 [backtests/factor-mining-and-backtest-report.md](backtests/factor-mining-and-backtest-report.md)。

## 已知限制

- 当前尚未通过本地 `ctrader-cli.exe` 执行需要用户 cTID 与密码文件的原生 cTrader CLI 历史回测；已完成 `Release` `.algo` 构建与 C# 等价历史回测内核 1:1 复核。上线模拟盘或实盘前，建议在 cTrader Desktop / CLI 中以 `XAUUSD M15` + Tick/M1 数据再跑一遍原生确认。
- 策略依赖 `00:00–05:59 UTC` 亚盘低波蓄势后在欧/美盘突破；若长期处于超低波动率（`H1 ATR < 28 bps`）周期，策略会主动空仓等待，属于设计预期而非故障。
- 市价单成交存在实际滑点，`OrderExecutionService` 会在成交后按实际成交价重新修正绝对 `StopLoss` / `TakeProfit`，若保护失败将强制平仓。

## 风险声明

量化交易与自动化 cBot 不保证未来收益，历史回测表现不代表未来实盘结果。杠杆交易会放大亏损，突发新闻与流动性骤降可能导致止损滑穿。请先在回测与模拟盘充分验证后再谨慎评估小资金运行。

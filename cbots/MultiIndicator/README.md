# MultiIndicator

`MultiIndicator` 是一个 cTrader 自定义指标，用于在可拖拽面板中显示同一品种在多个周期上的多空状态。它只做分析和展示，不下单、不平仓、不改单，也不读取账户敏感信息。

## 适用范围

- 平台：cTrader Algo。
- 类型：Custom Indicator。
- 默认权限：`AccessRights.None`。
- 默认模式：`ClosedBarOnly`。
- 默认周期：M5、M15、H1、H4；Daily 默认关闭。
- 默认指标：MA Trend、MACD、RSI、ADX filter。

## 文件

```text
MultiIndicator/
  MultiIndicator.slnx
  MultiIndicator/
    MultiIndicator.csproj
    MultiIndicator.cs
  README.md
  AGENTS.md
  indicator-development-standard.md
```

本目录已经是一个 C# 指标项目。`MultiIndicator/MultiIndicator.csproj` 使用官方外部 IDE 方式引用 `cTrader.Automate` 包；`MultiIndicator/MultiIndicator.cs` 是指标主体代码。

可选构建方式：

```powershell
cd MultiIndicator
dotnet restore
dotnet build MultiIndicator/MultiIndicator.csproj
```

默认构建只在 `bin/` 下生成 `.algo` 产物，不自动发布到 `Documents\cAlgo`。如需发布到 cTrader 源目录，可执行：

```powershell
dotnet build MultiIndicator/MultiIndicator.csproj -p:AlgoPublish=true
```

如果 NuGet 无法访问，仍可将 `MultiIndicator.cs` 放入 cTrader Algo 的指标项目后执行 Save and build。

## 参数说明

### Display

- `Calculation Mode`：`ClosedBarOnly` 或 `LiveBar`。默认 `ClosedBarOnly`。
- `Show Indicator Details`：显示多头、中性、空头计数。
- `Show Source Time`：显示每个目标周期用于计算的 bar 时间。
- `Table Border Color`：Excel 风格表格边框颜色，默认 `White`。

### Scoring

- `Time Frame Strong Score`：单周期强多/强空阈值，默认 4。
- `Global Strong Score`：全局强多/强空阈值，默认 12。

### Time Frames

每个周期都有三类参数：

- `Use Time Frame N`：是否启用该周期。
- `Time Frame N`：目标周期。
- `Time Frame N Weight`：该周期参与全局评分的权重。

默认权重：

| 周期 | 权重 |
| --- | ---: |
| M5 | 1 |
| M15 | 1 |
| H1 | 2 |
| H4 | 3 |
| Daily | 4 |

### MA Trend

- `Use MA Trend`：是否启用均线趋势。
- `MA Type`：默认 EMA。
- `MA Fast Period`：默认 20。
- `MA Slow Period`：默认 50。
- `MA Weight`：默认 2。
- `MA Neutral Ticks`：快慢均线接近时判为中性的容差。

### MACD

- `Use MACD`：是否启用 MACD。
- `MACD Long Cycle`：默认 26。
- `MACD Short Cycle`：默认 12。
- `MACD Signal Period`：默认 9。
- `MACD Weight`：默认 2。
- `MACD Neutral Ticks`：柱体接近零轴时判为中性的容差。

### RSI

- `Use RSI`：是否启用 RSI。
- `RSI Period`：默认 14。
- `RSI Bull Level`：默认 55。
- `RSI Bear Level`：默认 45。
- `RSI Weight`：默认 1。

### ADX Filter

- `Use ADX Filter`：是否启用 ADX 趋势强度过滤。
- `ADX Period`：默认 14。
- `ADX Min Value`：默认 20。
- `ADX MA Type`：默认 Simple。

ADX 不单独产生多空方向。当 ADX 低于阈值时，该周期方向会被过滤为 `Neutral`，面板中显示 `Weak` 和原始分数。

## 打分规则

内部方向模型：

| 状态 | 分数 |
| --- | ---: |
| StrongBull | +2 |
| Bull | +1 |
| Neutral | 0 |
| Bear | -1 |
| StrongBear | -2 |

指标加权分：

```text
IndicatorWeightedScore = DirectionScore * IndicatorWeight
```

周期分：

```text
TimeFrameScore = Sum(IndicatorWeightedScore)
```

全局分：

```text
GlobalScore = Sum(TimeFrameScore * TimeFrameWeight)
```

若同一周期内同时存在多头和空头指标，面板冲突列显示 `是`，不会隐藏冲突。

## 多周期与重绘边界

- 多周期数据通过 `MarketData.GetBars(TimeFrame)` 获取。
- 当前图表 `Calculate(int index)` 的 `index` 不会直接用于其他周期 `Bars`。
- 指标按当前图表 bar 的 `OpenTime` 对齐目标周期。
- `ClosedBarOnly` 下，只使用目标周期已经确认收盘的 bar。
- `LiveBar` 下，允许使用目标周期当前未收盘 bar，信号可能随实时行情变化。

## UI 显示

面板使用 `Application.Draggables + StackPanel + Grid + Border + TextBlock`。表格采用固定列宽和行高、深色表头、单元格背景、可配置边框颜色，视觉上接近 Excel 表格。面板可拖拽，顶部按钮默认显示 `隐藏`；点击后表格收起，按钮变为 `显示`，再次点击恢复面板。控件只在 `Initialize()` 中创建一次，`Calculate()` 中只在 `IsLastBar` 时更新表格单元格文本、文字颜色和边框颜色。

面板内容包含：

- 品种。
- 当前图表周期。
- 计算模式。
- 每个目标周期的 MA、MACD、RSI、ADX 状态。
- 周期分、周期方向、冲突状态。
- 可选的来源 bar 时间和多/中/空计数。
- 全局方向与全局分。

文字始终显示具体状态；方向状态显示为中文，例如 `强牛`、`牛`、`中性`、`熊`、`强熊`。颜色只用于辅助识别全局方向。

## 验收门禁

需要在 cTrader Algo 中人工执行：

1. 新建或打开 Custom Indicator 项目。
2. 放入 `MultiIndicator.cs`。
3. Save and build，确认无编译错误。
4. 默认参数加载到任一品种图表，确认可拖拽面板显示。
5. 检查 M5、M15、H1、H4 均有状态。
6. 切换品种后确认面板同步更新。
7. 切换当前图表周期后确认多周期信号未发生索引错位。
8. 分别关闭 MA、MACD、RSI，确认周期分同步变化。
9. 测试 `ClosedBarOnly` 与 `LiveBar`，确认实时模式信号可能变化。
10. 点击 `隐藏` 后确认表格收起且按钮变为 `显示`，再次点击后面板恢复。
11. 在深色和浅色主题下检查可读性。

## 已知限制

- 本指标不是交易建议，也不能替代止损、仓位管理和完整交易计划。
- MA 与 MACD 都来自价格序列，信号相关性较高，不能视为完全独立确认。
- ADX 只作为趋势强度过滤器，不判断方向。
- cTrader 本地编译需要在用户机器的 cTrader Algo 中完成。

## 风险声明

多指标多周期显示只能辅助人工判断趋势一致性、冲突和强弱。它不保证盈利，不应单独作为实盘入场、出场或加仓依据。

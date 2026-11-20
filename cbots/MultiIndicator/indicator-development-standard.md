# MultiIndicator 指标标准开发文档

> 项目路径：`./MultiIndicator`
> 
> 适用目标：研发一个 cTrader 自定义指标，用于在图表上汇总显示多个技术指标在多个周期上的多空状态。
>
> 第一版核心指标：均线趋势与 MACD。RSI、ADX、ATR 等可作为辅助模块按需启用，权重和 UI 优先级不应高于核心指标。
>
> 最后校准日期：2026-06-04。API 细节以 cTrader 官方文档为准。

## 1. 文档目标

本文档用于规范 `MultiIndicator` 指标的需求、架构、参数、显示、信号计算、测试、发布和 AI 辅助开发流程。

`MultiIndicator` 的核心职责是：

- 读取当前品种在多个周期上的行情数据。
- 计算多个指标的方向状态。
- 将每个周期、每个指标的多空状态汇总显示在图表上。
- 给出综合方向，例如强多、多、震荡、空、强空。
- 作为人工交易或 cBot 决策的辅助输入。

`MultiIndicator` 不应默认直接下单、平仓或修改订单。指标的职责是分析和显示，交易执行应由人工或独立 cBot 完成。

## 2. 平台与技术选型

| 项目 | 标准 |
| --- | --- |
| 平台 | cTrader Algo |
| 类型 | Custom Indicator |
| 推荐语言 | C# |
| API 命名空间 | `cAlgo.API` |
| 基类 | `Indicator` |
| 入口标记 | `[Indicator(...)]` |
| 默认时区 | `TimeZones.UTC` |
| 默认权限 | `AccessRights.None` |
| 默认显示方式 | Overlay 面板或图表右上角控件 |
| 交易权限 | 禁止默认交易 |

cTrader 自定义指标由 `Indicator` 派生类实现，通常在 `Initialize()` 中初始化数据、指标和 UI，在 `Calculate(int index)` 中按 bar 索引计算输出。指标实例相互独立，同一个指标可以被添加到不同品种、不同周期和不同参数组合的图表上。

## 3. 产品定义

### 3.1 指标定位

`MultiIndicator` 是一个多周期信号看板，不是单一买卖点指标。

它回答的问题是：

```text
当前品种在 M5、M15、H1、H4 等周期上，多个指标整体偏多还是偏空？
```

它不应该回答：

```text
现在一定能不能下单？
```

原因是多指标多周期只能提供方向一致性、趋势强弱和过滤条件，不能代替完整交易系统中的入场、止损、仓位和风控。

### 3.2 典型使用场景

- 趋势跟随交易前确认高低周期是否一致。
- 短线入场前检查大周期方向。
- 手动交易时快速查看多空共振。
- cBot 调用指标输出作为过滤器。
- 多品种扫描系统中的单品种信号模块。

### 3.3 不适用场景

- 高频 scalping 的逐 tick 决策。
- 只凭一个综合分数直接全自动下单。
- 使用未收盘 K 线反复刷新信号作为历史信号展示。
- 将过多指标堆叠后强行拟合历史行情。

## 4. 信号模型

### 4.1 方向枚举

统一使用五态方向模型：

| 状态 | 分值 | 含义 |
| --- | ---: | --- |
| StrongBull | +2 | 强多 |
| Bull | +1 | 偏多 |
| Neutral | 0 | 中性或无效 |
| Bear | -1 | 偏空 |
| StrongBear | -2 | 强空 |

内部代码建议定义：

```csharp
public enum SignalDirection
{
    StrongBear = -2,
    Bear = -1,
    Neutral = 0,
    Bull = 1,
    StrongBull = 2
}
```

`NoData` 建议作为数据状态或显示状态处理，不放入 `SignalDirection`。缺少目标周期数据、指标未初始化或无法完成时间对齐时，方向按 `Neutral`、分数按 0 处理，同时在 `Reason` 或 UI 中标记 `NoData`。

### 4.2 指标级信号

每个指标必须独立输出方向和理由：

```text
IndicatorSignal:
  Name: EMA
  TimeFrame: H1
  Direction: Bull
  Score: +1
  Reason: Close > EMA50 and EMA20 > EMA50
  SourceBarTime: 2026-06-04 12:00 UTC
```

禁止只输出颜色而没有可追溯的计算原因。

### 4.3 周期级信号

同一个周期下，汇总多个指标得出周期方向：

```text
TimeFrameSignal = Sum(IndicatorScore * Weight)
```

建议默认映射：

| 综合分 | 周期方向 |
| ---: | --- |
| >= +4 | 强多 |
| +1 到 +3 | 偏多 |
| 0 | 中性 |
| -1 到 -3 | 偏空 |
| <= -4 | 强空 |

阈值必须参数化，不能硬编码成不可调整常量。

若只启用均线趋势和 MACD，默认权重建议为 `2 + 2`。这样两个核心指标同向时才能达到 `StrongBull` 或 `StrongBear`，单一指标不应默认触发强趋势。若启用 RSI、ADX 等辅助指标，应重新校准强弱阈值，避免辅助指标把核心方向完全覆盖。

### 4.4 全局信号

全局方向由所有启用周期加权汇总：

```text
GlobalScore = Sum(TimeFrameScore * TimeFrameWeight)
```

默认建议：

- 大周期权重大于小周期。
- 小周期反向只降低分数，不应直接推翻大周期趋势。
- 若大周期中性，小周期信号仅作为短线方向，不显示为强趋势。

示例权重：

| 周期 | 权重 |
| --- | ---: |
| M5 | 1 |
| M15 | 1 |
| H1 | 2 |
| H4 | 3 |
| Daily | 4 |

## 5. 指标组合标准

### 5.1 默认指标组

建议第一版优先实现稳定、可解释且和当前目标直接相关的指标：

| 指标 | 类型 | 多空规则示例 |
| --- | --- | --- |
| MA Trend | 核心趋势 | 快均线 > 慢均线且收盘价 > 慢均线为多 |
| MACD | 核心动量/趋势确认 | MACD 线 > Signal 线且 Histogram > 0 为多 |
| RSI | 辅助动量 | RSI > 55 为多，RSI < 45 为空 |
| ADX | 辅助趋势强度 | ADX 仅作为过滤器，不单独决定方向 |
| ATR | 辅助波动 | 只用于风险/状态提示，不单独决定方向 |

默认均线类型建议使用 EMA。若需要 SMA、WMA 等其他均线类型，应通过参数扩展，不要把不同均线同时堆成多个方向指标。

MACD 和均线是主轴，RSI、ADX、ATR 是辅助模块。加入辅助指标时，应同步更新参数、评分规则、UI、测试计划和 README。多指标并不天然提高准确率，过多指标会带来重复计算、信号冲突和过拟合。

### 5.2 指标权重

每个指标都必须有启用开关和权重参数：

```text
UseMaTrend = true
MaType = Exponential
MaFastPeriod = 20
MaSlowPeriod = 50
MaTrendWeight = 2

UseMacd = true
MacdLongCycle = 26
MacdShortCycle = 12
MacdSignalPeriod = 9
MacdWeight = 2

UseRsi = true
RsiPeriod = 14
RsiBullLevel = 55
RsiBearLevel = 45
RsiWeight = 1

UseAdxFilter = true
AdxPeriod = 14
AdxMinValue = 20
```

### 5.3 冲突处理

当指标冲突时，不允许隐藏冲突。UI 必须明确显示：

- 多空数量。
- 中性数量。
- 是否冲突。
- 最终综合方向。

示例：

```text
H1: Bull     +4  MA:+2 MACD:+2 RSI:0 ADX:OK Conflict:No
H1: Neutral   0  MA:+2 MACD:-2 RSI:0 ADX:OK Conflict:Yes
```

### 5.4 MACD 与均线核心规则细化

均线趋势建议规则：

- `StrongBull`：快均线 > 慢均线，收盘价 > 快均线，且快均线斜率向上。
- `Bull`：快均线 > 慢均线，且收盘价 > 慢均线。
- `Neutral`：快慢均线贴近、价格在快慢均线之间，或数据不足。
- `Bear`：快均线 < 慢均线，且收盘价 < 慢均线。
- `StrongBear`：快均线 < 慢均线，收盘价 < 快均线，且快均线斜率向下。

MACD 建议规则：

- `StrongBull`：MACD 线 > Signal 线，Histogram > 0，且 Histogram 继续放大。
- `Bull`：MACD 线 > Signal 线，且 Histogram > 0。
- `Neutral`：MACD 线、Signal 线、Histogram 互相冲突，或接近零轴。
- `Bear`：MACD 线 < Signal 线，且 Histogram < 0。
- `StrongBear`：MACD 线 < Signal 线，Histogram < 0，且 Histogram 继续放大。

均线和 MACD 都来自价格序列，信号相关性较高。评分时不要把它们当作完全独立证据；更合理的解释是“趋势方向”和“动量确认”是否一致。

## 6. 多周期设计

### 6.1 周期配置

第一版建议支持 4 到 6 个周期：

```text
M5, M15, H1, H4, Daily
```

每个周期通过参数启用：

```csharp
[Parameter("Use M5", DefaultValue = true)]
public bool UseM5 { get; set; }

[Parameter("Use H1", DefaultValue = true)]
public bool UseH1 { get; set; }
```

如需更灵活，可使用 `TimeFrame` 类型参数：

```csharp
[Parameter("Time Frame 1", DefaultValue = "Minute5")]
public TimeFrame TimeFrame1 { get; set; }
```

### 6.2 行情数据获取

多周期数据通过 `MarketData.GetBars(timeFrame)` 获取：

```csharp
private Bars _h1Bars;

protected override void Initialize()
{
    _h1Bars = MarketData.GetBars(TimeFrame.Hour);
}
```

如需指定其他品种：

```csharp
var bars = MarketData.GetBars(TimeFrame.Hour, SymbolName);
```

### 6.3 时间对齐

多周期指标最容易出错的地方是索引错位。当前图表的 `index` 不能直接用于其他周期的 `Bars`。

标准做法：

```text
1. 获取当前图表 bar 的 OpenTime。
2. 在目标周期 Bars 中找到不晚于该时间的 bar。
3. 对历史信号展示，优先使用目标周期已收盘 bar。
4. 对实时看板，可以允许显示当前未收盘 bar，但必须标记 Live。
```

实现要求：

- 不允许用当前图表 `index` 直接访问高周期 bars。
- 不允许在历史区域用高周期未收盘值伪装成历史已知值。
- 找不到对应高周期 bar 时输出 `Neutral` 或 `NoData`。

`ClosedBarOnly` 下应使用目标周期下一根 bar 的 `OpenTime` 判断当前目标 bar 是否已经确认。若下一根目标周期 bar 不存在，或下一根 `OpenTime` 晚于当前源时间，应退回上一根已确认 bar。

### 6.4 已收盘与实时模式

必须提供计算模式参数：

| 模式 | 用途 | 风险 |
| --- | --- | --- |
| ClosedBarOnly | 历史展示和保守交易过滤 | 信号慢一根 bar |
| LiveBar | 实时看板 | 当前 bar 可能反复变化 |

默认使用 `ClosedBarOnly`。

## 7. UI 显示标准

### 7.1 显示布局

建议使用表格式面板：

```text
MultiIndicator  EURUSD

TF    MA    MACD  RSI   ADX   Score  Bias        Conflict
M5    Bull  Bull  Flat  OK    +4     StrongBull  No
M15   Bull  Flat  Bull  OK    +3     Bull        No
H1    Bear  Bull  Flat  OK     0     Neutral     Yes
H4    Bull  Bull  Bull  OK    +5     StrongBull  No

Global: Bull +13
Mode: ClosedBarOnly
```

### 7.2 颜色标准

| 状态 | 颜色 |
| --- | --- |
| StrongBull | 深绿 |
| Bull | 绿 |
| Neutral | 灰 |
| Bear | 红 |
| StrongBear | 深红 |
| NoData | 暗灰 |
| Conflict | 黄色或橙色 |

颜色只能辅助理解，不能作为唯一信息。必须同时显示文字或符号。

### 7.3 图表绘制方式

优先级：

1. 默认面板：使用 `Application.Draggables + StackPanel + Grid + Border + TextBlock`，以可拖拽控件形式显示。
2. 可布局表格面板：使用固定列宽、固定行高、深色表头和带边框的单元格 `TextBlock`，按行更新每个周期状态。
3. 复杂可视化：使用 `Canvas`。

第一版建议使用轻量 chart controls 表格面板，不再优先使用 `Chart.DrawStaticText()`。面板控件应在 `Initialize()` 中创建一次，在 `Calculate()` 中只更新单元格文本、文字颜色、边框颜色和状态。面板顶部应提供 `隐藏/显示` 按钮，隐藏时仅保留按钮，点击 `显示` 后恢复完整面板。

面板显示文案要求：

- 方向值使用中文：`强牛`、`牛`、`中性`、`熊`、`强熊`。
- 冲突值使用中文：`是`、`否`。
- 无数据值使用中文：`无数据`。

### 7.4 刷新频率

UI 不应在每个历史 index 上重复绘制大量对象。

标准：

- 历史输出用 `IndicatorDataSeries`。
- 看板 UI 只在 `IsLastBar` 时更新。
- `Chart.DrawText()` 绘制历史标记时必须限制数量，例如最近 300 根 bar。
- 绘制对象名称必须稳定，避免无限创建对象。

## 8. 参数标准

### 8.1 基础参数

```text
DisplayMode:
  Panel
  StaticText
  HistoryMarks

CalculationMode:
  ClosedBarOnly
  LiveBar

ShowGlobalBias:
  true / false

ShowIndicatorDetails:
  true / false

TableBorderColor:
  White

TableStyle:
  ExcelLike

MaxHistoryMarks:
  300
```

### 8.2 周期参数

```text
UseTimeFrame1 = true
TimeFrame1 = Minute5
TimeFrame1Weight = 1

UseTimeFrame2 = true
TimeFrame2 = Minute15
TimeFrame2Weight = 1

UseTimeFrame3 = true
TimeFrame3 = Hour
TimeFrame3Weight = 2

UseTimeFrame4 = true
TimeFrame4 = Hour4
TimeFrame4Weight = 3
```

### 8.3 指标参数

```text
UseMaTrend = true
MaType = Exponential
MaFastPeriod = 20
MaSlowPeriod = 50
MaTrendWeight = 2

UseMacd = true
MacdLongCycle = 26
MacdShortCycle = 12
MacdSignalPeriod = 9
MacdWeight = 2
MacdRequireHistogramConfirm = true

UseRsi = true
RsiPeriod = 14
RsiBullLevel = 55
RsiBearLevel = 45
RsiWeight = 1

UseAdxFilter = true
AdxPeriod = 14
AdxMinValue = 20

UseAtrStatus = false
AtrPeriod = 14
```

### 8.4 参数校验

`Initialize()` 中必须校验：

- 至少启用一个周期。
- 至少启用一个方向指标。
- 快均线周期小于慢均线周期。
- MACD 短周期小于长周期，Signal 周期大于 0。
- RSI 多头阈值大于空头阈值。
- 权重大于 0。
- 历史标记数量不超过合理范围。

校验失败时应清晰打印错误，并让指标进入安全空状态。

## 9. 代码架构

### 9.1 推荐分层

```text
MultiIndicator/
  MultiIndicator.cs                 # cTrader 指标主文件
  README.md                         # 用户说明
  indicator-development-standard.md # 本文档
  docs/
    signal-model.md                 # 信号模型细节
    test-plan.md                    # 测试计划
  presets/
    default.cindicatorset           # 可选参数预设
```

### 9.2 核心对象

```text
IndicatorDefinition
  Name
  Enabled
  Weight
  Evaluate(context) -> IndicatorSignal

TimeFrameContext
  TimeFrame
  Bars
  Weight
  IndicatorInstances

IndicatorSignal
  IndicatorName
  TimeFrame
  Direction
  RawScore
  WeightedScore
  Reason
  SourceBarTime

TimeFrameSignal
  TimeFrame
  Signals
  Score
  Direction

GlobalSignal
  TimeFrameSignals
  Score
  Direction
  UpdatedAt
```

### 9.3 计算流程

```text
Initialize()
  校验参数
  创建周期上下文
  为每个周期创建 Bars
  为每个周期创建指标实例
  创建 UI 控件

Calculate(index)
  如果不是 IsLastBar 且不需要历史输出，直接 return
  获取当前图表 bar 时间
  遍历启用周期
    找到目标周期对应 bar
    计算每个启用指标方向
    汇总周期分数
  汇总全局分数
  更新 UI
  写入可选输出序列
```

### 9.4 代码模板

```csharp
using cAlgo.API;
using cAlgo.API.Indicators;
using System.Collections.Generic;

namespace cAlgo
{
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class MultiIndicator : Indicator
    {
        [Parameter("Calculation Mode", DefaultValue = "ClosedBarOnly")]
        public string CalculationMode { get; set; }

        [Parameter("Time Frame 1", DefaultValue = "Minute5")]
        public TimeFrame TimeFrame1 { get; set; }

        [Parameter("Use Time Frame 1", DefaultValue = true)]
        public bool UseTimeFrame1 { get; set; }

        [Parameter("Use MA Trend", DefaultValue = true)]
        public bool UseMaTrend { get; set; }

        [Parameter("MA Fast", DefaultValue = 20, MinValue = 2)]
        public int MaFastPeriod { get; set; }

        [Parameter("MA Slow", DefaultValue = 50, MinValue = 3)]
        public int MaSlowPeriod { get; set; }

        [Parameter("Use MACD", DefaultValue = true)]
        public bool UseMacd { get; set; }

        [Parameter("MACD Long Cycle", DefaultValue = 26, MinValue = 2)]
        public int MacdLongCycle { get; set; }

        [Parameter("MACD Short Cycle", DefaultValue = 12, MinValue = 2)]
        public int MacdShortCycle { get; set; }

        [Parameter("MACD Signal Period", DefaultValue = 9, MinValue = 1)]
        public int MacdSignalPeriod { get; set; }

        private readonly List<TimeFrameContext> _contexts = new List<TimeFrameContext>();
        private ApplicationDraggable _dashboardDraggable;
        private StackPanel _dashboardPanel;
        private StackPanel _dashboardContent;
        private Button _toggleButton;
        private TextBlock _titleText;
        private Grid _dashboardGrid;
        private TextBlock[,] _dashboardCells;
        private bool _isPanelCollapsed;

        protected override void Initialize()
        {
            if (MaFastPeriod >= MaSlowPeriod)
            {
                Print("Invalid parameters: MA Fast must be lower than MA Slow.");
                return;
            }

            if (MacdShortCycle >= MacdLongCycle)
            {
                Print("Invalid parameters: MACD Short Cycle must be lower than MACD Long Cycle.");
                return;
            }

            if (!UseMaTrend && !UseMacd)
            {
                Print("Invalid parameters: at least one indicator must be enabled.");
                return;
            }

            if (UseTimeFrame1)
                _contexts.Add(CreateContext(TimeFrame1));

            CreateDashboardPanel(_contexts.Count);
        }

        public override void Calculate(int index)
        {
            if (!IsLastBar)
                return;

            for (var row = 0; row < _contexts.Count; row++)
            {
                var signal = EvaluateTimeFrame(_contexts[row]);
                UpdateDashboardRow(row + 1, signal);
            }
        }

        private void CreateDashboardPanel(int rowCount)
        {
            _toggleButton = new Button
            {
                Text = "隐藏",
                Width = 64,
                Height = 24
            };
            _toggleButton.Click += args => ToggleDashboardPanel();

            _titleText = new TextBlock
            {
                Text = "MultiIndicator " + SymbolName,
                ForegroundColor = Color.White,
                FontWeight = FontWeight.ExtraBold,
                Margin = 8
            };

            _dashboardGrid = new Grid(rowCount + 1, 7);
            _dashboardCells = new TextBlock[rowCount + 1, 7];
            AddCell(0, 0, "TF", Color.White);
            AddCell(0, 1, "MA", Color.White);
            AddCell(0, 2, "MACD", Color.White);
            AddCell(0, 3, "RSI", Color.White);
            AddCell(0, 4, "ADX", Color.White);
            AddCell(0, 5, "Score", Color.White);
            AddCell(0, 6, "Bias", Color.White);

            _dashboardPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                BackgroundColor = Color.Black,
                Opacity = 0.78,
                Width = 780,
                Margin = 8
            };

            _dashboardPanel.AddChild(_titleText);
            _dashboardPanel.AddChild(_toggleButton);

            _dashboardContent = new StackPanel { Orientation = Orientation.Vertical };
            _dashboardContent.AddChild(_dashboardGrid);
            _dashboardPanel.AddChild(_dashboardContent);

            _dashboardDraggable = Application.Draggables.Add();
            _dashboardDraggable.ShowGrip = true;
            _dashboardDraggable.Child = _dashboardPanel;
        }

        private void ToggleDashboardPanel()
        {
            _isPanelCollapsed = !_isPanelCollapsed;
            _dashboardContent.IsVisible = !_isPanelCollapsed;
            _toggleButton.Text = _isPanelCollapsed ? "显示" : "隐藏";
        }

        private void AddCell(int row, int column, string text, Color color)
        {
            var cell = new TextBlock
            {
                Text = text,
                ForegroundColor = color,
                Width = 80,
                Margin = 3
            };

            _dashboardCells[row, column] = cell;
            _dashboardGrid.AddChild(cell, row, column);
        }

        private void UpdateDashboardRow(int row, TimeFrameSignal signal)
        {
            // 实际实现中按列更新 TF、MA、MACD、RSI、ADX、Score、Bias 等单元格。
            _dashboardCells[row, 0].Text = signal.TimeFrame.ShortName;
            _dashboardCells[row, 5].Text = signal.Score.ToString();
            _dashboardCells[row, 6].Text = signal.Direction.ToString();
        }

        private TimeFrameContext CreateContext(TimeFrame timeFrame)
        {
            var bars = MarketData.GetBars(timeFrame);
            return new TimeFrameContext { TimeFrame = timeFrame, Bars = bars };
        }

        private TimeFrameSignal EvaluateTimeFrame(TimeFrameContext context)
        {
            // 实际实现时必须根据当前图表时间映射到 context.Bars 的正确 index。
            return TimeFrameSignal.Neutral(context.TimeFrame);
        }
    }

    public class TimeFrameContext
    {
        public TimeFrame TimeFrame { get; set; }
        public Bars Bars { get; set; }
    }

    public class TimeFrameSignal
    {
        public TimeFrame TimeFrame { get; set; }
        public SignalDirection Direction { get; set; }
        public double Score { get; set; }

        public static TimeFrameSignal Neutral(TimeFrame timeFrame)
        {
            return new TimeFrameSignal
            {
                TimeFrame = timeFrame,
                Direction = SignalDirection.Neutral,
                Score = 0
            };
        }

        public string ToDisplayLine()
        {
            return TimeFrame.ShortName + "  " + Direction + "  " + Score;
        }
    }

    public enum SignalDirection
    {
        StrongBear = -2,
        Bear = -1,
        Neutral = 0,
        Bull = 1,
        StrongBull = 2
    }
}
```

此模板只演示核心 MA/MACD 参数和结构。完整实现可按参数标准补充 RSI、ADX、ATR 等辅助模块；它不是完整可交易信号实现。

## 10. 性能规范

多周期、多指标容易造成重复计算。必须遵守：

- 指标实例在 `Initialize()` 中创建，不要在 `Calculate()` 中反复创建。
- 只在新 bar 或 `IsLastBar` 时更新看板。
- 历史标记绘制必须限制数量。
- 不在每个 tick 或每个 index 中重复扫描所有历史 bars。
- 避免无限 `Chart.DrawText()` 创建对象。
- 对时间映射结果做缓存，减少重复查找。

## 11. 非重绘规范

指标必须明确区分：

- 历史已确认信号。
- 当前未收盘实时信号。

默认 `ClosedBarOnly` 模式下：

- 只使用已收盘 bar 计算历史信号。
- 高周期信号必须等高周期 bar 收盘后才确认。
- UI 可以显示当前实时方向，但必须标记为 `Live` 或单独区域显示。

禁止：

- 用未来高周期收盘值回填低周期历史。
- 在历史图上显示当时不可知的信号。
- 回测截图中混用实时信号和已确认信号。

## 12. 测试计划

### 12.1 编译测试

每次修改后必须在 cTrader Algo 中 Save and build，确保无编译错误。

重点检查：

- 命名空间是否正确。
- 参数类型是否被 cTrader UI 支持。
- `IndicatorDataSeries`、`Bars`、内置指标实例是否初始化。
- UI 控件是否能正常添加到 Chart。

### 12.2 功能测试

测试矩阵：

| 场景 | 期望 |
| --- | --- |
| 只启用一个周期 | 面板只显示该周期 |
| 启用多个周期 | 每个周期独立显示方向 |
| 关闭某个指标 | 汇总分不再包含该指标 |
| MA 多头排列 | MA 显示 Bull 或 StrongBull |
| MACD 多头确认 | MACD 显示 Bull 或 StrongBull |
| RSI 中性区间 | RSI 显示 Neutral |
| ADX 低于阈值 | 趋势状态标记 Weak，不单独产生方向 |
| MA 与 MACD 冲突 | UI 显示 Conflict，综合方向不隐藏冲突 |
| 切换品种 | 数据和面板同步更新 |
| 切换图表周期 | 多周期数据不发生索引错位 |

### 12.3 历史一致性测试

选择同一品种和同一参数：

1. 记录某个历史时间点的 H1/H4 信号。
2. 切换到不同低周期图表。
3. 检查该历史时间点对应信号是否一致。

若不一致，优先检查多周期时间对齐逻辑。

### 12.4 视觉测试

必须检查：

- 面板不遮挡关键价格区域。
- 字体在浅色和深色主题下可读。
- 文本不会过长溢出。
- 多空颜色能被色弱用户结合文字识别。
- 面板刷新时不闪烁、不累计残影。

## 13. 发布门禁

发布 `MultiIndicator` 前必须满足：

- cTrader Algo 编译通过。
- 默认参数加载后不报错。
- 至少 3 个品种测试通过。
- 至少 3 个图表周期测试通过。
- 多周期时间对齐测试通过。
- `ClosedBarOnly` 模式无明显重绘。
- UI 在深色/浅色主题均可读。
- README 写明指标不是交易建议。
- 版本号和变更记录已更新。

## 14. README 内容标准

`README.md` 至少包含：

- 指标用途。
- 支持周期。
- 支持指标。
- 参数说明。
- 多空分数解释。
- 重绘说明。
- 使用步骤。
- 已知限制。
- 风险声明。

## 15. AI 辅助开发提示词

推荐给 AI 的任务描述：

```text
你是 cTrader Custom Indicator C# 开发助手。

目标：
在 ./MultiIndicator 中开发一个 MultiIndicator 指标，用于显示多个指标在多个周期上的多空方向。

边界：
- 使用 cAlgo.API。
- 类型必须是 Indicator，不是 Robot/cBot。
- 默认 [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]。
- 不允许直接下单、平仓或修改订单。
- 多周期数据必须用 MarketData.GetBars(TimeFrame) 获取。
- 当前图表 index 不能直接用于其他周期 Bars。
- 默认使用 ClosedBarOnly 模式。

功能：
- 支持 MA Trend、MACD、RSI、ADX filter，核心显示重点放在 MA Trend 和 MACD。
- 支持至少 M5、M15、H1、H4 四个周期。
- 每个指标和周期都可启用/禁用并设置权重。
- 图表面板显示每个周期、每个指标、多空分、综合方向。
- 必须显示文字，不只显示颜色。

门禁：
- 代码可在 cTrader Algo 编译。
- Initialize 中校验参数。
- Calculate 中只在 IsLastBar 更新面板。
- 不重复创建大量 Chart 对象。
- 给出测试计划和已知限制。
```

## 16. 风险与限制

多指标多周期显示不是盈利保证。常见风险：

- 均线和 MACD 都来自价格序列，存在滞后和信号相关性，不能简单视为两套独立确认。
- 多个指标可能来自同一价格源，信号高度重复。
- 大周期确认较慢，小周期反应较快，天然会冲突。
- 实时 bar 信号会变化。
- 历史信号若处理不当会重绘。
- 不同经纪商数据、点差和交易时段会影响显示。
- 指标只能辅助判断，不能替代交易计划、止损和仓位管理。

## 17. 官方资料

- cTrader 自定义指标介绍：https://help.ctrader.com/ctrader-algo/documentation/indicators/
- 创建自定义指标：https://help.ctrader.com/ctrader-algo/documentation/indicators/create-an-indicator/
- Indicator API 参考：https://help.ctrader.com/ctrader-algo/references/General/Indicator/
- TimeFrame API 参考：https://help.ctrader.com/ctrader-algo/references/Period/TimeFrame/
- MarketData API 参考：https://help.ctrader.com/ctrader-algo/references/MarketData/MarketData/
- Bars API 参考：https://help.ctrader.com/ctrader-algo/references/MarketData/Bars/
- ChartStaticText API 参考：https://help.ctrader.com/ctrader-algo/references/Chart/Drawings/ChartStaticText/
- TextBlock API 参考：https://help.ctrader.com/ctrader-algo/references/Controls/TextBlock/

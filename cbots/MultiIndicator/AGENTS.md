# MultiIndicator AGENTS.md

本文件定义 `./MultiIndicator` 子项目的 AI 开发边界。处理本目录内任何任务时，必须同时遵守仓库根目录 `../AGENTS.md`。

## 1. 项目定位

`MultiIndicator` 是 cTrader 自定义指标项目，目标是显示多个指标在多个周期上的多空状态。

核心职责：

- 获取当前品种多个周期的行情数据。
- 计算均线趋势、MACD、RSI、ADX 等指标状态。
- 汇总每个周期的多空分数。
- 在图表上显示多空方向、分数和冲突状态。

非职责：

- 不直接下单。
- 不平仓。
- 不改单。
- 不做资金管理。
- 不替代完整交易系统。

## 2. 必读上下文

修改代码或文档前必须阅读：

- `indicator-development-standard.md`

需要确认 cTrader API 时，只参考官方文档：

- https://help.ctrader.com/ctrader-algo/documentation/indicators/
- https://help.ctrader.com/ctrader-algo/references/General/Indicator/
- https://help.ctrader.com/ctrader-algo/references/MarketData/MarketData/
- https://help.ctrader.com/ctrader-algo/references/MarketData/Bars/

## 3. 技术边界

必须：

- 使用 C#。
- 使用 `cAlgo.API`。
- 类型必须继承 `Indicator`。
- 默认使用 `[Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]`。
- 默认使用已收盘 K 线模式。
- 图表显示必须同时包含文字和颜色。

禁止：

- 把指标写成 `Robot`。
- 调用 `ExecuteMarketOrder`、`PlaceLimitOrder`、`ClosePosition` 等交易执行 API。
- 访问账号敏感信息做交易决策输出。
- 默认申请文件、网络或系统权限。
- 用颜色作为唯一信号表达。

## 4. 多周期边界

多周期数据必须通过 `MarketData.GetBars(TimeFrame)` 或等价官方 API 获取。

禁止：

- 直接把当前图表 `Calculate(int index)` 的 `index` 用到其他周期 `Bars`。
- 用未来高周期收盘数据回填低周期历史信号。
- 把实时未收盘信号伪装成历史已确认信号。

必须：

- 明确 `ClosedBarOnly` 和 `LiveBar` 的区别。
- 默认 `ClosedBarOnly`。
- 找不到对应周期数据时输出 `Neutral` 或 `NoData`。
- 高周期信号应按时间对齐，不按索引对齐。

## 5. 信号边界

统一使用五态方向模型：

```text
StrongBull = +2
Bull       = +1
Neutral    = 0
Bear       = -1
StrongBear = -2
```

每个指标信号必须能解释来源：

- 指标名称。
- 周期。
- 方向。
- 原始分。
- 加权分。
- 计算原因。
- 对应 bar 时间。

综合方向必须来自可解释的评分规则，不允许只写无法追溯的神秘分数。

## 6. 默认指标范围

第一版优先实现以下方向指标和辅助过滤：

- MA Trend（核心，默认 EMA 快慢均线）。
- MACD。
- RSI。
- ADX filter。

均线趋势和 MACD 是核心显示重点，RSI、ADX 等作为辅助模块。新增其他指标前，需要同步更新：

- 参数说明。
- 评分规则。
- UI 显示。
- 测试计划。

## 7. UI 边界

图表 UI 目标是清楚、稳定、轻量。

必须显示：

- 品种。
- 周期。
- 每个指标方向。
- 周期综合分。
- 周期综合方向。
- 全局方向。
- 当前计算模式。

禁止：

- 在每个 tick 无限创建新的 Chart 对象。
- 在历史每根 K 线上绘制无限标记。
- 使用大面积遮挡价格图表的面板。
- 只显示买/卖箭头而不显示原因。

建议：

- 第一版优先使用 `StackPanel + Grid + Border + TextBlock` 等轻量 chart controls 表格面板。
- 面板应使用 `Application.Draggables` 或等价官方能力实现可拖拽。
- 面板控件只在 `Initialize()` 中创建一次。
- 只在 `IsLastBar` 更新实时面板的单元格文本和颜色。
- 表格边框颜色必须可通过参数配置，默认 `White`。
- 表格默认使用类似 Excel 的固定列宽、固定行高、表头底色和单元格边框。
- 面板顶部必须有 `隐藏/显示` 按钮；隐藏时仅保留按钮，点击 `显示` 后恢复面板。
- UI 方向值必须显示中文：`强牛`、`牛`、`中性`、`熊`、`强熊`。
- 历史标记数量需要参数限制，例如 `MaxHistoryMarks`。

## 8. 参数边界

必须提供合理默认参数：

- 周期启用开关。
- 周期权重。
- 指标启用开关。
- 指标权重。
- 均线类型和快慢周期。
- MACD 参数。
- RSI 周期和多空阈值。
- ADX 周期和最低阈值。
- 显示模式。
- 计算模式。

`Initialize()` 中必须校验：

- 至少启用一个周期。
- 至少启用一个方向指标。
- 快均线周期小于慢均线周期。
- MACD 短周期小于长周期，Signal 周期大于 0。
- RSI 多头阈值大于空头阈值。
- 权重大于 0。

校验失败时打印明确错误，并进入安全空状态。

## 9. 性能边界

必须：

- 在 `Initialize()` 中创建周期上下文和指标实例。
- 避免在 `Calculate()` 中重复创建内置指标。
- 避免每次计算扫描全部历史。
- 缓存时间映射或限制查找范围。
- 控制 UI 对象数量。

不为第一版实现复杂缓存框架，除非出现明确性能问题。

## 10. 测试门禁

完成代码后至少验证：

- cTrader Algo Save and build 通过。
- 默认参数加载无异常。
- M5、M15、H1、H4 均能显示。
- 切换品种后面板数据更新。
- 切换图表周期后不出现明显索引错位。
- 关闭某个指标后综合分同步变化。
- 深色/浅色图表主题可读。

若无法本地运行 cTrader，应在最终回复中说明，并列出需要用户在 cTrader 中执行的验证步骤。

## 11. AI 任务模板

```text
任务：
在 ./MultiIndicator 中实现或修改 cTrader 自定义指标。

边界：
- 只能写 Indicator，不能写 Robot。
- 不允许交易执行 API。
- 默认 AccessRights.None。
- 多周期按时间对齐，不能直接复用当前图表 index。
- 默认 ClosedBarOnly。

门禁：
- cTrader Algo 编译通过。
- 参数校验完整。
- UI 不无限创建对象。
- 多空状态有文字、颜色和分数。
- 最终说明修改文件和验证结果。
```

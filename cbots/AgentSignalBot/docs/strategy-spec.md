# AgentSignalBot 策略规格（strategy-spec）

## 1. 目标

让智能体基于多周期行情快照输出可执行交易建议，并经过严谨风控后自动下单。

## 2. 策略逻辑

### 2.1 触发时机
- 使用 `OnBarClosed()`，即当前图表 K 线收盘时触发一次分析。
- 通过 `信号间隔（分钟）` 控制两次分析的最小间隔，避免频繁调用 API。

### 2.2 数据采集
- 品种：当前挂载图表品种（`SymbolName`）。
- 周期：H1 / H4 / D1（可由参数开关）。
- 每个周期取最近 `每周期K线数量` 根**已收盘** K 线（通过参考时间对齐，剔除未收盘的粗周期 K 线）。
- 每根 K 线包含：时间(UTC)、开盘、最高、最低、收盘、成交量。

### 2.3 量化提示词
- 系统指令拆成两部分：**策略部分** + **固定返回格式部分**（`PromptBuilder.DefaultStrategy` / `PromptBuilder.FormatInstructions`），由 `BuildInstructions` 拼接。
- 策略部分：由 `策略提示词` 输入参数提供（默认值为内置 `DefaultStrategy`，只描述角色与分析要求）；该参数留空时回退到内置默认策略。
- 返回格式部分：固定常量，不随参数变化，约束方向只能为 BUY / SELL / NONE，置信度 0-1，止损止盈为价格，reason 一句话，保证模型输出可解析。
- 用户输入：多周期行情快照。
- 输出格式：请求 `response_format=json_object` 强制模型输出合法 JSON，并在提示词中要求结构为 `direction / confidence / stop_loss / take_profit / reason`。

### 2.4 信号解析
- 从 Chat Completions 响应（`choices[0].message.content`）中抽取文本，反序列化为 `TradingSignal`。
- 若无法解析或字段缺失，判定为不可交易。

### 2.5 风控门禁（`RiskManager`）
1. 方向必须为 BUY 或 SELL（NONE 拒绝）。
2. 置信度 >= `最低置信度`。
3. 当前该策略持仓数 < `最大持仓数`。
4. 计算止损止盈：
   - 若 `采用智能体止损止盈` 且智能体给出方向正确、价格合理的 SL/TP，使用之；
   - 否则回退到 `回退止损/止盈距离（pip）`。
5. 止损距离 >= `最小止损距离（pip）`；止盈距离 > 0。

### 2.6 仓位计算（`PositionSizer` / 固定单位）
- `RiskPercent`：`Symbol.VolumeForFixedRisk(权益*风险%, 止损pip, Down)`。
- `FixedVolume`：`Symbol.NormalizeVolumeInUnits(FixedVolumeUnits, Down)`。
- 低于 `Symbol.VolumeInUnitsMin` 则拒绝下单。

### 2.7 下单
- `ExecutionMode=Simulation`：仅打印信号与拟下单参数，不建立真实仓位。
- `ExecutionMode=Live`：`ExecuteMarketOrder(TradeType, SymbolName, volume, Label, stopLossPips, takeProfitPips, comment)`。
- 检查 `TradeResult.IsSuccessful`，失败记录错误日志。

## 3. 订单隔离
- 唯一 `Label = "EAHubs.AgentSignalBot.v0.1"`。
- 持仓统计、风控容量只统计该 Label 且该品种的仓位。

## 4. 参数边界（校验）
- 至少启用一个分析周期。
- `每周期K线数量 >= 3`。
- `最低置信度` 在 (0, 1]。
- `最大持仓数 >= 1`。
- `每单风险百分比` 在 (0, 5]。
- 止损/止盈回退距离 > 0。

## 5. 与 cTrader 官方 API 的依赖
- `MarketData.GetBars(TimeFrame, SymbolName)` 读取多周期数据。
- `Bars.OpenTimes / OpenPrices / HighPrices / LowPrices / ClosePrices / TickVolumes`。
- `Symbol.PipSize / VolumeInUnitsMin|Max|Step / NormalizeVolumeInUnits / VolumeForFixedRisk / AmountRisked`。
- `ExecuteMarketOrder` 使用带 `(stopLossPips, takeProfitPips, comment)` 的重载。
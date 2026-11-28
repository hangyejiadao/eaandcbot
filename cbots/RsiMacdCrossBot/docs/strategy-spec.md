# RsiMacdCrossBot 策略规则说明

## 1. 目标与来源

- **策略名称与版本**：`RsiMacdCrossBot v1.0`（对应 MQL5 `MacdRsiDivergenceAlgo.mq5` v1.31 + 自定义 MACD 周期扩展）。
- **交易市场与周期**：任意 cTrader 支持品种与时间周期，默认在 `H1` 图表周期运行 RSI 与 ATR，MACD 默认跟随图表周期，可独立指定自定义周期（如 `Minute15`、`Hour`、`Hour4`）。

## 2. 数据与已收盘语义

- **所有信号均严格基于已收盘 K 线**（cTrader `Last(1)` 对应 MQL5 `shift=1`，`Last(2)` 对应 MQL5 `shift=2`），不使用未收盘 K 线重绘。
- **跨周期隔离**：图表 RSI 序列与自定义周期 MACD 序列各自维护已处理收盘时间戳，绝不混用图表索引访问其他周期 `Bars`。
- **先后顺序判定**：按各自周期理论收盘时间比较（`SignalArmedCloseUtc < MacdBarCloseTimeUtc`），支持：
  - `MACD 周期 == 图表周期`：与原同周期逻辑完全一致。
  - `MACD 周期 < 图表周期`：每个小周期 MACD 收盘即评估，不会遗漏中间交叉。
  - `MACD 周期 > 图表周期`：忽略早于 RSI 登记时间的历史旧交叉，且同一根大周期 MACD 不会重复触发。

## 3. 入场条件

1. **RSI 状态登记（图表周期已收盘）**：
   - `RSI <= OversoldLevel` → 登记等待做多（`Long`），记录确认收盘时间。
   - `RSI >= OverboughtLevel` → 登记等待做空（`Short`），记录确认收盘时间。
2. **MACD 交叉确认（MACD 应用周期已收盘）**：
   - 金叉：`prevMain <= prevSignal && currMain > currSignal`
   - 死叉：`prevMain >= prevSignal && currMain < currSignal`
3. **触发开仓**：
   - **做多**：已登记 `Long` 且确认时间早于本根 MACD 收盘、当前图表 RSI 未处于超买区、且出现 MACD 金叉。
   - **做空**：已登记 `Short` 且确认时间早于本根 MACD 收盘、当前图表 RSI 未处于超卖区、且出现 MACD 死叉。
   - 触发后立即清空等待状态，且当根不再重新登记。

## 4. 出场与仓位管理

- **初始止损/止盈**：基于图表周期上一根已收盘 ATR（`AverageTrueRange(..., MovingAverageType.Simple)`）乘以倍数，转换为相对 `pip` 附带在市价单上。
- **分档移动止损（可选，默认关闭）**：按 1 手账户货币毛利实时评估三档阈值（默认 100→锁10、150→锁50、200→锁60），只向盈利方向推进，绝不回退。
- **单笔固定手数**：按 `LotSize` 转换为品种合规 Units，不加仓、不马丁。

## 5. 禁止交易场景与失效条件

- `EnableTrading = false` 时仅输出信号日志不下单。
- 当前持仓数达到 `MaxPositions`、当前点差超过 `MaxSpreadPips`、手数不合法或无法读取有效 ATR 时跳过开仓。
- 极端单边震荡市导致频繁假交叉、或经纪商点差长期高于 `MaxSpreadPips` 时策略预期失效。

## 6. 测试与验收门禁

- 单元测试覆盖同周期、小周期 MACD、大周期 MACD、历史旧交叉拦截、反向区覆盖、ATR 与分档移动止损。
- 回测阶段应至少完成样本内/样本外、不同年份及相邻品种对比，防范参数过拟合。

## 7. 已知限制与风险声明

详见 [README.md](../README.md) 第 6、7 节与 [risk-model.md](./risk-model.md)。

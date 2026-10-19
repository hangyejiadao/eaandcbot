# 05. 仓位、风险与 volume 模块

## 模块职责

仓位、风险与 volume 模块负责根据账户权益、风险百分比、对冲 beta、当前价格和 cTrader 符号规格，计算 BTC/ETH 两条腿的合法 volume。该模块不判断是否应该交易，也不提交订单。

## 边界

| 项目 | 说明 |
| --- | --- |
| 拥有 | 风险预算、名义比例、符号规格读取、volume 标准化。 |
| 输入 | `StrategyConfig`、账户权益、当前价格、符号规格、交易方向意图。 |
| 输出 | `PairSizingResult` 或明确失败原因。 |
| 不拥有 | Z-score 公式、入场条件、订单执行、恢复流程。 |
| 失败行为 | volume 不合法、保证金不足或符号规格不可用时拒绝生成订单计划。 |

## 风险预算

每组配对交易的风险预算公式：

```text
riskBudget = Account.Equity * RiskPercent / 100
```

`riskBudget` 是仓位上限计算的风险预算，不保证实际最大亏损。加密货币 CFD 可能出现跳空、滑点和两腿成交不同步。

## 名义金额比例

初版使用固定 beta 对冲：

```text
btcNotional = ethNotional * HedgeBeta
```

默认：

```text
HedgeBeta = 1.25
```

因此：

```text
totalPairNotional = ethNotional + btcNotional
totalPairNotional = ethNotional * (1 + HedgeBeta)
```

边界约束：

- 名义金额计算必须集中在 `PositionSizer`。
- 其他模块不得自行计算 BTC/ETH 名义比例。
- 后续把固定 beta 替换为滚动回归 beta 时，只允许修改仓位模块和相关配置。

## 后续 beta 扩展

后续可使用滚动回归替代固定 `HedgeBeta`：

```text
ln(ETHUSD_Return) = alpha + beta * ln(BTCUSD_Return) + error
```

扩展要求：

- 回归窗口必须可配置。
- beta 必须设置上下限，避免异常数据导致仓位失真。
- 回测和实盘必须使用同一 beta 计算逻辑。

## cTrader volume 转换

实际下单前，必须读取两个品种的最新符号规格：

```text
LotSize
MinVolume
MaxVolume
VolumeStep
PipSize
Digits
```

volume 计算流程：

```text
rawEthUnits = ethNotional / ETHUSD_Price
rawBtcUnits = btcNotional / BTCUSD_Price

ethVolume = normalizeToVolumeStep(rawEthUnits, ETHUSD.VolumeStep)
btcVolume = normalizeToVolumeStep(rawBtcUnits, BTCUSD.VolumeStep)
```

校验要求：

- `ethVolume` 和 `btcVolume` 必须是 cTrader 接受的 units。
- 不允许把 lots 直接传入 cTrader volume 参数。
- 若 volume 小于 `MinVolume` 或大于 `MaxVolume`，本轮不交易并记录原因。
- 若 volume 无法对齐 `VolumeStep`，按实现约定向下取整到合法步进；取整后仍不合法则不交易。

## 保护检查

仓位模块必须在输出订单计划前确认：

- 两个品种都有可用符号规格。
- 两个品种价格有效。
- 两个品种 volume 均满足 `MinVolume`、`MaxVolume`、`VolumeStep`。
- 保证金检查通过。
- `RiskPercent` 和 `HedgeBeta` 已通过配置模块校验。

## `PairSizingResult` 输出

输出对象至少包含：

```text
PairSizingResult
  PairId
  EthSymbolName
  BtcSymbolName
  EthDirection
  BtcDirection
  EthVolume
  BtcVolume
  EthNotional
  BtcNotional
  RiskBudget
  HedgeBeta
```

## 禁止越界事项

- 不允许根据 Z-score 判断交易方向。
- 不允许读取或修改现有仓位状态。
- 不允许提交市场单、挂单或平仓请求。
- 不允许写入策略状态机。

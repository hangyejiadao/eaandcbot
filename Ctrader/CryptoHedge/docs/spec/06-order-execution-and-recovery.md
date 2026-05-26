# 06. 订单执行与恢复模块

## 模块职责

订单执行与恢复模块负责把已批准的双腿订单计划提交给 cTrader，并在部分成功、部分失败或残缺仓位时执行保护性恢复。该模块不计算信号、不决定交易方向、不计算仓位。

## 边界

| 项目 | 说明 |
| --- | --- |
| 拥有 | 批量开仓、批量平仓、标签、pair id、部分失败处理、保护性平仓。 |
| 输入 | `PairOrderPlan`、当前真实仓位、交易保护检查结果。 |
| 输出 | `PairBatchResult`。 |
| 不拥有 | Z-score 计算、入场规则、volume 计算、参数默认值。 |
| 失败行为 | 返回每条腿的执行结果，必要时触发保护性平仓。 |

## 批量执行原则

开仓、平仓、修改和取消订单必须通过批量语义封装。若 cTrader API 没有原生批量接口，也必须创建单一 batch helper 集中处理。

批量 helper 必须负责：

- 执行前统一校验。
- 为两条腿写入同一个 `pairId`。
- 为两条腿写入同一个 `TradeLabel` 前缀。
- 聚合每条腿的成功、失败、错误码和错误信息。
- 处理一腿成功、一腿失败的保护性恢复。
- 把最终 `PairBatchResult` 交给日志模块。

不允许在策略主循环中分散编写多个独立的单腿下单或平仓调用。

## 标签格式

建议标签格式：

```text
{TradeLabel}:{pairId}:{leg}
```

示例格式：

```text
BTC_ETH_Z_HEDGE:20260101T120000Z:ETH
BTC_ETH_Z_HEDGE:20260101T120000Z:BTC
```

约束：

- `pairId` 必须在同一组配对交易生命周期内保持不变。
- BTC 腿和 ETH 腿必须能通过 `pairId` 关联。
- 重启后状态解析模块必须能通过标签恢复仓位状态。

## 开仓执行

开仓前必须已经获得：

- `TradeDecision.Action = OpenPair`。
- `PairSizingResult` 中 BTC/ETH volume 均合法。
- 点差、市场状态、保证金和挂单检查通过。
- 当前状态为 `Flat`。

开仓批次包含两条腿：

```text
LongEthShortBtc:
  Buy ETHUSD
  Sell BTCUSD

ShortEthLongBtc:
  Sell ETHUSD
  Buy BTCUSD
```

## 平仓执行

当动作是 `ClosePair`、`StopPair` 或 `ProtectiveClose` 时，订单模块必须尝试关闭同一 `pairId` 下的全部腿。

约束：

- 平仓动作允许在点差超限时继续执行，因为这是风险降低动作。
- 若一腿平仓失败，必须返回部分失败结果。
- 平仓失败不得被记录为成功。

## 保护性恢复

以下情况必须进入保护流程：

- 开仓时一腿成功、一腿失败。
- 平仓时一腿成功、一腿失败。
- cBot 启动时发现 `BrokenPair`。
- 同标签仓位方向不符合预期。
- 同一 `pairId` 下发现重复腿。

保护流程默认行为：

```text
1. 禁止新开仓。
2. 记录 ProtectiveClose 请求。
3. 尝试批量关闭本策略标签下的残留腿。
4. 返回每条腿的执行结果。
5. 若仍有残留仓位，保持保护状态并等待人工处理或下一次恢复尝试。
```

## `PairBatchResult` 输出

输出对象至少包含：

```text
PairBatchResult
  PairId
  RequestedAction
  IsFullSuccess
  IsPartialSuccess
  HasFailure
  LegResults
  AggregateError
```

每条 `LegResult` 至少包含：

```text
LegResult
  SymbolName
  Leg
  Direction
  RequestedVolume
  FilledVolume
  PositionId
  IsSuccess
  ErrorCode
  ErrorMessage
```

## C# 注释要求

订单执行相关类、字段和方法必须用 XML documentation comments 写清：

- 订单方向。
- volume 单位。
- 标签和 pair id 规则。
- 部分失败处理。
- 是否会产生真实交易副作用。

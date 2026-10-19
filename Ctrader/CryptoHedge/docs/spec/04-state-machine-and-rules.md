# 04. 状态机与交易规则模块

## 模块职责

状态机与交易规则模块负责从真实持仓恢复策略状态，并把当前状态与 `SignalSnapshot` 转换为交易动作意图。该模块不计算信号、不计算 volume、不提交订单。

## 边界

| 项目 | `PairStateResolver` | `TradeRuleEngine` |
| --- | --- | --- |
| 拥有 | 扫描真实仓位、识别 pair id、恢复状态。 | 入场、平仓、止损、时间止损和跳过交易规则。 |
| 输入 | cTrader Positions、`TradeLabel`。 | `StrategyConfig`、`SignalSnapshot`、`PairStateSnapshot`。 |
| 输出 | `PairStateSnapshot`。 | `TradeDecision`。 |
| 不拥有 | 信号公式、volume、订单执行。 | 持仓扫描、volume、订单执行。 |
| 失败行为 | 残缺仓位时返回保护状态。 | 保护状态下只允许关闭或不操作。 |

## 策略状态

策略只允许三种正常状态：

```text
Flat
LongEthShortBtc
ShortEthLongBtc
```

状态含义：

- `Flat`：没有本策略管理的 BTC/ETH 配对仓位。
- `LongEthShortBtc`：持有 ETH 多单和 BTC 空单。
- `ShortEthLongBtc`：持有 ETH 空单和 BTC 多单。

额外保护状态：

```text
BrokenPair
```

`BrokenPair` 表示只发现一条腿、方向不匹配、pair id 不一致或同标签仓位数量异常。

## 状态恢复规则

cBot 启动、重启和每根已收盘 K 线检查时，都必须从真实仓位恢复状态：

- 只扫描 `TradeLabel` 前缀匹配的仓位。
- 同一组 BTC/ETH 仓位必须共享同一个 `pairId`。
- 完整配对必须同时存在 BTC 腿和 ETH 腿。
- 状态恢复不得依赖内存变量作为唯一来源。
- 发现 `BrokenPair` 时禁止新开仓。

## 入场规则

仅当状态为 `Flat` 时允许入场。

当 `Z <= -EntryZScore`：

```text
ETH 相对 BTC 偏弱
动作：OpenLongEthShortBtc
方向：Buy ETHUSD + Sell BTCUSD
目标状态：LongEthShortBtc
```

当 `Z >= EntryZScore`：

```text
ETH 相对 BTC 偏强
动作：OpenShortEthLongBtc
方向：Sell ETHUSD + Buy BTCUSD
目标状态：ShortEthLongBtc
```

入场动作只是意图，必须交给仓位模块和订单模块继续处理。

## 平仓规则

当状态为 `LongEthShortBtc` 或 `ShortEthLongBtc`，且满足以下条件时，生成平仓意图：

```text
abs(Z) <= ExitZScore
```

输出动作：

```text
ClosePair
```

## 统计止损规则

当状态为 `LongEthShortBtc` 且 `Z <= -StopZScore`，生成统计止损意图：

```text
StopPair
```

当状态为 `ShortEthLongBtc` 且 `Z >= StopZScore`，生成统计止损意图：

```text
StopPair
```

止损平仓后，当根 K 线不得重新开仓。

## 时间止损规则

当持仓 K 线数量满足：

```text
holdingBars >= MaxHoldingBars
```

输出动作：

```text
ClosePair
Reason = TimeExit
```

## `TradeDecision` 输出

交易规则模块输出对象至少包含：

```text
TradeDecision
  Action
  Reason
  PairDirection
  PairId
  SignalTimestampUtc
  AllowNewEntry
```

允许的 `Action`：

```text
None
OpenPair
ClosePair
StopPair
ProtectiveClose
```

## 禁止越界事项

- 不允许在本模块读取账户权益。
- 不允许在本模块计算 BTC 或 ETH volume。
- 不允许在本模块调用 cTrader 下单或平仓 API。
- 不允许在本模块重新计算 Z-score。
- 不允许根据点差直接开仓；点差只作为保护条件参与最终执行前校验。

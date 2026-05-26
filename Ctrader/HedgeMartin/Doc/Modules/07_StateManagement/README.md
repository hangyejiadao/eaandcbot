# 状态管理模块

## 职责

状态管理模块负责记录策略当前阶段，避免重复开仓、重复加仓、重复对冲和混乱平仓。

## 状态定义

| 状态 | 说明 |
| --- | --- |
| Idle | 无持仓，等待首仓信号 |
| InitialPosition | 已有首仓，等待盈利或加仓 |
| Adding | 正在执行加仓逻辑 |
| HedgePending | 浮亏达到锁仓条件，等待对冲模块执行反向单 |
| HedgeActive | 已启动对冲，暂停逆势补仓 |
| Recovery | 对冲后回收亏损单和配对平仓 |
| Closing | 正在统一平仓 |
| Stopped | 达到风控，停止交易 |

## 需要记录的数据

当前源码已实现字段：

| 字段 | 说明 |
| --- | --- |
| CurrentState | 当前状态 |
| AddLayerCount | 当前加仓层数 |
| LastAddPrice | 最近一次补仓价格 |
| LastTrendAddPrice | 最近一次顺势加仓价格 |
| LastTradeBarIndex | 最近一次交易 K 线编号 |
| LastHedgeBarIndex | 最近一次对冲 K 线编号 |
| LastHedgeRequestBarIndex | 最近一次请求对冲的 K 线编号 |
| HedgeTriggerReason | 触发锁仓的原因：金额、百分比、层数、pips |
| HedgeRequestedLots | 请求对冲手数 |
| StartEquity | cBot 启动时账户净值 |
| CurrentTradingDate | 当前日内权益基准日期 |
| DayStartEquity | 当前交易日开始时账户净值 |

后续可扩展但当前未实现字段：

| 字段 | 用途 |
| --- | --- |
| InitialTradeType | 重启后恢复首仓方向或做首仓特殊管理 |
| InitialEntryPrice | 重启后恢复首仓价格或做首仓特殊管理 |
| HedgeTriggerEquity | 记录触发锁仓时账户净值 |
| HedgeTriggerFloatingLoss | 记录触发锁仓时组合浮亏金额 |
| HedgeTriggerLossPercent | 记录触发锁仓时组合浮亏百分比 |
| LastAddBarIndex | 分离普通交易冷却和加仓冷却 |
| LastCloseBarIndex | 控制重复平仓请求 |

## 锁仓对冲触发条件

当亏损达到一定百分比或一定金额时，状态管理模块应先把状态切到 `HedgePending`，再由对冲模块执行反向单。这样可以避免同一根 K 线重复开多笔对冲单。

建议参数：

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| EnableLossHedge | true | 是否启用亏损锁仓对冲 |
| HedgeTriggerLossMoney | 100 | 组合浮亏达到该金额后触发锁仓 |
| HedgeTriggerLossPercent | 5 | 组合浮亏达到净值百分比后触发锁仓 |
| HedgeTriggerMode | MoneyOrPercent | 触发模式：Money、Percent、MoneyOrPercent、MoneyAndPercent |
| HedgeLockRatio | 1.0 | 锁仓比例，1.0 表示按净敞口完全锁仓 |
| PartialHedgeRatio | 0.6 | 部分对冲比例 |
| UseFullLockHedge | true | 是否使用完全锁仓 |
| HedgeLossPercentBase | Balance | 亏损百分比基准：Balance、Equity、StartEquity |
| HedgeCooldownBars | 3 | 两次锁仓对冲之间的最小 K 线间隔 |

触发计算：

```text
floatingLossMoney = abs(min(stats.NetProfit, 0))

Balance:
lossPercent = floatingLossMoney / Account.Balance * 100

Equity:
lossPercent = floatingLossMoney / Account.Equity * 100

StartEquity:
lossPercent = floatingLossMoney / state.StartEquity * 100

Money:
floatingLossMoney >= HedgeTriggerLossMoney

Percent:
lossPercent >= HedgeTriggerLossPercent

MoneyOrPercent:
floatingLossMoney >= HedgeTriggerLossMoney
or lossPercent >= HedgeTriggerLossPercent

MoneyAndPercent:
floatingLossMoney >= HedgeTriggerLossMoney
and lossPercent >= HedgeTriggerLossPercent
```

锁仓手数：

```text
netLots = abs(stats.BuyLots - stats.SellLots)

if UseFullLockHedge:
    hedgeLots = netLots * HedgeLockRatio
else:
    hedgeLots = netLots * PartialHedgeRatio
```

推荐默认使用 `Balance` 或 `StartEquity` 作为百分比基准。不要默认依赖当前 `Equity`，因为浮亏扩大时 Equity 会下降，可能让百分比触发变得过于敏感。

方向：

```text
净多亏损：开 Sell 锁仓
净空亏损：开 Buy 锁仓
净敞口为 0：不再锁仓
```

状态动作：

```text
1. 达到锁仓条件。
2. CurrentState = HedgePending。
3. 当前实现记录 HedgeTriggerReason、HedgeRequestedLots 和 LastHedgeRequestBarIndex。
4. 计算 HedgeRequestedLots。
5. 对冲模块读取 HedgePending 后执行反向单。
6. 反向单成功后 CurrentState = HedgeActive。
7. 反向单失败则保持 HedgePending，但必须受 HedgeCooldownBars 限制，不能连续刷单。
```

## 状态转换

```text
Idle -> InitialPosition: 出现开仓信号并下单成功
InitialPosition -> Adding: 达到顺势或逆势加仓条件
InitialPosition -> HedgePending: 浮亏金额或浮亏百分比达到锁仓条件
Adding -> HedgePending: 浮亏金额、浮亏百分比、层数或 pips 达到对冲条件
HedgePending -> HedgeActive: 对冲模块成功开出反向锁仓单
HedgeActive -> Recovery: 对冲单盈利或行情回撤
Recovery -> Closing: 组合盈利达标
Closing -> Idle: 全部仓位关闭
任意状态 -> Stopped: 触发硬风控
```

## 冷却控制

为了避免同一根 K 线重复交易，需要记录：

```text
LastTradeBarIndex
LastHedgeBarIndex
LastHedgeRequestBarIndex
```

当前加仓和首仓共用 `LastTradeBarIndex`。`LastAddBarIndex`、`LastCloseBarIndex` 可以后续扩展。

判断方式：

```text
currentBarIndex - lastActionBarIndex >= CooldownBars
```

## 执行流程

```text
1. OnStart 初始化状态。
2. 每次 OnBarClosed 读取当前订单统计。
3. 如果无持仓，状态修正为 Idle。
4. 如果有持仓但状态为 Idle，修正为 InitialPosition。
5. 检查亏损金额和亏损百分比是否达到锁仓触发条件。
6. 如果达到，状态切换为 HedgePending，并记录触发原因。
7. 对冲模块执行成功后，状态切换为 HedgeActive。
8. 每个模块执行成功后更新对应状态。
9. 全部平仓成功后清空层数和价格记录。
```

## 类设计建议

```csharp
public sealed class StrategyStateManager
{
    public StrategyPhase CurrentState { get; }

    public void OnPositionOpened(Position position, int barIndex);

    public void OnPositionAdded(Position position, int barIndex, AddKind kind);

    public void OnHedgeRequested(string reason, double requestedLots, int barIndex);

    public void OnHedgeOpened(Position position, int barIndex);

    public void OnClosing();

    public void SyncWithPositions(bool hasPositions);

    public bool IsCooldownPassed(int currentBarIndex, int lastActionBarIndex, int cooldownBars);
}
```

```csharp
public enum HedgeTriggerMode
{
    Money,
    Percent,
    MoneyOrPercent,
    MoneyAndPercent
}

public enum HedgeTriggerReason
{
    None,
    FloatingLossMoney,
    FloatingLossPercent,
    FloatingLossMoneyAndPercent,
    MaxAddLayers,
    EquivalentLossPips
}
```

`HedgeTriggerReason` 当前源码使用字符串记录原因，枚举化可作为后续增强。

## 注意事项

- 状态不能完全依赖内存，cBot 重启后需要根据当前持仓自动恢复基本状态。
- 如果未来要跨重启保存层数，可用 LocalStorage 或订单 Comment 记录。
- 状态管理模块只记录状态，不直接下单。
- 锁仓触发后必须禁止逆势加仓，避免一边锁仓一边继续扩大亏损方向。
- `HedgePending` 必须有冷却控制，防止对冲单失败时在同一根 K 线反复提交。

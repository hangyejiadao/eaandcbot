# 状态管理模块

## 职责

状态管理模块负责记录策略当前阶段，避免重复开仓、重复加仓、重复对冲和混乱平仓。

## 状态定义

| 状态 | 说明 |
| --- | --- |
| Idle | 无持仓，等待首仓信号 |
| InitialPosition | 已有首仓，等待盈利或加仓 |
| Adding | 正在执行加仓逻辑 |
| HedgeActive | 已启动对冲，暂停逆势补仓 |
| Recovery | 对冲后回收亏损单和配对平仓 |
| Closing | 正在统一平仓 |
| Stopped | 达到风控，停止交易 |

## 需要记录的数据

| 字段 | 说明 |
| --- | --- |
| CurrentState | 当前状态 |
| InitialTradeType | 首仓方向 |
| InitialEntryPrice | 首仓价格 |
| AddLayerCount | 当前加仓层数 |
| LastAddPrice | 最近一次补仓价格 |
| LastTrendAddPrice | 最近一次顺势加仓价格 |
| LastTradeBarIndex | 最近一次交易 K 线编号 |
| LastHedgeBarIndex | 最近一次对冲 K 线编号 |
| IsHedgeActive | 是否已经启动对冲 |
| DailyRealizedProfit | 当日已实现利润 |

## 状态转换

```text
Idle -> InitialPosition: 出现开仓信号并下单成功
InitialPosition -> Adding: 达到顺势或逆势加仓条件
Adding -> HedgeActive: 浮亏或层数达到对冲条件
HedgeActive -> Recovery: 对冲单盈利或行情回撤
Recovery -> Closing: 组合盈利达标
Closing -> Idle: 全部仓位关闭
任意状态 -> Stopped: 触发硬风控
```

## 冷却控制

为了避免同一根 K 线重复交易，需要记录：

```text
LastTradeBarIndex
LastAddBarIndex
LastHedgeBarIndex
LastCloseBarIndex
```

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
5. 每个模块执行成功后更新对应状态。
6. 全部平仓成功后清空层数和价格记录。
```

## 类设计建议

```csharp
public sealed class StrategyStateManager
{
    public StrategyState Current { get; }

    public void OnPositionOpened(Position position, int barIndex);

    public void OnPositionAdded(Position position, int barIndex, bool isTrendAdd);

    public void OnHedgeOpened(Position position, int barIndex);

    public void OnAllPositionsClosed();

    public bool IsCooldownPassed(int currentBarIndex, ActionType actionType);
}
```

## 注意事项

- 状态不能完全依赖内存，cBot 重启后需要根据当前持仓自动恢复基本状态。
- 如果未来要跨重启保存层数，可用 LocalStorage 或订单 Comment 记录。
- 状态管理模块只记录状态，不直接下单。

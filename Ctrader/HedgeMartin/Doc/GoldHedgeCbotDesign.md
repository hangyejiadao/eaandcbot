# 黄金对冲 cBot 总设计

本文是 `Doc/Modules` 的总览入口。模块文档以当前源码为主，后续计划会单独标注，避免把目标设计误认为已实现能力。

## 当前模块

| 模块 | 源码位置 | 说明 |
| --- | --- | --- |
| Entry | `Src/HedgeMartin/Src/Entry` | 首仓信号、组合信号、成交量过滤和异步开仓 |
| AddPosition | `Src/HedgeMartin/Src/AddPosition` | 顺势加仓、恢复加仓、分层手数和异步加仓 |
| Hedge | `Src/HedgeMartin/Src/Hedge` | 亏损触发对冲、净敞口反向下单和异步对冲 |
| ClosePosition | `Src/HedgeMartin/Src/ClosePosition` | 目标盈利、硬亏损、配对平仓和异步批量平仓 |
| Risk | `Src/HedgeMartin/Src/Risk` | 点差、时段、保证金、日内亏损和浮亏许可 |
| PositionStats | `Src/HedgeMartin/Src/PositionStats` | 策略持仓过滤、均价、净敞口、组合盈亏统计 |
| State | `Src/HedgeMartin/Src/State` | 策略阶段、加仓层数、冷却索引和权益基准 |

## 主流程

当前机器人入口在 `Src/HedgeMartin/HedgeMartinRobot.cs`。每根 K 线收盘后的核心顺序是：

```text
1. 更新日内权益基准。
2. 统计当前策略持仓。
3. 同步策略状态。
4. 执行风控评估。
5. 若触发硬风控，交给平仓模块处理。
6. 优先执行平仓逻辑。
7. 空仓且允许开仓时执行首仓。
8. 有持仓时先评估对冲。
9. 未对冲且允许加仓时评估加仓。
```

`OnTick` 只做日内权益更新和硬性浮亏保护。

## 风险边界

- `MaxTotalLots` 是基础仓位容量池，不是包含额外对冲后的最终绝对总仓位上限。
- 普通开仓和加仓使用 `MaxTradingLots` 限制，通常由 `MaxTotalLots - ReserveLotsForHedge` 得到。
- `MaxHedgeLots` 是额外对冲容量上限，用于普通交易容量已满时继续保护净敞口。
- 当前实现的最终总仓位容量为 `MaxTotalLots + MaxHedgeLots`，对冲单同时受 `MaxHedgeLots` 单独限制。
- 所有交易动作必须过滤 `Label` 和当前 `SymbolName`。
- 当前下单和平仓均采用异步 cBot API，并通过集中辅助逻辑处理回调结果。

## 后续扩展

- 持久化状态：通过 LocalStorage 或订单 Comment 恢复层数、首仓价格和对冲触发明细。
- 新闻过滤：在风控模块加入重大新闻前后禁开新仓。
- 更细的状态恢复：重启后根据持仓组合识别 `HedgeActive`、`Recovery` 等阶段。
- 更完整的启动校验：对自定义层数、手数和间距配置做启动时失败，而不是在执行层返回空决策。

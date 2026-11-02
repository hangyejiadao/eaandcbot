# 鲲鹏黄金趋势突破一次一单（分层版）

本目录是原 `鲲鹏黄金趋势突破一次一单.mq5` 的分层副本，原文件未修改。

## 目录结构

```text
鲲鹏黄金趋势突破一次一单_分层/
├─ 鲲鹏黄金趋势突破一次一单.mq5       # 仅保留 OnInit / OnDeinit / OnTick
└─ Include/
   ├─ 鲲鹏黄金趋势突破一次一单.mqh    # Include 汇总入口
   ├─ Config/Inputs.mqh                # 输入参数
   ├─ Core/Globals.mqh                 # 全局状态与 CTrade 对象
   ├─ Core/Utils.mqh                   # 数值、价格、手数和时间工具
   ├─ Risk/DailyRisk.mqh               # 单日收益与风险限制
   ├─ Risk/TradeGuards.mqh             # 开仓准入检查
   ├─ Strategy/Indicators.mqh          # ATR 与趋势 EMA 读取
   ├─ Strategy/BreakoutStrategy.mqh    # 阻力/支撑突破信号
   ├─ Execution/EntryExecutor.mqh      # 止损止盈计算与开仓
   ├─ Trade/PositionRepository.mqh     # 策略持仓查询与批量平仓
   ├─ Trade/PositionManager.mqh        # 保本与追踪止损
   ├─ UI/StatusPanel.mqh               # 图表状态面板
   └─ Lifecycle/Lifecycle.mqh          # 生命周期实现
```

## 说明

- `OnInit / OnDeinit / OnTick` 仅作为主文件入口，具体实现位于 `Lifecycle/Lifecycle.mqh`。
- 原策略的 40 个输入参数名称、默认值和核心交易逻辑保持不变。
- 补充了初始化失败时的指标句柄释放、指标历史数量校验、无效手数检查，以及基于 ticket 快照的批量平仓。
- 已使用 MetaEditor 编译验证：`0 errors, 0 warnings`。

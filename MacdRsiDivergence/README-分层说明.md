# MacdRsiDivergence 分层结构说明

背离判定逻辑只保留一份权威实现：cTrader 侧抽到共享核心层，指标与机器人共用；
MQL5 侧按同样的层次拆成 .mqh。判定口径与分层前完全一致（已收盘 K 线确认摆动点、
严格比较、类型码 1/2/3、隐藏背离 +10、RequireBoth 共振过滤），分层只改组织方式，不改行为。

## cTrader（Ctrader/MacdRsiDivergence/）

三个项目（共享核心层、指标、机器人）统一放在 `Ctrader/MacdRsiDivergence/` 文件夹下，下表位置均相对于该文件夹。

| 层 | 位置 | 职责 |
|---|---|---|
| 核心层·模型 | `MacdRsiDivergence.Core/DivergenceTypes.cs` | `DivergenceSettings` 参数对象、`DivergenceSignal` 信号模型 |
| 核心层·数据接口 | `MacdRsiDivergence.Core/IDivergenceDataSource.cs` | 核心层按下标读高/低/MACD/RSI 的唯一入口，与平台无关 |
| 适配层 | `MacdRsiDivergence.Core/DataSeriesDataSource.cs` | 把 cTrader 的 DataSeries 适配为数据接口 |
| 核心层·枢轴 | `MacdRsiDivergence.Core/PivotDetector.cs` | 摆动高/低点判定（纯函数） |
| 核心层·判定 | `MacdRsiDivergence.Core/DivergenceEvaluator.cs` | 一对摆动点是否构成背离 → 类型码（纯函数） |
| 核心层·引擎 | `MacdRsiDivergence.Core/DivergenceEngine.cs` | 有状态扫描：推进确认、配对、发信号 |
| 表现层 | `MacdRsiDivergenceIndicator/MacdRsiDivergenceIndicator/MacdRsiDivergence.cs` | 参数、输出序列、绘图、提示音；驱动引擎 |
| 执行层 | `MacdRsiDivergenceBot/MacdRsiDivergenceBot/MacdRsiDivergenceBot.cs` | 参数、历史回放、下单/平仓；驱动引擎 |
| 执行层·风控 | `MacdRsiDivergenceBot/MacdRsiDivergenceBot/TrailingStopManager.cs` | 分档移动止损（见下） |

核心层源码通过两个 .csproj 的链接（Link）分别编译进指标和机器人程序集，
保持 cTrader 要求的「指标与机器人独立程序集」，部署方式与分层前相同，无需额外 DLL。
指标与机器人必须分别打开各自的 .csproj 构建，不能混编。

### 分档移动止损（机器人，参数组 Trailing Stop）

阶梯式：盈利达第 N 档 Trigger，把止损移到开仓价 ± 第 N 档 Lock，依次类推，只上移不下移。

| 档 | Trigger 默认 | Lock 默认 | 含义 |
|---|---|---|---|
| 1 | 100 点 | 0 点 | 盈利 100 点 → 止损移到保本 |
| 2 | 200 点 | 100 点 | 盈利 200 点 → 锁定 100 点利润 |
| 3 | 300 点 | 200 点 | 盈利 300 点 → 锁定 200 点利润 |
| 4 | 400 点 | 300 点 | 盈利 400 点 → 锁定 300 点利润 |

- Trigger 设 0 = 关闭该档；Lock 可为负数（把止损从初始位置向保本方向收窄）。
- Lock 必须小于本档 Trigger、且大于前一档 Lock，无效档位启动时告警并自动忽略。
- 同一持仓同一档只修改一次；止损从不后退；初始止损为 0 时移动止损仍会接管并挂上止损。

## MQL5（MacdRsiDivergence/）

主文件 `MacdRsiDivergence.mq5`（v1.10）只保留 #property、输入参数、缓冲区/句柄全局量
与 OnInit / OnDeinit / OnCalculate 编排，逻辑按层拆分（包含顺序即依赖顺序）：

| 层 | 文件 | 职责 |
|---|---|---|
| 数据层 | `Include/DivergenceData.mqh` | `LoadIndicatorData`：从句柄读 MACD 主线与 RSI |
| 枢轴层 | `Include/DivergencePivot.mqh` | `IsPivotHigh` / `IsPivotLow` |
| 判定层 | `Include/DivergenceCore.mqh` | `EvaluatePair`：摆动点对背离评估（纯函数） |
| 输出层 | `Include/DivergenceOutput.mqh` | `EmitSignal` / `DrawPriceLine` / `NotifyNewSignal` |
| 扫描层 | `Include/DivergenceScanner.mqh` | `EvaluatePivots`：遍历摆动点、配对、驱动判定与输出 |

编译：把整个 `MacdRsiDivergence` 文件夹拷入 `MQL5/Indicators/`（Include 子目录与 .mq5 同级），
在 MetaEditor 打开主文件编译。MQL5 侧仍需在 MetaEditor 验证（本地无 MetaEditor 环境）。

## 验证状态

- cTrader 指标与机器人：本地以真实 cTrader.Automate 包编译，0 错误 0 警告。
- MQL5：函数分布审计通过（原 11 个函数各出现且仅出现一次），待 MetaEditor 编译确认。

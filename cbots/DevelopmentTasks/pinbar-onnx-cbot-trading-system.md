# Pinbar ONNX cBot 交易系统开发任务

## 任务状态

- 状态：开发中
- 优先级：中
- 类型：C# / cTrader cBot / ONNX / 机器学习研究
- 来源文档：`pinbar.md` V2.0
- 目标版本：`v0.1` 研究与模拟盘原型
- 当前任务：无
- 当前任务状态：`T4.1-R7` 看跌开发区 No-Go；当前数据与退出合同无生产模型候选，2025 保持封存
- 实盘状态：禁止自动实盘部署；LIVE1 仅完成高风险工程原型

## 目标

开发一个基于已收盘 Pinbar 形态和 ONNX 模型评分的 C# cTrader cBot。离线训练端负责数据、标签、训练、校准和 ONNX 导出；cBot 负责使用统一特征、ONNX Runtime 本地推理、确定性过滤、硬风控和订单执行。

系统不使用 cTrader OpenAPI、OAuth 凭证、Python 运行时预测、HTTP 模型服务或运行时网络下载。

## 适用范围

- 候选品种：XAUUSD、EURUSD、GBPUSD。
- 候选周期：M30、H1。
- cBot：C#、`cAlgo.API`、继承 `Robot`。
- 默认：`TimeZones.UTC`、`AccessRights.FullAccess`。
- 模型运行格式：ONNX，输入使用冻结顺序的 `float32` 特征张量。
- 信号事件：`OnBarClosed()`。
- 首版：单品种、单周期、唯一 `Label`、最多一笔策略仓位。
- 训练工具可以使用 Python，但不得成为 cBot 运行依赖。

品种、周期、数据范围、模型门槛和最终测试区必须在 T0.1 冻结。

## 强制边界

- 不提交账号、密码、Token、真实账户信息或敏感截图。
- 原始行情、训练集、临时模型和账户日志默认 Git 忽略。
- ONNX 文件只有通过模型契约与一致性门禁后才能作为版本化资源提交。
- cBot 不访问网络、不在线训练、不自动下载或替换模型。
- FullAccess 权限仅用于读取冻结的 ONNX 模型、元数据和 ONNX Runtime 原生组件；禁止访问任务范围外文件或未声明网络地址。
- README 必须说明 FullAccess 权限风险、允许访问的目录边界和 `AccessRights.None` 替代方案。
- 模型不能绕过止损、点差、最大持仓、交易量、保证金、日亏损和 `TradeResult` 检查。
- 禁止马丁、网格、摊平、加仓、无止损和操作其他策略或人工仓位。
- G7 通过前不得开始模拟盘观察；本任务链不授权真实账户部署。
- 每个方法、方法参数、返回值和 `[Parameter]` 属性必须具备规范要求的 XML 注释。
- 所有 cTrader 参数显示名和分组使用中文，C# 标识符保持英文。

## 架构

```text
cTrader 历史数据或受控离线行情
  -> Pinbar 识别与特征工程
  -> 标签与无泄漏时序数据集
  -> 简单模型和受控候选模型
  -> ONNX 导出与模型契约
  -> 训练端/C# 推理黄金样本一致性
  -> cBot OnBarClosed 信号
  -> 模型评分与确定性过滤
  -> 硬风控与订单执行
  -> cTrader 回测、压力测试和模拟盘观察
```

## 层层解锁规则

- 状态只能是：锁定、可开始、进行中、待验收、已通过、阻塞。
- 每次只领取一个前置条件全部通过的任务。
- 每个任务必须有代码或文档、测试与验收证据。
- 每完成一个任务立即创建独立 Git 提交，提交成功后才能领取下一任务。
- 门禁失败允许提交失败证据，但不能解锁后续任务。
- 修改已冻结的形态、特征、标签、切分、成本或 ONNX 契约后，必须重跑所有受影响门禁。
- 最终测试区只能在模型、阈值和参数全部冻结后访问一次。

## 当前解锁状态

| 层级 | 子任务 | 状态 | 前置条件 | 通过后解锁 |
| --- | --- | --- | --- | --- |
| L0 | T0.1 研究范围与成功标准冻结 | 已通过 | 无 | T0.2 |
| L0 | T0.2 Pinbar、成交与退出规则冻结 | 已通过 | T0.1 | T0.3 |
| L0 | T0.3 风控、成本与 cBot 边界冻结 | 已通过 | T0.2 | G0 |
| L1 | T1.1 cBot 解决方案骨架 | 已通过 | G0 | T1.2 |
| L1 | T1.2 ONNX Runtime 兼容性探针 | 已通过 | T1.1 | T1.3 |
| L1 | T1.3 参数、注释和资源加载门禁 | 已通过 | T1.2 | G1 |
| L2 | T2.1 历史数据获取工具 | 已通过 | G1 | T2.2 |
| L2 | T2.2 原始行情质量审计 | 已通过 | T2.1 | T2.3 |
| L2 | T2.3 数据清单、哈希与可重复性 | 已通过 | T2.2 | G2 |
| L3 | T3.1 Pinbar 识别器 | 已通过 | G2 | T3.2 |
| L3 | T3.2 统一特征计算器 | 已通过 | T3.1 | T3.3 |
| L3 | T3.3 标签生成器 | 已通过 | T3.2 | T3.4 |
| L3 | T3.4 数据集生成与泄漏审计 | 已通过 | T3.3 | G3 |
| L4 | T4.1 简单模型基线 | 已通过 | G3-R2 | T4.2 |
| L4 | T4.2 受控候选模型对照 | 已通过 | T4.1 | T4.3 |
| L4 | T4.3 概率校准与阈值冻结 | 已通过 | T4.2 | T4.4 |
| L4 | T4.4 最终样本外模型评估 | 锁定（R2 No-Go，禁止访问最终测试） | T4.3 | G4 |
| L5 | T5.1 ONNX 导出器与结构检查 | 锁定 | G4 | T5.2 |
| L5 | T5.2 ONNX 模型契约与元数据 | 锁定 | T5.1 | T5.3 |
| L5 | T5.3 C# ONNX 推理模块 | 锁定 | T5.2 | T5.4 |
| L5 | T5.4 训练端与 C# 推理一致性 | 锁定 | T5.3 | G5 |
| L6 | T6.1 离线事件驱动回测引擎 | 锁定 | G5 | T6.2 |
| L6 | T6.2 成本与成交冲突模型 | 锁定 | T6.1 | T6.3 |
| L6 | T6.3 Walk-forward 与参数敏感性 | 锁定 | T6.2 | T6.4 |
| L6 | T6.4 ONNX 模型与规则基线对照 | 锁定 | T6.3 | G6 |
| L7 | T7.1 cBot 信号和 ONNX 推理集成 | 锁定 | G6 | T7.2 |
| L7 | T7.2 订单执行与仓位风控 | 锁定 | T7.1 | T7.3 |
| L7 | T7.3 状态恢复、去重与异常保护 | 锁定 | T7.2 | T7.4 |
| L7 | T7.4 cTrader 编译与组件测试 | 锁定 | T7.3 | G7 |
| L8 | T8.1 模拟盘部署检查 | 锁定 | G7 | T8.2 |
| L8 | T8.2 30 天模拟盘观察 | 锁定 | T8.1 | T8.3 |
| L8 | T8.3 偏差、失效与项目去留评审 | 锁定 | T8.2 | G8 |

### R2 独立研究链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| R2-L0 | T0.1-R2 独立研究范围冻结 | 已通过 | R1 G3 No-Go | T2.1-R2 |
| R2-L2 | T2.1-R2 2016-2023 历史数据获取 | 已通过 | T0.1-R2 | T2.2-R2 |
| R2-L2 | T2.2-R2 原始数据质量审计 | 已通过 | T2.1-R2 | T2.3-R2 |
| R2-L2 | T2.3-R2 清单与重复性 | 已通过 | T2.2-R2 | T3.4-R2 |
| R2-L3 | T3.4-R2 数据集生成与泄漏审计 | 已通过 | T2.3-R2 | G3-R2 |
| R2-L3 | G3-R2 数据集门禁 | 已通过 | T3.4-R2 | T4.1 |
| R2-L4 | G4-R2 模型门禁提前 No-Go 评审 | 已通过（No-Go） | T4.3-R2 失败证据 | 终止 T4.4 及后续 |

### R3 独立研究链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| R3-L0 | T0.1-R3 方向分离确认范围 | 已通过 | 用户明确授权 | T3.2-R3 |
| R3-L3 | T3.2-R3 方向特征 v2 | 已通过 | T0.1-R3 | T4.1-R3 |
| R3-L4 | T4.1-R3 方向模型与阈值冻结 | 已通过 | T3.2-R3 | G4a-R3 |
| R3-L4 | G4a-R3 2024 开封前审计 | 已通过 | T4.1-R3 | T2.1-R3 |
| R3-L2 | T2.1-R3 2024 确认数据获取 | 已通过 | G4a-R3 | T2.2-R3 |
| R3-L2 | T2.2-R3 2024 数据质量 | 已通过 | T2.1-R3 | T3.4-R3 |
| R3-L3 | T3.4-R3 2024 确认数据集 | 已通过 | T2.2-R3 | T4.4-R3 |
| R3-L4 | T4.4-R3 2024 一次确认 | 已通过（交付完成，确认失败） | T3.4-R3 | G4-R3 |
| R3-L4 | G4-R3 确认模型门禁 | 已通过（结论 No-Go） | T4.4-R3 | 无；2025 及后续链终止 |

### BT1 cTrader 规则基线回测链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| BT1-L0 | T0.1-BT1 回测范围冻结 | 已通过 | 用户明确授权 | T7.1-BT1 |
| BT1-L0 | T0.2-BT1 杠杆合同修订 | 已通过 | 用户明确授权 | T7.3-BT1 |
| BT1-L0 | T0.3-BT1 数据模式与成本修订 | 已通过 | ticks 可用性诊断 | T9.1-BT1 |
| BT1-L7 | T7.1-BT1 规则基线 cBot 实现 | 已通过 | T0.1-BT1 | T7.2-BT1 |
| BT1-L7 | T7.2-BT1 编译与平台门禁 | 已通过 | T7.1-BT1 | T9.1-BT1 |
| BT1-L7 | T7.3-BT1 1:1000 杠杆强制校验 | 已通过 | T0.2-BT1、T7.2-BT1 | T9.1-BT1 |
| BT1-L7 | T7.4-BT1 点差等号数值容差修复 | 已通过 | 首次 T9.1-BT1 验收发现 | T9.1-BT1 重跑 |
| BT1-L9 | T9.1-BT1 cTrader 历史回测与报告 | 已通过（交付完成，结论 No-Go） | T7.4-BT1 | 无 |

### LIVE1 独立实盘工程链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| LIVE1-L0 | T0.1-LIVE1 实盘项目范围与安全锁 | 已通过 | 用户明确授权 | T7.1-LIVE1 |
| LIVE1-L7 | T7.1-LIVE1 实盘项目实现 | 已通过 | T0.1-LIVE1 | T7.2-LIVE1 |
| LIVE1-L7 | T7.2.1-LIVE1 LocalStorage Key 修复 | 已通过 | T7.2-LIVE1 烟雾发现 | T7.2-LIVE1 重跑 |
| LIVE1-L7 | T7.2-LIVE1 测试与平台门禁 | 已通过 | T7.2.1-LIVE1 | 无；人工评审 |

### R4 ONNX 生产候选研究链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| R4-L0 | T0.1-R4 ONNX 生产候选研究范围 | 已通过 | 用户明确授权 | T4.1-R4 |
| R4-L4 | T4.1-R4 训练、阈值与 ONNX 冻结 | 已完成（No-Go） | T0.1-R4 | 无；终止 R4 |
| R4-L4 | T4.4-R4 2025 一次样本外门禁 | 锁定 | T4.1-R4 | T5.1-R4 |
| R4-L5 | T5.1-R4 生产 IModelScorer 与决策链 | 锁定 | T4.4-R4 | T7.1-ONNXLIVE1 |
| R4-L7 | T7.1-ONNXLIVE1 独立 ONNX 实盘 cBot | 锁定 | T5.1-R4 | T7.2-ONNXLIVE1 |
| R4-L7 | T7.2-ONNXLIVE1 平台门禁 | 锁定 | T7.1-ONNXLIVE1 | 无；人工评审 |

### R5 Net-R 树桩 ONNX 研究链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| R5-L0 | T0.1-R5 Net-R 树桩研究范围 | 已通过 | R4 No-Go；用户授权 | T3.2-R5 |
| R5-L3 | T3.2-R5 时间与趋势特征 v3 | 已通过 | T0.1-R5 | T4.1-R5 |
| R5-L4 | T4.1-R5 训练、阈值与 ONNX 冻结 | 已完成（No-Go） | T3.2-R5 | 无；终止 R5 |
| R5-L4 | T4.4-R5 2025 一次样本外门禁 | 锁定 | T4.1-R5 | T5.1-R5 |
| R5-L5 | T5.1-R5 IModelScorer 与决策链 | 锁定 | T4.4-R5 | T7.1-ONNXLIVE1 |
| R5-L7 | T7.1-ONNXLIVE1 独立 ONNX 实盘 cBot | 锁定 | T5.1-R5 | T7.2-ONNXLIVE1 |
| R5-L7 | T7.2-ONNXLIVE1 平台门禁 | 锁定 | T7.1-ONNXLIVE1 | 无；人工评审 |

### R6 受限 LightGBM ONNX 研究链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| R6-L0 | T0.1-R6 LightGBM ONNX 研究范围 | 已通过 | R5 No-Go；用户授权 | T4.1-R6 |
| R6-L4 | T4.1-R6 训练、阈值与 ONNX 冻结 | 已完成（No-Go） | T0.1-R6 | 无；终止 R6 |
| R6-L4 | T4.4-R6 2025 一次样本外门禁 | 锁定 | T4.1-R6 | T5.1-R6 |
| R6-L5 | T5.1-R6 IModelScorer 与决策链 | 锁定 | T4.4-R6 | T7.1-ONNXLIVE1 |
| R6-L7 | T7.1-ONNXLIVE1 独立 ONNX 实盘 cBot | 锁定 | T5.1-R6 | T7.2-ONNXLIVE1 |
| R6-L7 | T7.2-ONNXLIVE1 平台门禁 | 锁定 | T7.1-ONNXLIVE1 | 无；人工评审 |

### R7 看跌单方向 ONNX 研究链

| 层级 | 任务 | 状态 | 前置 | 解锁 |
| --- | --- | --- | --- | --- |
| R7-L0 | T0.1-R7 看跌单方向范围 | 已通过 | R4-R6 看涨 No-Go；用户授权 | T4.1-R7 |
| R7-L4 | T4.1-R7 看跌训练与 ONNX 冻结 | 已完成（No-Go） | T0.1-R7 | 无；终止 R7 |
| R7-L4 | T4.4-R7 2025 看跌样本外门禁 | 锁定 | T4.1-R7 | T5.1-R7 |
| R7-L5 | T5.1-R7 IModelScorer 与看跌决策链 | 锁定 | T4.4-R7 | T7.1-ONNXLIVE1 |
| R7-L7 | T7.1-ONNXLIVE1 独立看跌 ONNX cBot | 锁定 | T5.1-R7 | T7.2-ONNXLIVE1 |
| R7-L7 | T7.2-ONNXLIVE1 平台门禁 | 锁定 | T7.1-ONNXLIVE1 | 无；人工评审 |

## L0：研究与规则冻结

### T0.1 研究范围与成功标准冻结

- 冻结首个品种、周期、账户计价币种和至少 5 年数据范围。
- 固定训练、验证和最终测试时间区间。
- 固定最少 Pinbar 样本、验证交易、方向覆盖和年度覆盖。
- 固定规则基线、模型指标和成本后交易指标门槛。
- Precision 不得作为唯一成功标准。

### T0.2 Pinbar、成交与退出规则冻结

- 精确定义看涨、看跌、非 Pinbar 和无效 K 线。
- 固定零实体、极小实体、影线临界值和异常 OHLC 处理。
- 固定入场时点、ATR 止损止盈、信号有效期和最大持仓期。
- 固定同根 TP/SL、跳空、重复信号和双方向冲突的保守规则。

### T0.3 风控、成本与 cBot 边界冻结

- 冻结点差、手续费、滑点、掉期、交易量和保证金假设。
- 冻结单笔风险、最大持仓、日亏损和连续亏损上限。
- 冻结唯一 `Label`、`SymbolName` 和策略仓位隔离规则。
- 固定 `TimeZones.UTC`、`AccessRights.FullAccess` 和已收盘 K 线模式，并记录提权原因与访问边界。
- 明确首版不包含新闻数据、外部网络和真实账户部署。

### G0 规则门禁

T0.1-T0.3 全部通过后才能创建 cBot 解决方案。

## L1：cBot 与 ONNX 技术基础

### T1.1 cBot 解决方案骨架

- 创建 cBot、纯 C# 核心库和测试项目。
- cBot 继承 `Robot`，默认 UTC 和 FullAccess 权限。
- README 说明 FullAccess 权限用于模型与原生组件加载，禁止网络下载、目录扫描和任务范围外文件访问。
- 建立模型、特征、风控、执行和基础设施边界。
- 项目接入仓库 cBot 规范自动校验。

### T1.2 ONNX Runtime 兼容性探针

- 使用最小 ONNX 模型验证 NuGet 还原、Release 编译和 cTrader 加载。
- 验证目标框架、ONNX Runtime 版本、原生依赖和 CPU 架构。
- 验证推理会话创建、`float32` 张量输入、输出读取和资源释放。
- 记录 cTrader 实际运行结果；只通过 `dotnet build` 不足以验收。

### T1.3 参数、注释和资源加载门禁

- 验证 `.onnx` 与元数据可作为 cBot 项目资源可靠加载。
- 模型路径必须规范化并限制在配置的模型目录内，拒绝目录穿越和符号链接越界。
- 增加禁止网络调用和任务范围外文件访问的静态检查或人工审查记录。
- 每个方法和参数属性具有完整 XML 注释。
- 方法入参和返回值具有 `<param>`、`<returns>`。
- `[Parameter]` 显示名和分组全部为中文，C# 标识符使用英文。
- 模型缺失、损坏或版本错误时 cBot 启动失败且不交易。

### G1 技术可行性门禁

cTrader 内 ONNX 实际推理、资源加载、Release 编译和规范校验全部通过后，才解锁数据任务。若 ONNX Runtime 与 cTrader 不兼容，项目阻塞，不回退 OpenAPI 或远程预测服务。

## L2：历史数据

### T2.1 历史数据获取工具

- 优先使用 cTrader 内可重复导出或现有 cTrader MCP 获取历史行情。
- 统一 UTC，保存 open、high、low、close、tick_volume 和来源元数据。
- 支持分段获取、去重和升序规范化。
- 数据工具不包含账户凭证和交易逻辑。

### T2.2 原始行情质量审计

- 检查重复、乱序、缺口、非有限值、OHLC 不变量和异常零波幅。
- 区分周末、假期和真实缺失，不静默填充价格。
- 输出错误、警告和修复记录。

### T2.3 数据清单、哈希与可重复性

- 记录品种、周期、UTC 范围、行数、来源和 SHA-256。
- 同一输入与配置产生相同规范化结果。
- 行情文件保持 Git 忽略，只提交清单和审计报告。

### G2 数据门禁

数据覆盖、质量、哈希和重复运行全部通过后解锁形态与特征。

## L3：形态、特征与标签

### T3.1 Pinbar 识别器

- 实现纯规则识别，不依赖 cTrader、模型或交易状态。
- 覆盖零实体、极小实体、影线边界、异常 OHLC 和数值精度测试。

### T3.2 统一特征计算器

- 实现 body_atr、影线比、Pinbar 方向、ATR14、ADX14、RSI14、DI、MA20 斜率和价格偏离。
- 冻结字段、类型、公式、单位、可用时点、缺失值和固定顺序。
- cBot 与离线工具复用同一 C# 特征实现，或通过黄金样本证明跨语言等价。
- 只读取当前已收盘 K 线及历史窗口。

### T3.3 标签生成器

- 使用冻结观察窗口、ATR TP/SL 和成本生成标签。
- 区分未入场、仅 TP、仅 SL、超时、不确定和数据不足。
- 同根 TP/SL 保守排除或使用经验证的更高精度数据。

### T3.4 数据集生成与泄漏审计

- 按时间和事件切分训练、验证、最终测试。
- 所有统计变换只在训练区拟合。
- 检查未来数据、重叠窗口、重复样本、零方差、非有限值和类别分布。
- 输出特征版本、标签版本、切分边界与最终测试封存元数据。

### G3 数据集门禁

形态、特征、标签、可重复性和泄漏审计全部通过后解锁训练。

## L4：模型研究

### T4.1 简单模型基线

- 建立常数分类器和逻辑回归。
- 报告基准率、Precision、Recall、PR-AUC、ROC-AUC、Log Loss、Brier 和校准。
- 保存固定随机种子、依赖版本、系数与配置。

### T4.2 受控候选模型对照

- 在相同切分上比较可可靠导出 ONNX 的受控模型。
- 若使用 LightGBM，必须先验证转换器、opset 和 ONNX Runtime 运算符兼容性。
- 限制复杂度与搜索空间，不按验证结果持续扩模。

### T4.3 概率校准与阈值冻结

- 只使用训练和验证区选择校准与阈值。
- 满足最少候选数、交易数和多空覆盖。
- 冻结模型、特征、阈值、成本与回测参数。

### T4.4 最终样本外模型评估

- 最终测试区仅评估一次。
- 同时报告模型、概率校准、成本后交易和规则基线指标。
- 失败时进入 No-Go，不回看测试区调参。

### G4 模型门禁

模型必须提供稳定、可解释且成本后为正的样本外增量；结果不得依赖极少数交易。失败则不导出生产候选 ONNX。

## L5：ONNX 固化与 C# 推理

### T5.1 ONNX 导出器与结构检查

- 固定导出工具、版本、opset 和转换参数。
- 检查模型图、输入输出节点、形状、数据类型和所需运算符。
- 计算 ONNX SHA-256，重复导出需可解释或可重复。

### T5.2 ONNX 模型契约与元数据

- 固定模型、特征、标签和配置版本。
- 固定输入名、`float32` 形状、字段顺序和归一化参数。
- 固定输出名、概率或 logits 语义、正类索引和概率阈值。
- 模型与元数据哈希相互绑定。

### T5.3 C# ONNX 推理模块

- 推理模块不读取网络、不在线训练、不修改模型。
- 验证输入数量、顺序、有限值、形状、模型版本和输出范围。
- 异常时返回明确失败结果，禁止默认给出交易方向。
- 正确释放推理张量和会话资源。

### T5.4 训练端与 C# 推理一致性

- 使用固定黄金样本比较训练端、ONNX 参考运行和 C# 输出。
- 覆盖正常值、边界值、缺失值、错序、错误形状和模型损坏。
- 概率误差不得超过预先冻结的上限。

### G5 推理一致性门禁

模型契约、结构检查、黄金样本和异常输入全部通过后，才允许进入回测与 cBot 集成。

## L6：回测与稳健性

### T6.1 离线事件驱动回测引擎

- 严格按时间顺序处理信号、入场、持仓与退出。
- 不使用未收盘或未来 K 线。
- 输出逐笔交易、拒绝原因、净值、回撤和年度分解。

### T6.2 成本与成交冲突模型

- 纳入 Bid/Ask、点差、手续费、滑点、掉期、保证金与交易量约束。
- 同根 TP/SL、跳空和缺失行情采用保守成交规则。
- 执行成本恶化压力测试。

### T6.3 Walk-forward 与参数敏感性

- 执行多个连续训练/验证窗口。
- 检查概率阈值、ATR TP/SL、ADX 和最大持仓期邻域。
- 参数附近必须相对平滑，不采用孤立最优点。

### T6.4 ONNX 模型与规则基线对照

- 使用相同信号、成本、仓位和退出规则。
- 报告模型过滤掉的盈利与亏损交易。
- 报告 Profit Factor、最大回撤、夏普、交易数、最长连亏和每笔期望。

### G6 历史验证门禁

原文参考值为 Profit Factor >= 1.5、最大回撤 <= 15%、夏普 >= 1.2、最长连亏 <= 6。T0.1 冻结最终门槛；多个窗口及成本压力均通过后才能集成交易 cBot。

## L7：cBot 集成与硬风控

### T7.1 cBot 信号和 ONNX 推理集成

- `OnStart()` 校验参数、模型、元数据和特征版本。
- `OnBarClosed()` 只处理一次已收盘信号。
- 模型仅筛选 Pinbar 候选，不能绕过确定性状态机。
- 模型异常、数据不足或输出越界时禁止开仓。

### T7.2 订单执行与仓位风控

- 唯一 `Label`，所有操作同时匹配 `SymbolName`。
- 强制硬止损、最大点差、最大一仓、日亏损和连续亏损保护。
- 按止损距离计算、向下合法化并复核交易量风险。
- 下单、改单和平仓均检查 `TradeResult`。

### T7.3 状态恢复、去重与异常保护

- 重启后只恢复本策略、本品种仓位和最后处理信号。
- 重复 bar 事件不得产生第二笔订单。
- 模型、保证金、交易或连续错误达到阈值时进入保护模式。
- 不误操作其他策略或人工仓位。

### T7.4 cTrader 编译与组件测试

- Release 编译 0 警告、0 错误。
- 方法与参数 XML 注释门禁通过。
- 参数显示名和分组全部为中文。
- 在 cTrader 中实际加载 ONNX 并完成非交易推理冒烟测试。
- 风控、错误结果和仓位隔离组件测试通过。

### G7 cBot 门禁

编译、ONNX 实际推理、组件测试和风控审查全部通过后，才允许连接模拟账户观察。

## L8：模拟盘观察与去留

### T8.1 模拟盘部署检查

- 固定 cBot、ONNX、元数据、参数预设和唯一 `Label` 版本。
- 使用独立模拟账户与保守风险。
- 建立启动、停止、日志、健康检查和紧急停机清单。
- 禁止自动切换到真实账户。

### T8.2 30 天模拟盘观察

- 连续观察不少于 30 个自然日并达到冻结的最少信号数。
- 每日记录信号、特征、概率、拒绝、成交、滑点、错误、熔断和净值。
- 观察期间不得根据短期结果修改模型、参数或阈值。

### T8.3 偏差、失效与项目去留评审

- 比较回测和模拟盘的特征、概率、信号、成交成本与收益偏差。
- 检查模型漂移、数据漂移、ONNX 错误和 cBot 运行异常。
- 输出继续、重新训练或终止项目的 Go/No-Go 结论。

### G8 研发完成门禁

G8 通过只代表研究和模拟盘阶段完成，不授权真实账户部署。真实账户需要新的独立任务和明确授权。

## 推荐目录地图

```text
PinbarOnnxBot/
  README.md
  CHANGELOG.md
  PinbarOnnxBot.slnx
  PinbarOnnxBot/
    PinbarOnnxBot.csproj
    PinbarOnnxBot.cs
    Domain/
    Patterns/
      PinbarDetector.cs
    Features/
      FeatureSchema.cs
      FeatureCalculator.cs
    Model/
      OnnxModelRunner.cs
      ModelContract.cs
      ModelMetadata.cs
    Risk/
      PositionSizer.cs
      TradeRiskValidator.cs
      DailyRiskGuard.cs
    Execution/
      OrderExecutor.cs
      PositionStateRecovery.cs
    Infrastructure/
      SignalIdentity.cs
      StrategyLogger.cs
    Models/
      pinbar-v1.onnx
      pinbar-v1.metadata.json
  PinbarOnnxBot.Tests/
  Research/
    training/
    schemas/
    reports/
    exports/
  Backtests/
  presets/
```

## 全局验收门禁

- 遵守 `AGENTS.md` 和 `ctrader-cbot-development.md`。
- C# Release 编译和仓库自动 cBot 规范校验通过。
- 所有方法、入参、返回值和参数属性 XML 注释完整。
- 所有 cTrader 参数显示名、分组和必要单位使用中文。
- ONNX 模型、元数据、特征顺序和 cBot 版本一一对应。
- 训练端与 C# ONNX 推理黄金样本一致。
- 时间切分无随机打乱、无未来数据泄漏。
- 交易具备硬止损、合法交易量、结果检查和策略仓位隔离。
- 回测失败不得通过降低成本、减少样本或污染最终测试区修复。
- 模拟盘门禁通过前不得创建真实账户部署任务。

## 已知限制

- ONNX Runtime 的 NuGet、目标框架、原生依赖和 cTrader 沙箱兼容性必须通过 T1.2 实机验证。
- LightGBM 到 ONNX 的转换可能依赖不受当前运行时支持的运算符，因此模型类型以可验证导出和一致性为准。
- FullAccess 权限扩大文件、网络和系统访问面；模型目录边界、禁止网络调用和日志脱敏必须通过 T1.3 验证。
- 若后续确认嵌入资源可在 `AccessRights.None` 下稳定加载，可另建安全降权任务，但不改变本版默认值。
- OHLC 回测无法可靠判断同一根 K 线内止盈止损顺序。
- 历史回测和模型概率不能保证未来盈利。

## 任务状态记录模板

### 2026-07-19 G3 数据集门禁

```text
日期：2026-07-19
任务/门禁编号：G3
原状态：锁定
新状态：阻塞
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/manifests/pinbar-features-v1-2018-2023.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T3.4-dataset-generation-leakage-audit.md
验收结论：重复、非有限值、切分边界、零方差和最终测试封存均通过；验证区看涨/看跌及可成交数量通过，但有效 Pinbar 候选仅 179，低于 T0.1 冻结门槛 180。
遗留问题：当前研究范围无法合法补足 1 个验证候选；不得读取最终测试、降低门槛或放宽几何。
解锁的下一任务：无；T4.1 及后续保持锁定
Git 提交：随 T3.4 独立提交记录阻塞证据
```

### 2026-07-19 G3 数据集门禁第二次复核

```text
日期：2026-07-19
任务/门禁编号：G3
原状态：阻塞
新状态：阻塞
负责人：Codex
交付物路径：PinbarOnnxBot/Research/runs/run-20260719-2（Git 忽略）
测试或报告路径：DevelopmentTasks/PinbarONNX/T3.4-dataset-generation-leakage-audit.md；DevelopmentTasks/PinbarONNX/manifests/pinbar-features-v1-2018-2023.json
验收结论：重新获取 2023 全年并重跑生成后，候选数、入样数、审计统计和数据集 SHA-256 与第一次完全一致；验证候选仍为 179。
遗留问题：冻结门槛仍差 1 个候选，无合法的当前任务链内修复路径。
解锁的下一任务：无；T4.1 及后续保持锁定
Git 提交：G3 阻塞复核独立提交
```

### 2026-07-19 G3 数据集门禁第三次实现级复核

```text
日期：2026-07-19
任务/门禁编号：G3
原状态：阻塞
新状态：阻塞
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T3.4-dataset-generation-leakage-audit.md；pinbar-features-v1-2018-2023.json
测试或报告路径：同一 2023 原始 OHLC 的独立几何直计数与数据集逐 UTC 对照
验收结论：不经过特征和标签层仍得到 179 个验证候选（看涨 99、看跌 80）；唯一未入样候选是 2023-12-29T18:00:00Z，因标签窗口不足但已计入候选。另确认训练候选 998 也低于冻结门槛 1,000。
遗留问题：训练区差 2 个、验证区差 1 个；实现无漏计，当前任务链没有合法修复路径。
解锁的下一任务：无；T4.1 及后续保持锁定
Git 提交：G3 第三次复核独立提交
```

### 2026-07-19 T3.4 数据集生成与泄漏审计

```text
日期：2026-07-19
任务/门禁编号：T3.4
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Core/Datasets/PinbarDataset.cs；PinbarOnnxBot/PinbarResearchTool；DevelopmentTasks/PinbarONNX/manifests/pinbar-features-v1-2018-2023.json
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Datasets/PinbarDatasetTests.cs；DevelopmentTasks/PinbarONNX/T3.4-dataset-generation-leakage-audit.md
验收结论：35,423 根行情生成 1,177 候选和 1,174 入样事件；无重复、非有限值、切分越界、最终测试访问或零方差，数据集 SHA-256 已冻结。
遗留问题：134 个事件窗口重叠需在后续时序验证 purge；验证候选 179 未达到 180，G3 阻塞。
解锁的下一任务：G3 数据集门禁
Git 提交：本任务独立提交
```

### 2026-07-19 T3.3 标签生成器

```text
日期：2026-07-19
任务/门禁编号：T3.3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Core/Labels/TradeLabelGenerator.cs
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Labels/TradeLabelGeneratorTests.cs；DevelopmentTasks/PinbarONNX/T3.3-trade-label-generator-report.md
验收结论：标签器实现下一根成本后入场、ATR 止损、2R、12 根持仓、跳空、同根冲突、双向触发顺序和基础成本净 R，全部互斥状态与测试通过。
遗留问题：二分类目标映射、完整数据生成、缺口窗口排除和泄漏审计等待 T3.4；rollover 与合约佣金口径需后续回测验证。
解锁的下一任务：T3.4 数据集生成与泄漏审计
Git 提交：本任务独立提交
```

### 2026-07-19 T3.2 统一特征计算器

```text
日期：2026-07-19
任务/门禁编号：T3.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Core/Features/PinbarFeatureCalculator.cs
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Features/PinbarFeatureCalculatorTests.cs；DevelopmentTasks/PinbarONNX/T3.2-unified-feature-calculator-report.md
验收结论：pinbar-features-v1 冻结 12 项字段、顺序、类型、公式、Wilder 初始化、MA20 ATR 标准化和缺失门禁；黄金样本与未来数据隔离测试通过。
遗留问题：完整数据分布、缺口窗口排除、标签和泄漏审计等待 T3.3-T3.4；cBot 增量缓存必须证明与当前重算实现逐值一致。
解锁的下一任务：T3.3 标签生成器
Git 提交：本任务独立提交
```

### 2026-07-19 T3.1 Pinbar 识别器

```text
日期：2026-07-19
任务/门禁编号：T3.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Core/Patterns/PinbarDetector.cs
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Patterns/PinbarDetectorTests.cs；DevelopmentTasks/PinbarONNX/T3.1-pinbar-detector-report.md
验收结论：纯 C# 识别器按未舍入 double 实现 OHLC/ATR 合法性、实体比例、2.0/0.3 影线边界、互斥方向和冻结信号 ID，Release 与全部测试通过。
遗留问题：ATR14 与统一特征尚未实现；完整数据上的 Pinbar 数量和年度/方向覆盖等待 T3.2-T3.4。
解锁的下一任务：T3.2 统一特征计算器
Git 提交：本任务独立提交
```

### 2026-07-19 G2 数据门禁

```text
日期：2026-07-19
任务/门禁编号：G2
原状态：锁定
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/manifests/xauusd-h1-2018-2023.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T2.2-raw-market-data-quality-audit.md；DevelopmentTasks/PinbarONNX/T2.3-data-manifest-reproducibility-report.md
验收结论：2018-2023 训练与验证区覆盖、结构质量、异常记录、规范化清单和两轮 SHA-256 重复运行均已验证，允许进入纯规则形态研发。
遗留问题：2 个无法解释缺口和 5 根零波幅 K 线必须保守处理；2024-2025 继续封存，已暴露三天必须排除或重冻结。
解锁的下一任务：T3.1 Pinbar 识别器
Git 提交：随 T2.3 独立提交记录门禁结论
```

### 2026-07-19 T2.3 数据清单、哈希与可重复性

```text
日期：2026-07-19
任务/门禁编号：T2.3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Core/Data/HistoricalDataManifest.cs；DevelopmentTasks/PinbarONNX/manifests/xauusd-h1-2018-2023.json
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Data/HistoricalDataManifestTests.cs；DevelopmentTasks/PinbarONNX/T2.3-data-manifest-reproducibility-report.md
验收结论：两轮 72 段完整获取均得到 35,423 行、3,638,112 字节和相同 SHA-256 7088421a73aef74854f4441684e258083c0ce37530ada08f78abebceb5a410c2。
遗留问题：数据源未来回补会改变哈希并触发重审；最终测试区当前无清单且继续封存。
解锁的下一任务：G2 数据门禁
Git 提交：本任务独立提交
```

### 2026-07-19 T2.2 原始行情质量审计

```text
日期：2026-07-19
任务/门禁编号：T2.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Core/Data/HistoricalBarAuditor.cs
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Data/HistoricalBarAuditorTests.cs；DevelopmentTasks/PinbarONNX/T2.2-raw-market-data-quality-audit.md
验收结论：2018-2023 共 35,423 根 GOLD H1 行情无重复、乱序、非有限值、OHLC 不变量错误或负 tick volume；5 根零波幅和 2 个无法解释长缺口保留为警告，未填充价格。
遗留问题：2 个缺口需在 G2 前重取或接受；41 个节假日候选缺口缺少版本化经纪商 session 日历；T2.1 已暴露 2024-01-02 至 2024-01-05，最终测试必须排除或重新冻结。
解锁的下一任务：T2.3 数据清单、哈希与可重复性
Git 提交：本任务独立提交
```

### 2026-07-19 T2.1 历史数据获取工具

```text
日期：2026-07-19
任务/门禁编号：T2.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarHistoryExporter；PinbarOnnxBot/PinbarOnnxBot.Core/Data
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Data/HistoricalBarNormalizerTests.cs；DevelopmentTasks/PinbarONNX/T2.1-historical-data-acquisition-report.md
验收结论：cTrader MCP 的 GOLD h1 重叠分段获取成功；导出器统一 UTC、OHLC、tick volume 和来源元数据，纯 C# 契约完成确定性 CSV、去重、升序与路径注入防护。
遗留问题：完整 2018-2025 数据覆盖、缺口、OHLC 不变量、非有限值和零波幅尚未审计，由 T2.2 继续处理。
解锁的下一任务：T2.2 原始行情质量审计
Git 提交：本任务独立提交
```

### 2026-07-19 G1 技术可行性门禁

```text
日期：2026-07-19
任务/门禁编号：G1
原状态：锁定
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot；DevelopmentTasks/PinbarONNX/T1.2-onnx-runtime-compatibility-report.md；DevelopmentTasks/PinbarONNX/T1.3-resource-loading-gate-report.md
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests；上述两份报告
验收结论：cBot Release 构建、ONNX Runtime x64 实机推理、资源版本与哈希、路径边界、参数中文化和 XML 注释门禁全部通过。
遗留问题：正式交易模型契约、真实数据与外部模型目录尚未产生，必须在后续层级重跑对应门禁。
解锁的下一任务：T2.1 历史数据获取工具
Git 提交：随 T1.3 独立提交记录门禁结论
```

### 2026-07-19 T1.3 参数、注释和资源加载门禁

```text
日期：2026-07-19
任务/门禁编号：T1.3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Onnx/Resources；PinbarOnnxBot/PinbarOnnxBot.Onnx/ModelResourceContract.cs；PinbarOnnxBot/PinbarOnnxBot.Onnx/EmbeddedProbeResources.cs；PinbarOnnxBot/PinbarOnnxBot.Onnx/SafeModelDirectoryLoader.cs
测试或报告路径：DevelopmentTasks/PinbarONNX/T1.3-resource-loading-gate-report.md；PinbarOnnxBot/PinbarOnnxBot.Tests/Infrastructure/ModelResourceLoadingTests.cs
验收结论：嵌入模型与元数据在 cTrader 进程内加载通过；合同版本、SHA-256、允许清单、路径穿越、重解析点、缺失和未知文件均具备保守门禁。
遗留问题：正式交易模型目录和元数据由 T5.2 冻结后重跑；当前探针不代表交易模型。
解锁的下一任务：G1 技术可行性门禁
Git 提交：本任务独立提交
```

### 2026-07-19 T1.2 ONNX Runtime 兼容性探针解阻塞

```text
日期：2026-07-19
任务/门禁编号：T1.2
原状态：阻塞
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Onnx；PinbarOnnxBot/PinbarOnnxBot
测试或报告路径：DevelopmentTasks/PinbarONNX/T1.2-onnx-runtime-compatibility-report.md
验收结论：cTrader CLI 5.7.14 模拟账户实机启动成功；ONNX Runtime 1.27.1.0 在 X64 进程中输出 Score=3.6，cBot 随后主动停止且未交易。
遗留问题：LatestMajor 会因 .NET 10 移除 BinaryFormatter 导致 cTrader CLI 失败；本机必须使用 .NET 6 LatestPatch。资源路径与哈希门禁由 T1.3 验证。
解锁的下一任务：T1.3 参数、注释和资源加载门禁
Git 提交：本任务解阻塞独立提交
```

### 2026-07-19 T1.2 ONNX Runtime 兼容性探针

```text
日期：2026-07-19
任务/门禁编号：T1.2
原状态：可开始
新状态：阻塞
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.Onnx；PinbarOnnxBot/PinbarOnnxBot；PinbarOnnxBot/PinbarOnnxBot.Tests
测试或报告路径：DevelopmentTasks/PinbarONNX/T1.2-onnx-runtime-compatibility-report.md；PinbarOnnxBot/PinbarOnnxBot.Tests/Infrastructure/OnnxCompatibilityProbeTests.cs
验收结论：ONNX Runtime 1.27.1 的 net6.0/win-x64 Release 构建、原生依赖、float32 CPU 推理和资源释放已通过；cTrader 进程内实际运行未完成，因此任务不能通过。
遗留问题：CLI run/backtest 强制需要 cTrader ID、密码文件和账户号；仓库禁止保存或读取这些敏感信息。需要用户在受控模拟账户环境运行并提供脱敏日志。
解锁的下一任务：无；T1.3 与后续任务保持锁定
Git 提交：本任务阻塞证据独立提交
```

### 2026-07-19 T1.1 cBot 解决方案骨架

```text
日期：2026-07-19
任务/门禁编号：T1.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarOnnxBot.sln；PinbarOnnxBot/PinbarOnnxBot；PinbarOnnxBot/PinbarOnnxBot.Core；PinbarOnnxBot/PinbarOnnxBot.Tests；PinbarOnnxBot/README.md
测试或报告路径：PinbarOnnxBot/PinbarOnnxBot.Tests/Domain/StrategyContractTests.cs
验收结论：cBot、纯 C# Core 和测试项目边界已建立；Release 构建、自动规范校验和冻结契约测试通过；骨架不包含信号、ONNX 或交易执行。
遗留问题：cTrader Desktop 实际加载、ONNX Runtime 原生依赖和 TimeFrame 规范值等待 T1.2 实机验证。
解锁的下一任务：T1.2 ONNX Runtime 兼容性探针
Git 提交：本任务独立提交
```

### 2026-07-19 G0 规则门禁

```text
日期：2026-07-19
任务/门禁编号：G0
原状态：锁定
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-research-scope.md；DevelopmentTasks/PinbarONNX/T0.2-pinbar-execution-exit-rules.md；DevelopmentTasks/PinbarONNX/T0.3-risk-cost-cbot-boundaries.md
测试或报告路径：上述三份冻结文档
验收结论：研究范围、形态与成交退出规则、成本风控和 cBot 权限边界相互一致，最终测试区继续封存，允许创建 cBot 解决方案骨架。
遗留问题：ONNX Runtime、FullAccess 权限资源边界和 cTrader 实际 API 行为等待 L1 实机验证。
解锁的下一任务：T1.1 cBot 解决方案骨架
Git 提交：随 T0.3 独立提交记录门禁结论
```

### 2026-07-19 T0.3 风控、成本与 cBot 边界冻结

```text
日期：2026-07-19
任务/门禁编号：T0.3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.3-risk-cost-cbot-boundaries.md
测试或报告路径：DevelopmentTasks/PinbarONNX/T0.3-risk-cost-cbot-boundaries.md
验收结论：已冻结基础与压力成本、0.25% 单笔风险、单仓限制、日亏损和连续亏损熔断、唯一 Label、UTC、FullAccess 权限原因及文件和网络边界。
遗留问题：经纪商合约与成本口径、ONNX 原生依赖和 AccessRights.None 降权可行性等待后续实机验证。
解锁的下一任务：G0 规则门禁
Git 提交：本任务独立提交
```

### 2026-07-19 T0.2 Pinbar、成交与退出规则冻结

```text
日期：2026-07-19
任务/门禁编号：T0.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.2-pinbar-execution-exit-rules.md
测试或报告路径：DevelopmentTasks/PinbarONNX/T0.2-pinbar-execution-exit-rules.md
验收结论：已冻结 Pinbar 几何与等号边界、异常 OHLC、下一根开盘成交、ATR14 止损、2R 目标、12 根持仓期及同根冲突和跳空保守规则。
遗留问题：OHLC 盘中路径不可见；后续 Tick 数据只能作为独立高精度验证，不能静默改变基线。
解锁的下一任务：T0.3 风控、成本与 cBot 边界冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T0.1 研究范围与成功标准冻结

```text
日期：2026-07-19
任务/门禁编号：T0.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-research-scope.md
测试或报告路径：DevelopmentTasks/PinbarONNX/T0.1-research-scope.md
验收结论：已冻结 XAUUSD H1、USD 计价、2018-2025 数据范围、时序切分、样本覆盖及模型与成本后交易门槛；Precision 未作为唯一成功标准。
遗留问题：历史数据数量和质量等待 L2 审计；最终测试区保持封存。
解锁的下一任务：T0.2 Pinbar、成交与退出规则冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T0.1-R2 独立研究范围冻结

```text
日期：2026-07-19
任务/门禁编号：T0.1-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-R2-research-scope.md
测试或报告路径：2016-2023 MCP 月度 OHLC 的 T0.2 几何候选预审
验收结论：冻结训练 2016-2021、验证 2022-2023、最终测试 2024-2025；预审训练候选 1,165（585/580），验证 406（217/189），原数量和方向门槛不变。
遗留问题：2016-2017 尚需第二次独立获取、质量审计、清单和正式数据集门禁。
解锁的下一任务：T2.1-R2 历史数据获取
Git 提交：本任务独立提交
```

### 2026-07-19 T2.1-R2 历史数据获取

```text
日期：2026-07-19
任务/门禁编号：T2.1-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarResearchTool/Program.cs；DevelopmentTasks/PinbarONNX/T2.1-R2-historical-data-acquisition.md
测试或报告路径：两轮 Git 忽略运行目录中的 history.csv 与 manifest.json
验收结论：两轮各 96 个自然月、47,186 原始行、47,169 规范行，0 截断；范围、字节数和 SHA-256 当前一致。
遗留问题：质量、重复边界一致性和正式版本化清单等待 T2.2-R2/T2.3-R2。
解锁的下一任务：T2.2-R2 原始数据质量审计
Git 提交：本任务独立提交
```

### 2026-07-19 T2.2-R2 原始数据质量审计

```text
日期：2026-07-19
任务/门禁编号：T2.2-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarResearchTool/Program.cs；DevelopmentTasks/PinbarONNX/T2.2-R2-raw-data-quality-audit.md
测试或报告路径：两轮 Git 忽略运行目录中的 quality.json
验收结论：两轮均为 0 冲突重复、0 逆序、0 非有限、0 OHLC 错误、0 负量；5 根零波幅保留，6 个无法解释缺口显式警告。
遗留问题：假日分类缺少经纪商 session 证据；缺口警告需继承到后续数据集审计。
解锁的下一任务：T2.3-R2 清单与重复性
Git 提交：本任务独立提交
```

### 2026-07-19 T2.3-R2 清单与重复性

```text
日期：2026-07-19
任务/门禁编号：T2.3-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/manifests/xauusd-h1-2016-2023-r2.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T2.3-R2-data-manifest-reproducibility.md
验收结论：两轮 47,169 行、4,843,183 字节、范围、SHA-256 与质量审计完全一致；17 个重复边界无字段冲突。
遗留问题：5 根零波幅和 6 个无法解释缺口必须继承到数据集审计。
解锁的下一任务：T3.4-R2 数据集生成与泄漏审计
Git 提交：本任务独立提交
```

### 2026-07-19 T3.4-R2 数据集生成与泄漏审计

```text
日期：2026-07-19
任务/门禁编号：T3.4-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot.Core/Datasets/PinbarDataset.cs；PinbarResearchTool/Program.cs；pinbar-features-v1-r2-2016-2023.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T3.4-R2-dataset-generation-leakage-audit.md
验收结论：两轮候选 1,570、入样 1,565、CSV 哈希一致；0 重复、0 非有限、0 切分违规、0 零方差，方向和年度覆盖充足。
遗留问题：189 个重叠事件需在 T4 时序验证中 purge/embargo；6 个缺口警告继续保留。
解锁的下一任务：G3-R2 数据集门禁
Git 提交：本任务独立提交
```

### 2026-07-19 G3-R2 数据集门禁

```text
日期：2026-07-19
任务/门禁编号：G3-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/G3-R2-dataset-gate.md
测试或报告路径：T3.4-R2 报告与 pinbar-features-v1-r2-2016-2023.json
验收结论：训练候选 1,164、验证 406；方向、可成交标签、年度、月度、重复性和泄漏结构全部满足冻结门槛。
遗留问题：189 个重叠事件要求 T4 使用时序 purge/embargo；最终测试继续封存。
解锁的下一任务：T4.1 简单模型基线
Git 提交：本门禁独立提交
```

### 2026-07-19 T4.1-R2 简单模型基线

```text
日期：2026-07-19
任务/门禁编号：T4.1-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarModelResearch；DevelopmentTasks/PinbarONNX/models/pinbar-logistic-r2-v1.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.1-R2-simple-model-baseline.md
验收结论：常数和 L2 逻辑回归已冻结；两次输出哈希一致。逻辑回归 ROC-AUC 0.5370、PR-AUC 0.3651、Brier 0.22078、ECE 0.05069。
遗留问题：ROC-AUC 未达 0.58，0.5 阈值无正类预测；需要 T4.2 受控候选和 T4.3 校准阈值。
解锁的下一任务：T4.2 受控候选模型对照
Git 提交：本任务独立提交
```

### 2026-07-19 T4.2-R2 受控候选模型对照

```text
日期：2026-07-19
任务/门禁编号：T4.2-R2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarModelResearch；DevelopmentTasks/PinbarONNX/models/pinbar-boosted-stumps-r2-v1.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.2-R2-controlled-candidate-comparison.md
验收结论：固定 80 树桩候选完成 purged/12h embargo 时序折和验证对照；验证 ROC-AUC 0.5203，弱于逻辑回归 0.5370，失败证据保留且停止扩模。
遗留问题：所有候选 ROC-AUC 均低于 0.58；T4.3 只能评审逻辑回归校准和阈值可行性，不能修复排序不足。
解锁的下一任务：T4.3 概率校准与阈值冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T4.3-R2 概率校准与阈值可行性评审

```text
日期：2026-07-19
任务/门禁编号：T4.3-R2
原状态：可开始
新状态：已通过（交付完成，结论 No-Go）
负责人：Codex
交付物路径：PinbarModelResearch；DevelopmentTasks/PinbarONNX/models/pinbar-calibration-threshold-r2-v1.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.3-R2-calibration-threshold-review.md
验收结论：OOF Platt 与固定阈值网格已完成；0.33 阈值有 146 笔和双向覆盖，但期望 -0.1101R、PF 0.8273、回撤 24.91R、去前五笔 -25.86R，ROC-AUC 0.5370。
遗留问题：模型排序与成本后门槛失败，禁止访问最终测试区或导出交易 ONNX。
解锁的下一任务：G4-R2 模型门禁提前 No-Go 评审
Git 提交：本任务独立提交
```

### 2026-07-19 G4-R2 模型门禁提前 No-Go 评审

```text
日期：2026-07-19
任务/门禁编号：G4-R2
原状态：可开始
新状态：已通过（结论 No-Go）
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/G4-R2-model-gate-no-go.md
测试或报告路径：T4.1-R2、T4.2-R2、T4.3-R2 报告与机器可读模型证据
验收结论：所有候选 ROC-AUC <0.58；0.33 阈值完整验证期望 -0.1101R、PF 0.8273、回撤 24.91R、去前五笔 -25.86R。G4-R2 判定 No-Go。
遗留问题：无合法已解锁任务；最终测试、ONNX 交易模型、cBot 交易集成和模拟盘均禁止继续。
解锁的下一任务：无
Git 提交：本门禁独立提交
```

### 2026-07-19 T0.1-R3 方向分离确认研究范围

```text
日期：2026-07-19
任务/门禁编号：T0.1-R3
原状态：阻塞等待授权
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-R3-directional-confirmation-scope.md
测试或报告路径：同上
验收结论：冻结方向分离逻辑模型、6 项固定派生特征、2016-2023 开发、2024 一次确认、2025 最终测试及原硬门槛。
遗留问题：2024 样本能力和模型表现未知；模型冻结前禁止访问。
解锁的下一任务：T3.2-R3 方向特征 v2 实现
Git 提交：本任务独立提交
```

### 2026-07-19 T3.2-R3 方向特征 v2

```text
日期：2026-07-19
任务/门禁编号：T3.2-R3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot.Core/Features/DirectionalPinbarFeatureCalculator.cs；对应测试
测试或报告路径：DevelopmentTasks/PinbarONNX/T3.2-R3-directional-feature-v2.md
验收结论：独立 18 项 v2 向量、六项派生公式和多空镜像完成；Release 0 警告、0 错误，51/51 测试通过。
遗留问题：预测能力和方向阈值尚未验证；2024 仍禁止访问。
解锁的下一任务：T4.1-R3 方向模型与阈值冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T4.1-R3 方向模型与阈值冻结

```text
日期：2026-07-19
任务/门禁编号：T4.1-R3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarModelResearch；DevelopmentTasks/PinbarONNX/models/pinbar-directional-logistic-r3-v1.json
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.1-R3-directional-model-freeze.md
验收结论：双方向 18 特征逻辑模型、OOF Platt 和阈值 0.32/0.31 已冻结；两次输出哈希一致，2024-2025 未访问。
遗留问题：训练内年度表现不稳定，2023 集中度失败；必须由 2024 一次确认决定 Go/No-Go。
解锁的下一任务：G4a-R3 2024 开封前审计
Git 提交：本任务独立提交
```

### 2026-07-19 G4a-R3 2024 开封前审计

```text
日期：2026-07-19
任务/门禁编号：G4a-R3
原状态：锁定
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/G4a-R3-2024-unseal-audit.md
测试或报告路径：冻结模型哈希、运行目录 2024 分段扫描、Git 状态
验收结论：特征、双方向模型、Platt、阈值 0.32/0.31、成本和门槛已提交冻结；运行目录无 2024 月度数据，2025 未访问。
遗留问题：2024-01-02 至 01-05 永久排除；2024 获取后禁止修改冻结合同。
解锁的下一任务：T2.1-R3 2024 确认数据获取
Git 提交：本门禁独立提交
```

### 2026-07-19 T2.1-R3 2024 确认数据获取

```text
日期：2026-07-19
任务/门禁编号：T2.1-R3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：本机 Git 忽略的 run-r3-2024-1、run-r3-2024-2 研究运行目录
测试或报告路径：DevelopmentTasks/PinbarONNX/T2.1-R3-2024-confirmation-data-acquisition.md
验收结论：两次独立运行各 12 个分段、5,946 原始行、5,938 规范化行；时间边界、611,000 字节和 SHA-256 完全一致，未访问 2025。
遗留问题：边界重复、数值有效性和交易日历缺口尚待 T2.2-R3 独立审计。
解锁的下一任务：T2.2-R3 2024 数据质量
Git 提交：本任务独立提交
```

### 2026-07-19 T2.2-R3 2024 数据质量

```text
日期：2026-07-19
任务/门禁编号：T2.2-R3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：两次运行的 manifest.json 与 quality.json 审计产物
测试或报告路径：DevelopmentTasks/PinbarONNX/T2.2-R3-2024-data-quality.md
验收结论：两次清单和质量报告逐字一致；8 条边界重复均无冲突，结构与数值异常均为 0，8 个额外缺口均可由 2024 贵金属节假日时段解释。
遗留问题：候选、标签、污染窗口排除和方向覆盖尚待确认数据集任务验证。
解锁的下一任务：T3.4-R3 2024 确认数据集
Git 提交：本任务独立提交
```

### 2026-07-19 T3.4-R3 2024 确认数据集

```text
日期：2026-07-19
任务/门禁编号：T3.4-R3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot.Core/Datasets/PinbarDataset.cs；PinbarResearchTool；对应测试
测试或报告路径：DevelopmentTasks/PinbarONNX/T3.4-R3-2024-confirmation-dataset.md
验收结论：双运行 CSV/审计哈希一致；191 候选（108/83）、186 标签（106/80），5 个污染事件全部排除，重复、非有限和 2025 越界均为 0；53/53 测试通过。
遗留问题：模型 ROC、PR、Brier、ECE 和成本后阈值交易门槛尚未执行。
解锁的下一任务：T4.4-R3 2024 一次确认
Git 提交：本任务独立提交
```

### 2026-07-19 T4.4-R3 2024 一次确认

```text
日期：2026-07-19
任务/门禁编号：T4.4-R3
原状态：可开始
新状态：已通过（交付完成，确认失败）
负责人：Codex
交付物路径：PinbarModelResearch confirmation-r3 只读评分模式
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.4-R3-2024-confirmation-evaluation.md
验收结论：双运行输出哈希一致；ROC-AUC 0.5873、期望 0.1556R、PF 1.2757，但 ECE 0.1303 超限且看跌阈值交易仅 22 笔，未通过全部冻结门槛。
遗留问题：失败不得通过重校准、改阈值或降门槛修复；2025 禁止访问。
解锁的下一任务：G4-R3 确认模型门禁 No-Go 评审
Git 提交：本任务独立提交
```

### 2026-07-19 G4-R3 确认模型门禁 No-Go

```text
日期：2026-07-19
任务/门禁编号：G4-R3
原状态：可开始
新状态：已通过（结论 No-Go）
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/G4-R3-confirmation-model-gate-no-go.md
测试或报告路径：T3.4-R3 数据集证据、T4.4-R3 双运行确认评估
验收结论：ECE 0.1303 > 0.08，且看跌阈值交易 22 < 40；任一项均触发 No-Go，R3 正式终止。
遗留问题：2024 已被使用，不能再次作为无偏确认；2025、ONNX 交易导出、cBot 集成和模拟盘均禁止继续。
解锁的下一任务：无
Git 提交：本门禁独立提交
```

### 2026-07-19 T0.1-BT1 cTrader 规则基线回测范围

```text
日期：2026-07-19
任务/门禁编号：T0.1-BT1
原状态：无任务
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-BT1-ctrader-rule-baseline-backtest-scope.md
测试或报告路径：同上
验收结论：冻结 GOLD H1、2016-2024、10,000 USD、原始 1:500、0.5% 风险、5 pip 最大点差和规则基线 cBot；杠杆随后由 T0.2-BT1 修订为 1:1000。
遗留问题：本机尚未发现可调用的 cTrader CLI 回测入口；必须先完成可运行 cBot 和平台门禁。
解锁的下一任务：T7.1-BT1 规则基线 cBot 实现
Git 提交：本任务独立提交
```

### 2026-07-19 T7.1-BT1 规则基线 cBot 实现

```text
日期：2026-07-19
任务/门禁编号：T7.1-BT1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarRuleBaselineBot；PinbarOnnxBot.Core/Backtesting/RuleBaselineTradePlan.cs
测试或报告路径：PinbarOnnxBot.Tests/Backtesting/RuleBaselineTradePlanTests.cs；DevelopmentTasks/PinbarONNX/T7.1-BT1-rule-baseline-cbot.md
验收结论：独立历史回测专用 Robot、AccessRights.None、0.5% 风险、5 pip 点差、单仓、带保护下单和 12 根超时已实现；68/68 测试通过，Release 0 警告 0 错误。
遗留问题：尚需冻结产物哈希、复核元数据并确认本机 cTrader 回测入口。
解锁的下一任务：T7.2-BT1 编译与平台门禁
Git 提交：本任务独立提交
```

### 2026-07-19 T7.2-BT1 编译与平台门禁

```text
日期：2026-07-19
任务/门禁编号：T7.2-BT1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarRuleBaselineBot.algo；Invoke-PinbarRuleBaselineBacktest.ps1
测试或报告路径：DevelopmentTasks/PinbarONNX/T7.2-BT1-build-platform-gate.md
验收结论：独立 .algo 命名、Robot sidecar、AccessRights.None、中文参数、静态边界、68/68 测试和 CLI 5.7.14 启动脚本通过。
遗留问题：CLI 无 leverage 参数；用户已修订合同为指定模拟账户的实际 1:1000，仍需代码级强制校验。
解锁的下一任务：T7.3-BT1 1:1000 杠杆强制校验
Git 提交：本任务独立提交
```

### 2026-07-19 T0.2-BT1 回测杠杆合同修订

```text
日期：2026-07-19
任务/门禁编号：T0.2-BT1
原状态：T9.1-BT1 因 1:500 账户缺失阻塞
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.2-BT1-leverage-amendment.md
测试或报告路径：cTrader CLI accounts 对指定模拟账户的只读验证
验收结论：用户明确授权将 BT1 杠杆从 1:500 修订为 1:1000；账户为 Skilling USD 模拟账户且实际杠杆匹配，其他配置不变。
遗留问题：cBot 尚未强制验证 1:1000，产物哈希需在代码修改后重冻。
解锁的下一任务：T7.3-BT1 1:1000 杠杆强制校验
Git 提交：本任务独立提交
```

### 2026-07-19 T7.3-BT1 1:1000 杠杆强制校验

```text
日期：2026-07-19
任务/门禁编号：T7.3-BT1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：RuleBaselineRiskGate；PinbarRuleBaselineBot；新 Release .algo
测试或报告路径：DevelopmentTasks/PinbarONNX/T7.3-BT1-leverage-enforcement.md
验收结论：OnStart 强制 Account.PreciseLeverage=1000；500/1001 均拒绝，71/71 测试通过，Release 0 警告 0 错误，新产物哈希已冻结。
遗留问题：实际 ticks 数据下载、平台成交、佣金和报告指标尚待 T9.1-BT1。
解锁的下一任务：T9.1-BT1 cTrader 历史回测与报告
Git 提交：本任务独立提交
```

### 2026-07-19 T0.3-BT1 回测数据模式与成本修订

```text
日期：2026-07-19
任务/门禁编号：T0.3-BT1
原状态：ticks 完整区间无数据，2024 单年下载资源不可执行
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.3-BT1-data-mode-amendment.md；BT1 回测脚本
测试或报告路径：cTrader CLI ticks/M1 可用性诊断日志
验收结论：正式回测修订为 M1、固定 5 pip 点差和 35 USD/百万佣金；其他合同不变，报告禁止描述为 tick 精度。
遗留问题：M1 分钟内成交顺序和动态点差不可验证。
解锁的下一任务：T9.1-BT1 cTrader 历史回测与报告
Git 提交：本任务独立提交
```

### 2026-07-19 T7.4-BT1 点差等号数值容差修复

```text
日期：2026-07-19
任务/门禁编号：T7.4-BT1
原状态：T9.1-BT1 首次完整回测待验收
新状态：已通过
负责人：Codex
交付物路径：RuleBaselineRiskGate；对应边界测试
测试或报告路径：DevelopmentTasks/PinbarONNX/T7.4-BT1-spread-equality-tolerance.md
验收结论：1e-9 pip 数值容差仅接受 5 pip 表示误差；明确超限继续拒绝，73/73 测试、Release 0 警告 0 错误，新产物哈希已冻结。
遗留问题：首次报告因 162 次错误点差拒绝无效，必须用新 .algo 完整重跑。
解锁的下一任务：T9.1-BT1 完整重跑
Git 提交：本任务独立提交
```

### 2026-07-19 T9.1-BT1 cTrader 历史回测与报告

```text
日期：2026-07-19
任务/门禁编号：T9.1-BT1
原状态：可开始
新状态：已通过（交付完成，结论 No-Go）
负责人：Codex
交付物路径：PinbarOnnxBot/Backtests/BT1/output/*.html|json
测试或报告路径：DevelopmentTasks/PinbarONNX/T9.1-BT1-ctrader-backtest-report.md
验收结论：真实 cTrader M1 报告完成；1,575 笔，净利润 -7,341.68 USD，ROI -73.42%，PF 0.77，最大回撤 75.49%，规则基线 No-Go。
遗留问题：M1 与固定点差不是 tick 精度；策略严重亏损，禁止实时模拟或真实账户。
解锁的下一任务：无
Git 提交：本任务独立提交
```

### 2026-07-19 T0.1-LIVE1 Pinbar 实盘项目范围与安全锁

```text
日期：2026-07-19
任务/门禁编号：T0.1-LIVE1
原状态：BT1 No-Go，无实盘项目
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-LIVE1-live-project-scope.md
测试或报告路径：同上
验收结论：冻结独立 PinbarLiveBot、默认禁单、确认口令、0.10% 默认风险、0.25% 上限、点差/持仓/日亏损/权益/连亏/保证金硬门禁和 No-Go 风险声明。
遗留问题：交易状态机与平台适配尚未实现；不得部署或启动真实账户。
解锁的下一任务：T7.1-LIVE1 Pinbar 实盘项目实现
Git 提交：本任务独立提交
```

### 2026-07-19 T7.1-LIVE1 Pinbar 实盘项目实现

```text
日期：2026-07-19
任务/门禁编号：T7.1-LIVE1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarLiveBot；PinbarOnnxBot.Core/Live/PinbarLiveRiskGate.cs
测试或报告路径：PinbarOnnxBot.Tests/Live/PinbarLiveRiskGateTests.cs；DevelopmentTasks/PinbarONNX/T7.1-LIVE1-live-project-implementation.md
验收结论：默认禁单、确认口令、带保护下单、0.10% 风险、日亏损/权益/连亏/保证金/单仓、状态重建和 Label 隔离已实现；89/89 测试，Release 0 警告 0 错误。
遗留问题：尚未完成最终源码静态扫描、CLI 元数据和产物哈希冻结；不得部署或启动真实账户。
解锁的下一任务：T7.2-LIVE1 测试与平台门禁
Git 提交：本任务独立提交
```

### 2026-07-19 T7.2.1-LIVE1 LocalStorage Key 兼容性修复

```text
日期：2026-07-19
任务/门禁编号：T7.2.1-LIVE1
原状态：默认禁单平台烟雾测试异常
新状态：已通过
负责人：Codex
交付物路径：PinbarLiveBot.cs；ASCII 字母数字 LocalStorage keys
测试或报告路径：DevelopmentTasks/PinbarONNX/T7.2.1-LIVE1-local-storage-key-fix.md
验收结论：句点 key 改为 LIVE1UtcDate/LIVE1DayStartEquity；89/89 测试、Release 0 警告 0 错误。
遗留问题：需要重跑 cTrader 默认禁单烟雾测试确认无运行时异常。
解锁的下一任务：T7.2-LIVE1 测试与平台门禁
Git 提交：本任务独立提交
```

### 2026-07-19 T7.2-LIVE1 测试与平台门禁

```text
日期：2026-07-19
任务/门禁编号：T7.2-LIVE1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarLiveBot；最终 Release .algo
测试或报告路径：DevelopmentTasks/PinbarONNX/T7.2-LIVE1-platform-gate.md
验收结论：89/89 测试、Release 0 警告 0 错误；SDK sidecar 为 Robot/UTC/None；默认禁单平台烟雾产生 189 个 dry-run 信号、0 笔交易、0 错误、0 交易 API 日志。
遗留问题：BT1 仍为 No-Go；未验证真实成交和真实账户环境，不得自动部署或启动真实账户。
解锁的下一任务：无；仅可人工评审新的独立任务
Git 提交：本任务独立提交
```

### 2026-07-19 T0.1-R4 ONNX 生产候选研究范围

```text
日期：2026-07-19
任务/门禁编号：T0.1-R4
原状态：R3 No-Go；LIVE1 为纯规则工程原型
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-R4-onnx-production-research-scope.md
测试或报告路径：同上
验收结论：冻结 18 特征、方向 L2 逻辑模型、2019-2024 OOF、2022-2024 阈值规则、正式 ONNX 契约和 2025 一次样本外硬门禁。
遗留问题：2025 尚未访问；模型、阈值、ONNX 和哈希必须先冻结。
解锁的下一任务：T4.1-R4 训练、阈值与 ONNX 冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T4.1-R4 开发区预检 No-Go

```text
日期：2026-07-19
任务/门禁编号：T4.1-R4
原状态：可开始；2025 封存
新状态：已完成（No-Go）
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarModelResearch/Program.cs
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.1-R4-development-precheck-no-go.md
验收结论：看涨方向无合格阈值；最佳覆盖候选 0.35、181 笔、期望 -0.038639R、去最高 5 笔后 -16.817659R。模型与 ONNX 未生成，2025 未访问。
遗留问题：方向逻辑回归和冻结特征合同无法产生开发区正期望候选。
解锁的下一任务：无；R4 终止
Git 提交：本任务独立提交 No-Go 证据
```

### 2026-07-19 T0.1-R5 Net-R 树桩研究范围

```text
日期：2026-07-19
任务/门禁编号：T0.1-R5
原状态：R4 开发区 No-Go；2025 未访问
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-R5-net-r-stump-research-scope.md
测试或报告路径：同上
验收结论：冻结 26 项无未来特征、方向独立 80 树桩 net_r 回归、OOF 阈值、ONNX 契约和 2025 一次门禁。
遗留问题：特征 v3 尚未实现；2025 继续封存。
解锁的下一任务：T3.2-R5 时间与趋势特征 v3
Git 提交：本任务独立提交
```

### 2026-07-19 T3.2-R5 时间与趋势特征 v3

```text
日期：2026-07-19
任务/门禁编号：T3.2-R5
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：PinbarOnnxBot.Core/Features/R5PinbarFeatureCalculator.cs
测试或报告路径：PinbarOnnxBot.Tests/Features/R5PinbarFeatureCalculatorTests.cs；DevelopmentTasks/PinbarONNX/T3.2-R5-time-regime-features.md
验收结论：固定 26 项特征、UTC 周期编码、方向镜像、有限值和 float32 门禁已实现；93/93 测试通过。
遗留问题：预测能力、阈值与 ONNX 一致性尚未验证；2025 未访问。
解锁的下一任务：T4.1-R5 训练、阈值与 ONNX 冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T4.1-R5 开发区预检 No-Go

```text
日期：2026-07-19
任务/门禁编号：T4.1-R5
原状态：可开始；2025 封存
新状态：已完成（No-Go）
负责人：Codex
交付物路径：PinbarOnnxBot/PinbarModelResearch/Program.cs
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.1-R5-development-precheck-no-go.md
验收结论：看涨最佳覆盖阈值 -0.09、63 笔、期望 0.105884R，但去最高 5 笔后 -3.135029R，集中度门禁失败；未生成模型或 ONNX，未访问 2025。
遗留问题：深度 1 树桩表达能力不足，正收益依赖少数交易。
解锁的下一任务：无；R5 终止
Git 提交：本任务独立提交 No-Go 证据
```

### 2026-07-19 T0.1-R6 LightGBM ONNX 研究范围

```text
日期：2026-07-19
任务/门禁编号：T0.1-R6
原状态：R5 集中度 No-Go；2025 未访问
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-R6-lightgbm-onnx-research-scope.md
测试或报告路径：同上
验收结论：冻结 26 特征、方向 LightGBM net_r 回归、固定复杂度、OOF 阈值、Python/ONNX 依赖和 2025 门禁。
遗留问题：训练、ONNX 转换和开发门禁尚未执行；2025 继续封存。
解锁的下一任务：T4.1-R6 训练、阈值与 ONNX 冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T4.1-R6 开发区预检 No-Go

```text
日期：2026-07-19
任务/门禁编号：T4.1-R6
原状态：可开始；2025 封存
新状态：已完成（No-Go）
负责人：Codex
交付物路径：PinbarOnnxBot/tools/train_pinbar_r6.py；requirements-r6.txt
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.1-R6-development-precheck-no-go.md
验收结论：看涨最佳覆盖阈值 -0.03、96 笔、期望 0.011255R、去最高 5 笔后 -8.699542R；未生成模型或 ONNX，未访问 2025。
遗留问题：双方向模型中看涨侧跨模型持续失败，只能另立单方向研究假设。
解锁的下一任务：无；R6 终止
Git 提交：本任务独立提交 No-Go 证据
```

### 2026-07-19 T0.1-R7 看跌单方向 ONNX 范围

```text
日期：2026-07-19
任务/门禁编号：T0.1-R7
原状态：R4-R6 看涨侧持续 No-Go；2025 未访问
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/PinbarONNX/T0.1-R7-bearish-only-onnx-scope.md
测试或报告路径：同上
验收结论：冻结看跌单方向 LightGBM、正式 ONNX、2025 门禁和 Bullish 禁止下单边界。
遗留问题：看跌开发门禁与 ONNX 尚未执行；2025 继续封存。
解锁的下一任务：T4.1-R7 看跌训练与 ONNX 冻结
Git 提交：本任务独立提交
```

### 2026-07-19 T4.1-R7 看跌开发区预检 No-Go

```text
日期：2026-07-19
任务/门禁编号：T4.1-R7
原状态：可开始；2025 封存
新状态：已完成（No-Go）
负责人：Codex
交付物路径：PinbarOnnxBot/tools/train_pinbar_r7.py
测试或报告路径：DevelopmentTasks/PinbarONNX/T4.1-R7-development-precheck-no-go.md
验收结论：看跌最佳覆盖阈值 -0.02、67 笔、期望 0.036180R、去最高 5 笔后 -7.286477R；未生成模型或 ONNX，未访问 2025。
遗留问题：R4-R7 各模型与方向均无稳定生产候选；继续在相同开发集搜索会造成数据挖掘。
解锁的下一任务：无；R7、2025、IModelScorer 与 ONNX cBot 集成保持锁定
Git 提交：本任务独立提交 No-Go 证据
```

```text
日期：
任务/门禁编号：
原状态：
新状态：
负责人：
交付物路径：
测试或报告路径：
验收结论：
遗留问题：
解锁的下一任务：
Git 提交：
```

## 风险声明

ONNX 只解决跨语言模型推理，不解决过拟合、数据漂移、成本、滑点、流动性或交易风险。本任务链仅授权研发、回测和模拟盘验证，不构成投资建议，也不授权自动实盘部署。

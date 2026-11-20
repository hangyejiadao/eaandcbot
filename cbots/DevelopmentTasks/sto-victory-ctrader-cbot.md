# Sto Victory cTrader cBot 详细开发任务

## 任务状态

- 状态：实验 cBot 模拟部署检查通过（保留跨周期 No-Go）
- 优先级：中
- 类型：C# / cTrader cBot / 规则策略研究
- 来源规格：`StoVictory/strategy-spec.md`
- 目标版本：`v0.5` 研究（保留 v0.1-v0.4 No-Go）
- 当前任务：`T6.3 30 个交易日模拟盘观察`
- 当前任务状态：可开始，尚未领取（T6.2 已通过）
- 实盘状态：禁止自动实盘部署

## 目标

以已收盘 K 线为基础，研究并实现“长期趋势、小幅逆向回撤、Sto 强反向摆动、价格最终延伸、反转确认、均线退出”的确定性规则系统。开发顺序必须先证明规则可定义、可复现且在保守成本后具有研究价值，再实现交易 cBot。

## 适用范围

- 首轮研究一个流动性充足的外汇品种和一个主周期，具体范围由 T0.1 冻结。
- 覆盖确定性规则核心、离线回测、cTrader cBot、平台交叉验证和模拟盘观察。
- 首版只支持单品种、单周期、单仓位和已收盘 K 线信号。
- 不包含机器学习、外部数据服务、多品种扫描、新闻交易或真实账户部署。

## 强制边界

- 使用 C#、`cAlgo.API`、`Robot`、`TimeZones.UTC`、`AccessRights.None`。
- 首版单实例只处理当前 `SymbolName` 和当前 `TimeFrame`。
- 使用唯一 `Label`，最多一笔策略仓位。
- 每笔订单带硬止损；下单、平仓和修改操作检查 `TradeResult`。
- 禁止加仓、马丁、网格、摊平、无止损和自动实盘部署。
- 禁止直接复刻原文按本金倍数计算手数的方式。
- 所有方法和参数属性必须有完整 XML 注释；参数显示名和分组使用中文。
- 原文未公开的规则必须先在 T0 阶段冻结，禁止在编码过程中隐式决定。

## 层层解锁与提交规则

- 状态只能为：锁定、可开始、进行中、待验收、已通过、阻塞。
- 每次只领取一个前置条件全部通过的任务。
- 每个任务必须有交付物、测试或审查证据和验收报告。
- 每个任务完成后立即创建独立 Git 提交，提交成功后才能领取下一任务。
- 门禁失败可以提交失败证据，但不能解锁后续任务。
- 修改已冻结的形态、成交、成本或风控口径后，必须重跑所有受影响门禁。

## 任务总表

| 层级 | 任务 | 状态 | 前置条件 | 主要交付物 | 通过后解锁 |
| --- | --- | --- | --- | --- | --- |
| L0 | T0.1 研究范围与成功标准冻结 | 已通过 | 无 | 研究范围文档 | T0.2 |
| L0 | T0.2 形态、入场与退出规则冻结 | 已通过 | T0.1 | 规则契约 | T0.3 |
| L0 | T0.3 风控、成本与成交口径冻结 | 已通过 | T0.2 | 风控成本契约 | G0 |
| L1 | T1.1 历史数据获取与清单 | 已通过 | G0 | 数据工具与清单 | T1.2 |
| L1 | T1.2 数据质量与 Sto 黄金样本 | 已通过 | T1.1 | 审计报告与样本 | G1 |
| L2 | T2.1 摆动与长期趋势识别器 | 已通过 | G1 | 核心库与测试 | T2.2 |
| L2 | T2.2 小回撤与 Sto 极值识别器 | 已通过 | T2.1 | 核心库与测试 | T2.3 |
| L2 | T2.3 最终延伸与信号状态机 | 已通过 | T2.2 | 状态机与测试 | T2.4 |
| L2 | T2.4 入场、退出和重复信号规则 | 已通过 | T2.3 | 规则引擎与测试 | G2 |
| L3 | T3.1 事件驱动规则回测引擎 | 已通过 | G2 | 回测项目 | T3.2 |
| L3 | T3.2 成本、成交冲突与仓位模型 | 已通过 | T3.1 | 成交模型与测试 | T3.3 |
| L3 | T3.3 基线 A/B 对照回测 | 已通过（No-Go 证据） | T3.2 | 基线报告 | G3 |
| LR | R0.1 v0.2 恢复范围冻结 | 已通过 | G3 No-Go 后用户授权 | 恢复范围文档 | R0.2 |
| LR | R0.2 v0.2 有限参数空间冻结 | 已通过 | R0.1 | 参数研究契约 | R1 |
| LR | R1 仅开发区参数研究与候选冻结 | 已通过（No-Go 证据） | R0.2 | 参数研究报告 | R2 |
| LR | R2 2024 一次验证 | 锁定 | R1 | 恢复验证报告 | GR |
| LR3 | R3.0 v0.3 第二次恢复契约 | 已通过 | R1 No-Go 后用户授权 | v0.3 契约 | R3.1 |
| LR3 | R3.1 v0.3 开发区参数研究 | 已通过（No-Go 证据） | R3.0 | v0.3 参数报告 | R3.2 |
| LR3 | R3.2 2024 一次验证 | 锁定 | R3.1 | v0.3 验证报告 | GR3 |
| LR4 | R4.0 用户授权集中度修订 | 已通过 | 用户明确授权 | 修订记录 | R4.1 |
| LR4 | R4.1 按 55% 门槛重新冻结候选 | 已通过 | R4.0 | 候选冻结报告 | R4.2 |
| LR4 | R4.2 2024 一次验证 | 已通过（No-Go 证据） | R4.1 | 授权恢复验证 | GR4 |
| LBF | BF4.1 修复配置化 Sto 确认阈值 | 已通过 | 用户要求修复 | 核心修复、测试与影响报告 | C3.1 |
| LCR | C3.1 修复后重跑 v0.3 开发区研究 | 已通过 | BF4.1 | 修正后参数研究报告 | C4.1 |
| LCR | C4.1 修复后重新冻结唯一候选 | 已通过 | C3.1 | 修正后候选冻结报告 | C4.2 |
| LCR | C4.2 修复后重跑 2024 验证 | 已通过（No-Go 证据） | C4.1 | 修正后验证报告 | GCR |
| LR5 | R5.0 v0.4 结构恢复契约 | 已通过 | 用户授权新策略版本 | v0.4 契约 | R5.1 |
| LR5 | R5.1 v0.4 结构模式实现 | 已通过 | R5.0 | 核心实现与测试 | R5.2 |
| LR5 | R5.2 六变体开发区研究 | 已通过（No-Go 证据） | R5.1 | 结构研究报告 | R5.3 |
| LR5 | R5.3 冻结唯一 v0.4 候选 | 锁定 | R5.2 | 候选冻结报告 | R5.4 |
| LR5 | R5.4 2025 一次最终测试 | 锁定 | R5.3 | 最终测试报告 | GR5 |
| LR6 | R6.0 v0.5 密度与止损恢复契约 | 已通过 | 用户要求持续修复解锁 | v0.5 契约 | R6.1 |
| LR6 | R6.1 紧止损策略实现 | 已通过 | R6.0 | 风控实现与测试 | R6.A |
| LR6 | R6.A M15/M5 周期扩展修订 | 已通过 | R6.1 + 用户授权 | 周期研究契约 | R6.B |
| LR6 | R6.B M15 开发数据获取与审计 | 已通过 | R6.A | M15 数据清单与审计 | R6.2 |
| LR6 | R6.2 M15 48 组开发区研究 | 已通过（No-Go 证据） | R6.B | 参数研究报告 | R6.3 |
| LR6 | R6.3 冻结唯一 v0.5 候选 | 锁定 | R6.2 | 候选冻结报告 | R6.4 |
| LR6 | R6.4 2025 一次最终测试 | 锁定 | R6.3 | 最终测试报告 | GR6 |
| LR7 | R7.0 M5 独立研究契约 | 已通过 | R6.2 M15 No-Go | M5 契约 | R7.1 |
| LR7 | R7.1 M5 开发数据获取与审计 | 已通过 | R7.0 | M5 数据清单与审计 | R7.2 |
| LR7 | R7.2 M5 16 组开发区研究 | 已通过（No-Go 证据） | R7.1 | M5 参数报告 | R7.3 |
| LR7 | R7.3 冻结唯一 M5 候选 | 锁定 | R7.2 | 候选冻结报告 | R7.4 |
| LR7 | R7.4 M5 2025 一次最终测试 | 锁定 | R7.3 | 最终测试报告 | GR7 |
| LR8 | R8.0 未验证实验 cBot 开发授权 | 已通过 | 用户明确放开业绩门禁 | 实验授权与边界 | T5.1 |
| L4 | T4.1 样本外与 Walk-forward | 锁定 | GR4 | 稳健性报告 | T4.2 |
| L4 | T4.2 参数敏感性与成本压力 | 锁定 | T4.1 | 压力测试报告 | G4 |
| L5 | T5.1 cBot 解决方案与参数骨架 | 已通过 | G4 或 R8.0 实验授权 | cBot/Core/Tests | T5.2 |
| L5 | T5.2 信号与状态恢复集成 | 已通过 | T5.1 | 信号集成 | T5.3 |
| L5 | T5.3 风控、订单与退出管理 | 已通过 | T5.2 | 交易执行模块 | T5.4 |
| L5 | T5.4 编译、组件和静态门禁 | 已通过 | T5.3 | 验收报告 | G5 |
| L6 | T6.1 cTrader 回测交叉验证 | 已通过 | G5 | 平台回测报告 | T6.2 |
| L6 | T6.2 模拟盘部署检查 | 已通过 | T6.1 | 部署检查表 | T6.3 |
| L6 | T6.3 30 个交易日模拟盘观察 | 可开始 | T6.2 | 模拟盘记录 | T6.4 |
| L6 | T6.4 偏差与项目去留评审 | 锁定 | T6.3 | Go/No-Go 报告 | G6 |

## L0：规则与研究边界

### T0.1 研究范围与成功标准冻结

工作内容：

- 固定首个品种、周期、账户计价币种和至少 5 年 UTC 数据范围。
- 固定开发区、验证区和最终测试区，禁止随机切分。
- 固定最少原始形态数、有效交易数、多空覆盖和年度覆盖门槛。
- 固定规则基线指标：成本后每笔期望、Profit Factor、最大回撤、最长连亏和交易数。
- 明确文章示例和业绩陈述仅作研究来源，不作成功标准。

交付物：`DevelopmentTasks/StoVictory/T0.1-research-scope.md`。

验收：数据范围、时间切分、成功与停止标准均可直接执行，无“表现较好”等主观表述。

### T0.2 形态、入场与退出规则冻结

工作内容：

- 固定 Sto 参数、主线定义、超买超卖阈值和等号边界。
- 固定摆动点算法、长期趋势、小回撤、最终延伸和形态超时公式。
- 在基线 A 与基线 B 中冻结首个规则版本，另一个保留为预注册对照。
- 固定影线突破或收盘突破，不允许回测后混用。
- 固定均线类型、周期、收盘穿越口径、时间退出和冷却规则。
- 固定同根完成多个事件时的保守处理。

交付物：`DevelopmentTasks/StoVictory/T0.2-strategy-contract.md`。

验收：给定 OHLC 与指标序列，人工可以唯一判断每个状态转换、入场和退出。

### T0.3 风控、成本与成交口径冻结

工作内容：

- 固定单笔风险、最大持仓、日亏损、连续亏损、点差和保证金门槛。
- 固定止损锚点与 ATR 缓冲，禁止无止损交易。
- 固定 Bid/Ask、佣金、滑点、掉期、跳空和最小交易量口径。
- 固定唯一 `Label`、仓位隔离、重启恢复和连续错误保护。
- 明确不实现加仓、多品种扫描、新闻过滤和真实账户部署。

交付物：`DevelopmentTasks/StoVictory/T0.3-risk-cost-boundaries.md`。

验收：最坏单笔计划风险可计算，所有交易成本有单位和来源，异常时默认不交易。

### G0 规格门禁

T0.1-T0.3 全部通过后才能获取研究数据或编写策略核心代码。

## L1：数据与指标一致性

### T1.1 历史数据获取与清单

- 使用 cTrader 可重复导出或仓库认可的数据入口获取 OHLC、tick volume、点差或可用的 Bid/Ask 数据。
- 统一 UTC、升序、去重，记录品种、周期、范围、行数、来源和 SHA-256。
- 原始行情保持 Git 忽略，只提交获取工具、清单和使用说明。
- 重复运行相同输入应产生相同规范化结果。

### T1.2 数据质量与 Sto 黄金样本

- 审计重复、乱序、缺口、非有限值、OHLC 不变量和异常零波幅。
- 区分周末、假期和真实缺失，不静默填充价格。
- 从 cTrader 图表选择至少 20 个时间点，记录 `%K`、`%D` 和参数。
- 比较核心库与 cTrader 指标输出，误差上限在 T0.2 冻结。
- 黄金样本同时覆盖超买、超卖、交叉、阈值等号和历史不足。

### G1 数据门禁

数据质量、哈希、重复性和 Sto 数值一致性通过后，才能实现形态识别。

## L2：确定性信号核心

### T2.1 摆动与长期趋势识别器

- 实现不依赖 cTrader 的纯 C# 摆动点和趋势识别器。
- 所有输入按时间递增，只允许读取当前已收盘及更早 K 线。
- 测试多空镜像、阈值边界、平台期、短历史、零 ATR 和异常 OHLC。
- 输出拒绝原因，不只返回布尔值。

### T2.2 小回撤与 Sto 极值识别器

- 计算推进段、逆向回撤幅度、持续 K 线数和回撤比例。
- 识别冻结 Sto 主线是否达到极值区。
- 确保 Sto 条件发生在最终延伸前，禁止未来信息倒填。
- 测试回撤过大、过短、Sto 未达阈值和同值边界。

### T2.3 最终延伸与信号状态机

- 实现 `Idle` 至 `Expired/Cooldown` 的全部状态转换。
- 实现创新高低、ATR 缓冲、有效期和状态失效。
- 为每个形态生成稳定信号 ID，确保相同事件只处理一次。
- 测试跨日、历史缺口、连续创新极值、超时和序列重放确定性。

### T2.4 入场、退出和重复信号规则

- 实现冻结的价格确认或 Sto 交叉确认规则。
- 实现均线收盘穿越、硬止损事件和时间退出信号。
- 明确同根止损/均线退出、跳空和重复信号的优先级。
- 实现冷却与已有仓位抑制，不包含任何交易 API。

### G2 信号门禁

规则核心必须在固定序列重放中结果确定、无未来数据、多空对称且所有边界测试通过。

## L3：规则基线回测

### T3.1 事件驱动规则回测引擎

- 严格按时间依次处理指标、状态、信号、下一可成交价、持仓和退出。
- 输出逐笔交易、信号状态轨迹、拒绝原因、净值、回撤和年度统计。
- 输入相同数据和配置时结果完全一致。

### T3.2 成本、成交冲突与仓位模型

- 纳入 Bid/Ask 或保守点差、佣金、滑点、掉期和交易量合法化。
- 同根止损和均线退出按 T0.3 的保守优先级处理。
- 跳空穿越止损时按可成交价格计算，不假设按止损价无滑点成交。
- 验证单笔风险、最大持仓和日亏损保护。

### T3.3 基线 A/B 对照回测

- 在相同数据、成本和风险下分别运行价格确认与 Sto 交叉基线。
- 报告全部形态、有效信号、成交交易和各层拒绝数量。
- 报告净期望、Profit Factor、最大回撤、最长连亏、平均持仓期和年度分解。
- 保存失败结果；不得只展示较优变体。

### G3 基线研究价值门禁

至少一个预注册基线在开发区和验证区达到 T0.1 的最低样本要求，且没有明显实现错误，才允许稳健性研究。若成本后显著为负，应形成 No-Go 报告并停止 cBot 开发。

## L4：稳健性验证

### T4.1 样本外与 Walk-forward

- 在多个连续窗口执行开发、验证和前推评估。
- 最终测试区只在规则和参数冻结后访问一次。
- 分市场阶段、年度、多空方向和交易时段报告表现。
- 禁止看最终测试结果后回到规则阶段调参并再次声称样本外。

### T4.2 参数敏感性与成本压力

- 检查 Sto 周期和阈值、趋势窗口、回撤比例、ATR 缓冲、均线周期和最大持仓期邻域。
- 至少测试基准、1.5 倍和 2 倍点差/滑点成本。
- 检查收益是否依赖单一参数点、少数交易或单一年份。
- 输出参数稳定区，而不是只输出最优参数。

### G4 历史验证门禁

只有多个样本外窗口成本后为正、回撤与连亏满足冻结门槛、参数邻域相对平滑，才能开始交易 cBot。失败时项目进入 No-Go，后续任务保持锁定。

## L5：cTrader cBot 实现

### T5.1 cBot 解决方案与参数骨架

- 创建 cBot、纯 C# Core 和 Tests 项目，接入仓库规范校验。
- cBot 继承 `Robot`，使用 UTC、None 权限和唯一 `Label`。
- 参数显示名和分组全部中文，默认值与冻结配置一致。
- `OnStart()` 校验参数、数据窗口和品种能力，失败时停止且不交易。

### T5.2 信号与状态恢复集成

- 在 `OnBarClosed()` 中调用已验证的规则核心。
- 将 cTrader Bars 映射为核心不可变数据结构，不把未收盘 K 线混入信号。
- 启动时根据唯一 Label 和 Symbol 恢复策略仓位状态。
- 实现信号 ID、重复下单保护和异常状态保护。

### T5.3 风控、订单与退出管理

- 按权益风险和止损距离计算交易量，向下合法化后复核风险。
- 开仓前检查点差、持仓数、交易时段、日亏损、连续亏损和保证金。
- 下单时设置硬止损并检查 `TradeResult`。
- 在必要的实时路径管理硬保护，在已收盘事件处理均线和时间退出。
- 只操作唯一 Label 且 Symbol 匹配的仓位；不得反手或加仓。
- `OnError()` 记录错误，连续失败进入禁止开新仓状态。

### T5.4 编译、组件和静态门禁

- Release 编译 0 错误；警告必须审查并记录。
- 运行全部 Core 与 cBot 组件测试。
- 执行 `tools/Validate-CBotStandards.ps1` 或项目自动门禁。
- 静态审查权限、网络、文件访问、参数中文名、XML 注释、`TradeResult` 和 Label 隔离。
- 若本地无法在 cTrader 内编译，记录明确的人工平台验证步骤。

### G5 cBot 门禁

Release 构建、规范检查、组件测试、硬止损、交易量、隔离、去重和异常保护全部通过后，才能进行 cTrader 平台交叉验证。

## L6：平台验证与模拟盘

### T6.1 cTrader 回测交叉验证

- 使用相同品种、周期、区间、参数和成本复现离线回测。
- 对比信号时间、入场、退出、交易数和关键指标差异。
- 随机抽查至少 30 笔交易并解释所有差异。
- 无法解释的系统性差异会阻塞后续模拟盘。

### T6.2 模拟盘部署检查

- 确认版本、Label、参数预设、品种后缀、时区和交易时段。
- 确认风险值为研究级小风险，账户无同 Label 冲突实例。
- 验证停止、重启、断线恢复和市场关闭行为。
- 本任务只允许模拟账户。

### T6.3 30 个交易日模拟盘观察

- 保存每日运行、信号、拒绝、成交、滑点、错误和风控记录。
- 对比实时候选信号与回测重放结果。
- 记录至少 30 个交易日；交易样本不足时延长观察，不以日历到期代替样本。

### T6.4 偏差与项目去留评审

- 汇总回测、平台回测和模拟盘的信号及执行偏差。
- 评估成本、滑点、错误率、最大浮亏和风险保护行为。
- 给出 `Go`、`No-Go` 或“继续模拟观察”结论及证据。
- 即使 Go，本任务链也不包含自动实盘部署。

### G6 最终门禁

模拟盘观察和偏差评审通过仅表示可以另行讨论下一阶段，不代表收益承诺或实盘授权。

## 推荐目录地图

```text
StoVictory/
  README.md
  strategy-spec.md
  StoVictory.slnx
  StoVictory/
    StoVictory.csproj
    StoVictoryBot.cs
  StoVictory.Core/
    Domain/
    Indicators/
    Patterns/
    Signals/
    Backtesting/
    Risk/
  StoVictory.Tests/
  Backtests/
    presets/
    reports/
DevelopmentTasks/
  sto-victory-ctrader-cbot.md
  StoVictory/
    T0.1-research-scope.md
    ...
```

## 单任务验收记录模板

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

## 任务状态记录

```text
日期：2026-07-19
任务/门禁编号：T6.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.CBot/presets/StoVictory-H1-research.cbotset；StoVictory/tools/Validate-StoVictoryDeployment.ps1；StoVictory/Backtests/reports/T6.2-demo-deployment-check.json
测试或报告路径：DevelopmentTasks/StoVictory/T6.2-demo-deployment-check.md
验收结论：模拟账户 EURUSD H1 研究预设、UTC/None、唯一 Label、0.10% 风险和 2500 Bars 预热通过；市场关闭启动、正常停止、重启、进程中断恢复均通过，最终匹配仓位/挂单为 0/0
遗留问题：开市后的实时信号、订单拒绝、滑点和持续运行由 T6.3 记录；不授权真实账户
解锁的下一任务：T6.3
Git 提交：本次 T6.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T6.1
原状态：阻塞
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.CrossValidation；StoVictory/Backtests/reports/T6.1-ctrader-cross-validation.json；StoVictory/StoVictory.CBot/StoVictoryExperimentalBot.cs
测试或报告路径：DevelopmentTasks/StoVictory/T6.1-ctrader-cross-validation-report.md；StoVictory.Tests
验收结论：模拟账户完成 EURUSD H1 2018-2023 平台回测；48 笔离线与 49 笔平台交易中 44 笔入场时间/方向精确匹配，固定 30 笔抽查完成，价格与退出偏差落在冻结工程容差内；Release 58/58、0 警告 0 错误
遗留问题：平台 M1 与 Desktop MCP H1 数据源不同；CLI metadata 类型显示和报告后退出残留已记录；策略业绩 No-Go、2025 封存和真实账户禁令不变
解锁的下一任务：T6.2
Git 提交：本次 T6.1 修复与验收独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T6.1
原状态：可开始
新状态：阻塞
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/T6.1-ctrader-cross-validation-blocked.md
测试或报告路径：同交付物中的 CLI、包元数据和平台能力审计
验收结论：Release 包内元数据确认为 Robot/UTC，CLI 可读取 None 权限与参数；实际回测必须提供 cTrader ID、密码文件和账户号，当前连接没有 cBot 回测接口，因此未生成平台报告
遗留问题：需用户在自行控制的 cTrader Algo 模拟账户中运行回测并导出无凭据报告；CLI 外层 metadata 的 Type 显示不可靠；2025 继续封存
解锁的下一任务：无；T6.2 保持锁定
Git 提交：本次 T6.1 阻塞证据独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T5.4 / G5
原状态：可开始 / 锁定
新状态：T5.4 已通过 / 实验 G5 工程门禁已通过
负责人：Codex
交付物路径：StoVictory/tools/Validate-StoVictoryCBot.ps1；StoVictory/StoVictory.CBot/bin/Release/net6.0/StoVictory.algo（构建产物，不提交）
测试或报告路径：DevelopmentTasks/StoVictory/T5.4-cbot-static-gate-report.md；StoVictory.Tests
验收结论：完整 Release 0 警告 0 错误，57/57 测试、通用规范和专用静态门禁通过；硬止损、TradeResult、Label/Symbol 隔离、None 权限和禁用高风险机制通过
遗留问题：尚未在 cTrader UI/平台回测中加载和触发组件；策略业绩 No-Go 保持不变
解锁的下一任务：T6.1
Git 提交：本次 T5.4 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T5.3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.CBot/StoVictoryExperimentalBot.cs；StoVictory.Core/Signals/EntryRuleEvaluator.cs；ExitRuleEvaluator.cs
测试或报告路径：StoVictory.Tests；DevelopmentTasks/StoVictory/T5.3-risk-order-exit-management-report.md
验收结论：固定风险、硬止损、点差/日亏损/连亏/保证金保护、唯一仓位退出和统一 TradeResult 检查完成；Release 0 警告 0 错误，57/57 测试通过
遗留问题：尚未在 cTrader UI 或平台回测中实际触发订单；经纪商限制需 T6.1 验证
解锁的下一任务：T5.4
Git 提交：本次 T5.3 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T5.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Signals/SignalReplayEngine.cs；StoVictory/StoVictory.CBot/StoVictoryExperimentalBot.cs
测试或报告路径：StoVictory/StoVictory.Tests/Signals/SignalReplayEngineTests.cs；DevelopmentTasks/StoVictory/T5.2-signal-replay-state-recovery-report.md
验收结论：已收盘 Bars 重放、Signal ID 去重、唯一 Label/Symbol 仓位恢复和冲突保护已集成；Release 0 警告 0 错误，55/55 测试通过，无交易 API
遗留问题：T5.3 才实现订单、硬止损、交易量、退出和错误保护；尚未在 cTrader UI 运行
解锁的下一任务：T5.3
Git 提交：本次 T5.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T5.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.CBot；StoVictory/StoVictory.Core/Configuration/ExperimentalBotSettings.cs
测试或报告路径：StoVictory/StoVictory.Tests/Configuration/ExperimentalBotSettingsTests.cs；DevelopmentTasks/StoVictory/T5.1-experimental-cbot-skeleton-report.md
验收结论：UTC/None/唯一Label实验 cBot 骨架生成成功；中文参数和 XML 自动门禁通过，Release 0 警告 0 错误，Core 52/52 测试通过，无交易执行 API
遗留问题：尚未接入已收盘信号、状态重放、仓位恢复和重复信号保护；未在 cTrader UI 人工加载
解锁的下一任务：T5.2
Git 提交：本次 T5.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R8.0
原状态：H1/M15/M5 跨周期 No-Go，无已解锁开发任务
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R8.0-experimental-cbot-override.md
测试或报告路径：同交付物验收清单
验收结论：按用户明确授权，仅覆盖策略业绩前置条件并解锁实验 T5.1；No-Go、工程测试、硬止损、风控、权限和实盘禁令保持不变
遗留问题：实验原型没有统计有效性，T4 与 2025 最终测试仍未通过
解锁的下一任务：T5.1
Git 提交：本次 R8.0 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R7.2
原状态：可开始
新状态：已通过（No-Go 证据）
负责人：Codex
交付物路径：StoVictory/StoVictory.M5Research；StoVictory/Backtests/reports/R7.2-M5-parameter-research.json
测试或报告路径：DevelopmentTasks/StoVictory/R7.2-m5-parameter-research-cross-timeframe-no-go.md
验收结论：16/16 组合双跑哈希一致；2 个小幅正期望点但 0 个合格稳定候选，最佳点仅 93 笔、4 个正收益年度、年度集中度 68%、0 合格邻居
遗留问题：H1/M15/M5 均无可冻结路线；继续在同一数据调参将构成高风险数据挖掘
解锁的下一任务：无；R7.3、2025 最终测试和 T4-T6 保持锁定
Git 提交：本次 R7.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R7.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/Data/reports/EURUSD_M5_2018_2024_manifest.json；R7.1-EURUSD_M5_2018_2024_audit.json
测试或报告路径：DevelopmentTasks/StoVictory/R7.1-m5-data-acquisition-audit.md
验收结论：两次均获得 522391 根 M5 Bars，SHA-256 一致；0 冲突、0 最终重复、0 乱序、0 OHLC 错误
遗留问题：396 根零波幅、92 个盘中短缺口保留披露
解锁的下一任务：R7.2
Git 提交：本次 R7.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R7.0
原状态：R6.2 M15 No-Go
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R7.0-m5-independent-research-contract.md
测试或报告路径：同交付物冻结清单
验收结论：冻结 M5 16 个偏质量组合、独立门禁与 2025 隔离；不重复 M15 已失败的密度扩张维度
遗留问题：需获取约 52 万根 M5 开发 Bars 并审计
解锁的下一任务：R7.1
Git 提交：本次 R7.0 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R6.2
原状态：可开始
新状态：已通过（No-Go 证据）
负责人：Codex
交付物路径：StoVictory/StoVictory.V5Research；StoVictory/Backtests/reports/R6.2-v0.5-M15-parameter-research.json
测试或报告路径：DevelopmentTasks/StoVictory/R6.2-v0.5-m15-parameter-research-no-go.md
验收结论：48/48 组合双跑哈希一致；111-446 笔交易但 0 个正期望配置、0 个稳定候选
遗留问题：M15 成本后收益分布为负；不得访问 M15 2025
解锁的下一任务：R7.0 M5 独立研究契约
Git 提交：本次 R6.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R6.B
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/tools/Download-CTraderMcpHistory.ps1；Audit-TimeframeData.ps1；StoVictory/Data/reports/EURUSD_M15_2018_2024_manifest.json；R6.B-EURUSD_M15_2018_2024_audit.json
测试或报告路径：DevelopmentTasks/StoVictory/R6.B-m15-data-acquisition-audit.md
验收结论：两次均获得 174259 根 M15 Bars，SHA-256 一致；0 冲突、0 最终重复、0 乱序、0 OHLC 错误
遗留问题：10 根零波幅和 5 个盘中缺口保留；无 M15 专用 Sto 黄金样本
解锁的下一任务：R6.2
Git 提交：本次 R6.B 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R6.A
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R6.A-m15-timeframe-amendment.md
测试或报告路径：同交付物冻结清单
验收结论：优先扩展 EURUSD M15，周期独立统计；2018-2024 开发与 2025 最终数据分离，M5 仅在 M15 No-Go 后解锁
遗留问题：需从 cTrader MCP 获取 M15 2018-2024 并完成质量审计
解锁的下一任务：R6.B
Git 提交：本次 R6.A 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R6.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Backtesting/StopLossPlanner.cs；BacktestSettings.cs；RuleBacktestEngine.cs
测试或报告路径：StoVictory/StoVictory.Tests/Backtesting/RiskModelTests.cs；DevelopmentTasks/StoVictory/R6.1-tight-stop-policy-implementation.md
验收结论：Reject/Widen 两种紧止损策略完成；Widen 只向外移动止损并重新缩量，Release 49/49 通过
遗留问题：用户要求把 M15/M5 纳入下一研究，需先冻结周期数据和独立门禁
解锁的下一任务：R6.A
Git 提交：本次 R6.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R6.0
原状态：R5.2 No-Go
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R6.0-v0.5-density-risk-recovery-contract.md
测试或报告路径：同交付物冻结清单
验收结论：冻结 48 组有限研究空间；保持 PostExtension 正期望结构和 15% 成本比例上限，新增扩大止损并缩小仓位的固定风险变体
遗留问题：R6.1 需实现 WidenToCostFloor 并验证不提高风险、不移动止损靠近价格
解锁的下一任务：R6.1
Git 提交：本次 R6.0 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R5.2
原状态：可开始
新状态：已通过（No-Go 证据）
负责人：Codex
交付物路径：StoVictory/StoVictory.V4Research；StoVictory/Backtests/reports/R5.2-v0.4-structural-research.json
测试或报告路径：DevelopmentTasks/StoVictory/R5.2-v0.4-structural-research-no-go.md
验收结论：6/6 结构变体双跑哈希一致；0 个合格配置、0 个稳定候选，影线与武装极值模式均未同时改善密度和近年正期望
遗留问题：当前文章解释下结构恢复失败；2025 继续封存
解锁的下一任务：无；R5.3-R5.4 与 T4-T6 保持锁定
Git 提交：本次 R5.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R5.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Signals/SetupState.cs；SetupStateMachine.cs；EntryRuleEvaluator.cs；StoVictory.Core/Domain/StrategyParameters.cs
测试或报告路径：StoVictory/StoVictory.Tests/Signals；StoVictory/StoVictory.Tests/Domain/StrategyParametersTests.cs；DevelopmentTasks/StoVictory/R5.1-v0.4-structural-mode-implementation.md
验收结论：Close/Wick 延伸与 PostExtension/Armed Sto 极值模式已实现；Release 47/47 测试通过，0 警告、0 错误
遗留问题：六个结构变体尚未运行历史研究；Wick 模式只能使用已收盘 OHLC
解锁的下一任务：R5.2
Git 提交：本次 R5.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R5.0
原状态：C4.2 / GCR No-Go
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R5.0-v0.4-structural-recovery-contract.md
测试或报告路径：同交付物验收清单
验收结论：冻结 2 种最终延伸模式与 3 种确认模式共 6 个结构变体；数值参数、成本和风险不变，2025 继续封存
遗留问题：R5.1 需实现结构枚举、状态机和确认逻辑；WickBreak 只能从后续 K 线确认
解锁的下一任务：R5.1
Git 提交：本次 R5.0 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：C4.2 / GCR
原状态：可开始 / 锁定
新状态：C4.2 已通过（No-Go 证据）/ GCR 阻塞
负责人：Codex
交付物路径：StoVictory/Backtests/reports/C4.2-2024-corrected-validation.json
测试或报告路径：DevelopmentTasks/StoVictory/C4.2-2024-corrected-validation-no-go.md
验收结论：修复后候选在 2024 仍仅 1 笔交易，多/空 1/0，期望 -0.978628R、PF 0；修复前后验证结果相同
遗留问题：配置阈值缺陷已消除，但 2024 的形态链仍过稀；若继续需建立新策略版本，不能改判当前门禁
解锁的下一任务：无；T4.1-T6.4 保持锁定
Git 提交：本次 C4.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：C4.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/tools/Select-AuthorizedCandidate.ps1；StoVictory/Backtests/reports/C4.1-corrected-authorized-candidate.json
测试或报告路径：DevelopmentTasks/StoVictory/C4.1-corrected-authorized-candidate-freeze.md
验收结论：修正后 256 个配置中 4 个符合授权门槛且稳定；双跑哈希一致并冻结唯一候选
遗留问题：2024 为纠错重验而非完全盲测；C4.2 只能使用新候选 JSON
解锁的下一任务：C4.2
Git 提交：本次 C4.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：C3.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/Backtests/reports/C3.1-v0.3-corrected-parameter-research.json
测试或报告路径：DevelopmentTasks/StoVictory/C3.1-corrected-v0.3-parameter-research.md
验收结论：修复后 256/256 组合双跑哈希一致；原 50% 门槛仍无候选，授权 55% 门槛下有 4 个合格且具 5 个合格邻居的配置
遗留问题：需由 C4.1 从修正后结果重新计算稳定性并只冻结一个候选；2024 不再是完全盲样本
解锁的下一任务：C4.1
Git 提交：本次 C3.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：BF4.1
原状态：R4.2 / GR4 No-Go
新状态：已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Signals/EntryRuleEvaluator.cs；StoVictory/StoVictory.Core/Backtesting/RuleBacktestEngine.cs
测试或报告路径：StoVictory/StoVictory.Tests/Signals/EntryExitRuleTests.cs；DevelopmentTasks/StoVictory/BF4.1-configured-stochastic-threshold-fix.md
验收结论：修复 StochasticCross 硬编码 80/20、忽略配置阈值的缺陷；75/25 多空边界测试与全量 44 项测试通过
遗留问题：修复改变 75/25 配置的历史行为，R3.1、R4.1、R4.2 必须按修复后实现重新运行
解锁的下一任务：C3.1
Git 提交：本次 BF4.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R4.2 / GR4
原状态：可开始 / 锁定
新状态：R4.2 已通过（No-Go 证据）/ GR4 阻塞
负责人：Codex
交付物路径：StoVictory/StoVictory.AuthorizedValidation；StoVictory/Backtests/reports/R4.2-2024-authorized-validation.json
测试或报告路径：DevelopmentTasks/StoVictory/R4.2-2024-authorized-validation-no-go.md
验收结论：唯一冻结候选在 2024 基准成本下仅 1 笔成交，多/空 1/0，期望 -0.978628R、PF 0；基准门禁失败，未运行 1.5 倍成本
遗留问题：开发区表现未延续至 2024；禁止访问 2025、换参或再次提高门槛
解锁的下一任务：无；T4.1-T6.4 保持锁定
Git 提交：本次 R4.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R4.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：StoVictory/tools/Select-AuthorizedCandidate.ps1；StoVictory/Backtests/reports/R4.1-authorized-candidate.json
测试或报告路径：DevelopmentTasks/StoVictory/R4.1-authorized-candidate-freeze.md
验收结论：仅使用已提交 R3.1 结果按授权 55% 门槛重新判定；4 个配置合格且稳定，按冻结排序选出并冻结唯一候选，重复输出逐字节一致
遗留问题：候选仅有 42 笔开发区交易，且门槛为事后授权修订；R4.2 必须一次性验证 2024
解锁的下一任务：R4.2
Git 提交：本次 R4.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R4.0
原状态：R3.1 No-Go
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R4.0-authorized-concentration-amendment.md
测试或报告路径：同交付物验收清单
验收结论：经用户明确授权，仅将最大正收益年度贡献门槛从 50% 修订为 55%，其余规则不变
遗留问题：R4.1 需从已提交 R3.1 结果重新冻结唯一候选，不访问 2024
解锁的下一任务：R4.1
Git 提交：本次 R4.0 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R3.1
原状态：可开始
新状态：已通过（No-Go 证据）
负责人：Codex
交付物路径：StoVictory/StoVictory.V3Research；StoVictory/Backtests/reports/R3.1-v0.3-parameter-research.json
测试或报告路径：DevelopmentTasks/StoVictory/R3.1-v0.3-parameter-research-no-go.md
验收结论：256/256 组合两次哈希一致；近似稳定簇因最大年度贡献 50.4136% 超过冻结 50% 门槛而不合格
遗留问题：无 v0.3 候选，2024/2025 继续封存；当前文章解释下不再扩展网格
解锁的下一任务：无；R3.2 与 T4-T6 保持锁定
Git 提交：本次 R3.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R3.0
原状态：v0.2 R1 No-Go
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R3.0-v0.3-recovery-contract.md
测试或报告路径：同交付物验收清单
验收结论：v0.3 的 256 个组合、资格、邻域、排序、2024 GR3 和停止条件已冻结
遗留问题：R3.1 只允许访问 2018-2023，尚未访问 2024/2025
解锁的下一任务：R3.1
Git 提交：本次 R3.0 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R1
原状态：可开始
新状态：已通过（No-Go 证据）
负责人：Codex
交付物路径：StoVictory/StoVictory.ParameterResearch；StoVictory/Backtests/reports/R1-v0.2-parameter-research.json
测试或报告路径：DevelopmentTasks/StoVictory/R1-v0.2-parameter-research-no-go.md
验收结论：324/324 组合两次运行哈希一致；0 个资格配置，最高仅 31 笔成交且高密度配置为负期望
遗留问题：v0.2 没有候选，2024/2025 继续封存
解锁的下一任务：无；R2 与 T4-T6 保持锁定
Git 提交：本次 R1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R0.2
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R0.2-v0.2-parameter-space.md
测试或报告路径：同交付物验收清单
验收结论：324 个组合、参数语义、资格过滤、邻域稳定性、排序和平局规则已冻结
遗留问题：R1 必须运行全部组合且只使用 2018-2023
解锁的下一任务：R1
Git 提交：本次 R0.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：R0.1
原状态：G3 No-Go，无已解锁任务
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/R0.1-v0.2-recovery-scope.md
测试或报告路径：同交付物验收清单
验收结论：v0.2 使用 2018-2023 开发、2024 验证、2025 最终测试；恢复样本与性能门槛已冻结
遗留问题：有限参数空间由 R0.2 冻结，尚未访问 2024/2025 交易表现
解锁的下一任务：R0.2
Git 提交：本次 R0.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T3.3 / G3
原状态：可开始 / 锁定
新状态：T3.3 已通过 / G3 阻塞（No-Go）
负责人：Codex
交付物路径：StoVictory/StoVictory.Backtest；StoVictory/Backtests/reports/T3.3-baseline-comparison.json
测试或报告路径：DevelopmentTasks/StoVictory/T3.3-baseline-comparison-no-go.md
验收结论：两个基线开发区和验证区均 0 交易，最终延伸为 0，严重低于冻结样本门槛；按 T0.1 触发 No-Go
遗留问题：当前冻结研究假设终止；2024-2025 最终测试区继续封存
解锁的下一任务：无；T4.1-T6.4 保持锁定
Git 提交：本次 T3.3 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T3.2
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Backtesting/CostProfile.cs；ExecutionCostModel.cs；PositionSizer.cs；DailyRiskGuard.cs；RuleBacktestEngine.cs
测试或报告路径：DevelopmentTasks/StoVictory/T3.2-cost-execution-risk-report.md；ExecutionCostModelTests.cs；RiskModelTests.cs
验收结论：Release 累计 39 个测试通过，0 警告；成本、跳空、止损优先、交易量、保证金和账户锁定通过
遗留问题：固定成本与 30:1 杠杆需在 T6.1 对照实际平台
解锁的下一任务：T3.3
Git 提交：本次 T3.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T3.1
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Backtesting
测试或报告路径：DevelopmentTasks/StoVictory/T3.1-event-backtest-engine-report.md；RuleBacktestEngineTests.cs
验收结论：Release 累计 31 个测试通过，0 警告；时间顺序、下一开盘、仓位抑制和确定性通过
遗留问题：成本、Bid/Ask、仓位量和账户保护由 T3.2 实现
解锁的下一任务：T3.2
Git 提交：本次 T3.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T2.4 / G2
原状态：可开始 / 锁定
新状态：T2.4 已通过 / G2 已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Signals/EntryRuleEvaluator.cs；ExitRuleEvaluator.cs；SignalRegistry.cs
测试或报告路径：DevelopmentTasks/StoVictory/T2.4-entry-exit-dedup-report.md；EntryExitRuleTests.cs
验收结论：Release 累计 28 个测试通过，0 警告；入场、退出、去重、无未来数据和镜像门禁通过
遗留问题：成交成本、根内止损与净值由 T3.1-T3.2 实现
解锁的下一任务：T3.1
Git 提交：本次 T2.4 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T2.3
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Signals
测试或报告路径：DevelopmentTasks/StoVictory/T2.3-final-extension-state-machine-report.md；SetupStateMachineTests.cs
验收结论：Release 累计 23 个测试通过，0 警告；单步状态、延伸、超时、锚点、冷却和稳定 ID 通过
遗留问题：入场确认、退出和重复 ID 注册由 T2.4 实现
解锁的下一任务：T2.4
Git 提交：本次 T2.3 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T2.2
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Indicators/StochasticCalculator.cs；Patterns/PullbackDetector.cs
测试或报告路径：DevelopmentTasks/StoVictory/T2.2-pullback-stochastic-report.md；StoVictory/StoVictory.Tests
验收结论：Release 累计 17 个测试通过，0 警告；回撤长度、比例、Sto 极值、失效和多空镜像通过
遗留问题：跨 K 线状态生命周期由 T2.3 实现
解锁的下一任务：T2.3
Git 提交：本次 T2.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T2.1
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：StoVictory/StoVictory.Core/Domain；Indicators；Patterns
测试或报告路径：DevelopmentTasks/StoVictory/T2.1-pivot-trend-detector-report.md；StoVictory/StoVictory.Tests
验收结论：Release 11 个测试通过，0 警告；pivot 确认延迟、多空趋势和无效输入边界通过
遗留问题：真实历史样本量由 T3.3 统计
解锁的下一任务：T2.2
Git 提交：本次 T2.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T1.2 / G1
原状态：可开始 / 锁定
新状态：T1.2 已通过 / G1 已通过
负责人：Codex
交付物路径：StoVictory/tools/Audit-DataAndStochastic.ps1；StoVictory/Data/golden；StoVictory/Data/reports/T1.2-data-stochastic-audit.json
测试或报告路径：DevelopmentTasks/StoVictory/T1.2-data-quality-stochastic-report.md
验收结论：数据无重复乱序或 OHLC 错误，0 个未解释盘中缺口；100 个 cTrader Sto 点最大误差低于 3e-14
遗留问题：三根 volume=1 零波幅占位 Bar 保留并由核心输入校验拒绝；历史数据无 Bid/Ask
解锁的下一任务：T2.1
Git 提交：本次 T1.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T1.1
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：StoVictory/tools/Download-CTraderMcpHistory.ps1；StoVictory/Data/reports/EURUSD_H1_2018_2025_manifest.json
测试或报告路径：DevelopmentTasks/StoVictory/T1.1-historical-data-acquisition-report.md
验收结论：49,822 根 EURUSD H1 Bars 可重复获取，两次 SHA-256 一致，52 个窗口重叠时间戳内容一致且 0 冲突
遗留问题：缺口、OHLC、零波幅和 Sto 数值一致性由 T1.2 审计
解锁的下一任务：T1.2
Git 提交：本次 T1.1 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T0.3 / G0
原状态：可开始 / 锁定
新状态：T0.3 已通过 / G0 已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/T0.3-risk-cost-boundaries.md
测试或报告路径：同交付物中的验收清单与 G0 结论
验收结论：风险预算、硬止损、成本、Bid/Ask、跳空、同根冲突、仓位隔离、TradeResult 和恢复规则已冻结
遗留问题：固定成本与实际经纪商成本差异由 T1.1 和 T6.1 记录
解锁的下一任务：T1.1
Git 提交：本次 T0.3 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T0.2
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/T0.2-strategy-contract.md
测试或报告路径：同交付物中的可执行示例与验收清单
验收结论：Sto/ATR/EMA、无未来 pivot、趋势、回撤、最终延伸、A/B 入场、退出、超时、冷却和信号 ID 已冻结
遗留问题：指标数值一致性由 T1.2 验证；账户风控和成交侧价格由 T0.3 冻结
解锁的下一任务：T0.3
Git 提交：本次 T0.2 独立提交
```

```text
日期：2026-07-19
任务/门禁编号：T0.1
原状态：可开始
新状态：进行中 -> 已通过
负责人：Codex
交付物路径：DevelopmentTasks/StoVictory/T0.1-research-scope.md
测试或报告路径：同交付物中的验收清单
验收结论：EURUSD H1、2018-2025 时间切分、最低样本、G3/G4 成本后指标和 No-Go 条件已冻结
遗留问题：历史数据可用性和样本数量由 T1-T3 验证；最终测试区在规则与参数冻结前保持封存
解锁的下一任务：T0.2
Git 提交：本次 T0.1 独立提交
```

## 完成定义

只有同时满足以下条件，`v0.1` 才能标记完成：

1. 规则契约、成本和风控边界已经冻结。
2. 确定性核心、回测引擎和 cBot 均已实现并通过测试。
3. 样本外、Walk-forward、敏感性和成本压力结果达到预设门槛。
4. 离线回测与 cTrader 回测差异已经解释。
5. 模拟盘完成不少于 30 个交易日且样本量足够。
6. 已知限制、失败场景和 Go/No-Go 结论完整记录。
7. 没有实现加仓、马丁、网格、无止损或自动实盘部署。

## 已知限制

- 来源文章没有公开完整参数和算法，项目只能验证经预注册的量化解释，不能保证复刻原 EA。
- OHLC 数据不能可靠还原同根 K 线内的事件先后，必须采用保守成交规则或更高精度数据。
- 离线回测与 cTrader 的指标、点差和成交模型可能存在差异，需要 T6.1 单独解释。
- 若基线在成本后没有研究价值，任务链会在 G3 或 G4 进入 No-Go，不应为了完成 cBot 而继续开发。

## 风险声明

Sto 超买超卖不能预测确定性顶部或底部。策略在强趋势、跳空和流动性恶化时可能连续亏损。开发任务的目的，是用可审计数据检验来源文章中的经验假设，而不是复刻其历史业绩或承诺盈利。

# PinbarOnnxBot

## 目标

为 Pinbar ONNX cBot 建立可编译的 C# 解决方案，并提供无交易的历史行情获取工具，分离 cTrader 生命周期、纯 C# 数据契约、模型、特征、风控、执行、基础设施和自动测试。

## 当前状态

- 主任务台账当前没有可领取任务；最新研究状态为 `T4.1-R7` 看跌开发区 No-Go。
- R2-R7 均未产生通过冻结门禁的生产模型，2025 数据继续封存，不得用于追加搜索或样本外评估。
- 交易 ONNX 导出、生产 `IModelScorer`、ONNX cBot 集成和模型模拟盘链保持锁定。
- BT1 规则基线和 LIVE1 高风险工程原型已经完成各自工程验收，但策略结论仍为 No-Go，不具备盈利能力或实盘部署授权。
- 权威任务状态与逐项验收记录见 `../DevelopmentTasks/pinbar-onnx-cbot-trading-system.md`；本 README 只提供项目级摘要。

## 适用范围

- `PinbarOnnxBot`：cTrader `Robot` 入口，仅负责平台生命周期与后续适配。
- `PinbarOnnxBot.Core`：不依赖 `cAlgo.API` 或 ONNX Runtime 的纯 C# 核心契约。
- `PinbarOnnxBot.Onnx`：固定 Windows x64 ONNX Runtime 版本与最小推理探针。
- `PinbarHistoryExporter`：在 cTrader 回测中按已收盘 K 线导出 UTC OHLC 与 tick volume。
- `PinbarRuleBaselineBot`：独立的历史回测专用规则基线 Robot，只允许回测模式，不加载 ONNX。
- `PinbarLiveBot`：独立实盘工程 Robot，默认禁单并要求 No-Go 风险确认口令，包含账户级硬风控。
- `PinbarOnnxBot.Core/Patterns`：T0.2 冻结的纯 C# Pinbar 合法性、方向和信号 ID 契约。
- `PinbarOnnxBot.Core/Features`：`pinbar-features-v1` 的 12 项 Wilder/MA20 固定顺序特征与 float32 输出合同。
- `PinbarOnnxBot.Core/Labels`：下一根开盘、ATR 止损、2R、12 根持仓和基础成本的互斥标签状态机。
- `PinbarOnnxBot.Core/Datasets` 与 `PinbarResearchTool`：时间切分数据集生成、固定 CSV、SHA-256 和泄漏审计。
- `PinbarOnnxBot.Tests`：冻结契约与后续纯逻辑测试。
- 首版研究规范名为 `XAUUSD H1`，当前模拟账户的 `Gold vs US Dollar` 经纪商符号别名为 `GOLD`；使用 UTC 和唯一标签 `EAHubs.PinbarOnnx.XAUUSD.H1.v1`。

## 边界

原 `PinbarOnnxBot` 仍是无交易的 ONNX 兼容性骨架。用户另行授权的 `PinbarRuleBaselineBot` 是独立历史回测专用项目，包含 Pinbar 规则下单与超时平仓，但不使用模型，并在实时模式或真实账户上主动停止。`PinbarLiveBot` 是另一个独立的高风险工程原型，具备订单与账户级风控代码，但默认禁单；其工程验收不代表策略通过模型门禁，也不授权自动实盘部署。

## 权限说明

cBot 按冻结任务使用 `AccessRights.FullAccess`，仅为 T1.2-T1.3 验证受控 ONNX 模型、元数据和原生组件加载预留。FullAccess 权限扩大文件、网络和系统访问面；当前代码不读写文件、不访问网络，也不启动外部进程。

后续资源加载只能访问一个规范化模型根目录内的允许文件，必须拒绝路径穿越、重解析点越界、未知文件和模型哈希不匹配。若实机确认嵌入模型和依赖可在 `AccessRights.None` 下稳定加载，应建立独立降权任务并优先采用 None。

T1.3 已实现嵌入探针的 JSON 契约与 SHA-256 校验，以及正式外部模型使用的 `SafeModelDirectoryLoader`。加载器不接受子目录或任意路径，只读取明确允许的文件名，并拒绝重解析点、缺失文件和哈希不匹配。

## 参数说明

| 参数 | 默认值 | 边界 | 用途 |
| --- | --- | --- | --- |
| 单笔风险百分比 | 0.25 | 0.01-0.25 | 后续风险模块允许使用的权益风险上限 |
| 最大点差(pip) | 35 | 0.1-35 | 超过时拒绝信号且不追单 |
| 数据分段名称 | segment | 1-64 个 ASCII 字母、数字、短横线或下划线 | 标识分段导出文件且拒绝路径注入 |

## 历史数据导出

`PinbarHistoryExporter` 仅接受 `GOLD/XAUUSD H1` 冻结范围。它在回测停止时对分段数据按 UTC 开盘时间去重、升序，并写出无 BOM、LF 换行的确定性 CSV：

```text
%TEMP%/EAHubs/PinbarOnnx/Raw/XAUUSD_Hour_<first>_<last>_<segment>.csv
```

字段固定为 `open_time_utc,open,high,low,close,tick_volume,canonical_symbol,broker_symbol,timeframe,source`。输出位于工作区外；仓库内 `PinbarOnnxBot/Research/exports/raw/` 和生成数据集也被 Git 忽略。工具不读取账户凭证、不调用交易 API，cTrader CLI 的登录参数由用户在仓库外管理。

## 构建与测试

```powershell
dotnet build PinbarOnnxBot/PinbarOnnxBot.sln -c Release
dotnet test PinbarOnnxBot/PinbarOnnxBot.Tests/PinbarOnnxBot.Tests.csproj -c Release
```

根目录 `Directory.Build.targets` 会在 cBot 构建前执行参数中文化与 XML 注释门禁。

## 验收门禁

- Release 构建成功，cBot 规范校验通过。
- Core 不引用 `cAlgo.API` 或 ONNX 包，ONNX 依赖隔离在 `PinbarOnnxBot.Onnx`。
- 测试验证冻结品种、周期、标签、风险、点差常量和 float32 推理输出。
- 原 `PinbarOnnxBot` 兼容性骨架没有交易执行或网络代码；独立 `PinbarRuleBaselineBot` 与 `PinbarLiveBot` 的交易边界按各自任务验收。
- cTrader CLI 5.7.14 模拟账户实机探针已通过：ONNX Runtime 1.27.1.0、X64、Score 3.6，随后主动停止且未交易。
- 历史导出器 Release 编译通过；纯 C# 测试覆盖分段去重、UTC、确定性 CSV、元数据转义和文件名路径注入。
- cTrader Desktop MCP 已验证 `GOLD h1` 分段历史行情可重复获取，返回 OHLC、tick volume 和 UTC 时间戳。

## 已知限制

- 当前实机结论只覆盖 Windows x64、cTrader CLI 5.7.14 和 .NET 6 LatestPatch 环境。
- `TimeFrame.ToString()` 的目标环境规范值需在 T1.2 实机确认；不匹配时骨架会保守停止。
- 正式交易模型契约和部署目录尚未冻结，需在 T5.2 使用真实模型重新验证加载边界。
- T2.1 只负责获取与规范化；缺口、OHLC 不变量、非有限值和异常零波幅属于 T2.2 质量审计，不在导出时静默修复。
- T2.2 对 2018-2023 的 35,423 根 `GOLD H1` 完成结构审计；保留 5 根零波幅低量 K 线和 2 个无法解释的长缺口警告，未填充或改写价格。
- T2.3 已冻结训练与验证区清单：35,423 行、3,638,112 字节、SHA-256 `7088421a73aef74854f4441684e258083c0ce37530ada08f78abebceb5a410c2`；两轮完整获取结果一致。
- T3.1 已实现无 epsilon 的 Pinbar 识别器，覆盖冻结几何、无效原因、理论方向冲突和唯一信号 ID。
- T3.2 已冻结 ATR14、ADX14、RSI14、DI、MA20 与 Pinbar 几何的 12 项统一特征；Core 实现由离线工具和后续 cBot 共同复用。
- T3.3 已实现多空一致的成本后标签器，保留 TP、SL、Timeout、跳空未入场、仓位冲突、无效、数据不足和规则冲突。
- T3.4 生成 1,174 个训练/验证样本且结构审计通过，但训练区只有 998 个有效 Pinbar（门槛 1,000）、验证区只有 179 个（门槛 180），因此 R1 G3 判定 No-Go。独立几何直计数确认不存在特征层漏计。
- R1 G3 No-Go 后建立了独立 `pinbar-research-r2`：训练 2016-2021、验证 2022-2023；其正式数据重复性、质量和数据集门禁均已完成。
- T2.1-R2 已取得两轮 2016-2023 月度数据：每轮 47,169 规范行、4,843,183 字节，当前 SHA-256 均为 `84b1c5f80d6eb4a00d73857638c7c4e996eaa6edfadc7c3f291d4baf789f5e23`。
- T2.2-R2 两轮质量审计一致：17 个边界重复均无冲突，结构与数值错误为 0；保留 5 根零波幅和 6 个无法解释缺口警告。
- T2.3-R2 已冻结 `xauusd-h1-2016-2023-r2.json`，两轮范围、47,169 行、4,843,183 字节、SHA-256 和质量审计完全一致。
- T3.4-R2 已生成 1,565 个样本（训练 1,161、验证 404），两轮 CSV SHA-256 为 `8cdcb7c92f3c13f03b86052d9defaf1e81a1d8bdd092bde451efb6b24144e5f0`，结构与泄漏审计通过。
- G3-R2 已通过原冻结门槛并解锁 T4.1；R1 的 G3 No-Go 仍保留，模型研究只能使用 R2 数据版本和时序 purge/embargo。
- T4.1-R2 已冻结常数与逻辑回归基线；逻辑回归验证 ROC-AUC 0.5370、PR-AUC 0.3651、Brier 0.22078、ECE 0.05069，尚未达到最终模型门槛。
- T4.2-R2 固定提升树桩候选验证 ROC-AUC 0.5203，低于逻辑回归；四个 purged/embargo 时序折表现不稳定，已停止扩模并保留失败证据。
- T4.3-R2 的 OOF Platt 与 0.33 诊断阈值完成，但完整验证期望 -0.1101R、PF 0.8273、回撤 24.91R，且 ROC-AUC 0.5370；模型和阈值不能冻结，最终测试保持封存。
- G4-R2 已正式判定 No-Go。R2 的 T4.4、交易 ONNX 导出、cBot 订单集成和模拟盘任务保持锁定。
- 独立 R3 预注册了看涨/看跌双逻辑模型与 6 项方向派生特征；2016-2023 用于开发，2024 用于一次确认，2025 保持封存。
- T3.2-R3 已实现独立 18 项 `pinbar-features-r3-v2`，保持 v1 12 项合同不变；多空派生特征镜像测试通过。
- T4.1-R3 冻结方向模型与看涨 0.32/看跌 0.31 阈值；G4a-R3 开封审计通过后，已完成 2024 数据获取、质量审计、确认数据集和一次性评估。
- T4.4-R3 的 186 条确认样本取得 ROC-AUC 0.5873 和期望 0.1556R，但 ECE 0.1303 超过 0.08，且看跌阈值交易仅 22 笔、低于 40 笔。G4-R3 因两项硬门槛失败正式判定 No-Go，禁止访问 2025 或进入 ONNX 交易链。
- R4 方向逻辑模型、R5 Net-R 树桩、R6 受限 LightGBM 和 R7 看跌单方向 LightGBM 均在开发区预检判定 No-Go；未生成生产模型或交易 ONNX，也未访问 2025。继续在相同开发集搜索会构成数据挖掘。
- BT1 规则基线已完成 2016-2024 cTrader 回测：1,575 次开仓，完整区间严重亏损，结论 No-Go。该结果只作历史描述，不解锁模型或部署任务。
- LIVE1 独立工程已通过测试、Release 构建和默认禁单平台 dry-run；该原型没有盈利能力证明，未验证真实成交或真实账户环境，不得自动部署或启动真实账户。
- 当前没有合法解锁的下一项 Pinbar 任务。任何新研究必须先由用户明确授权独立范围与可证伪假设，不得将已经使用的 2024 数据重新包装为未见验证集。

## 风险声明

该解决方案是不可交易的研发骨架，不构成投资建议。任何信号、模型或订单代码都必须按任务链逐层实现并通过 cTrader 编译、历史验证和模拟盘门禁后才能评审。

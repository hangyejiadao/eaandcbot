# K 线形态 Python 机器学习系统开发任务

## 任务状态

- 状态：进行中。
- 类型：Python 机器学习研究 / cTrader cBot 集成。
- 目标版本：`v0.1` 研究原型。
- 实盘状态：禁止自动实盘部署。
- 当前任务：无，当前研究周期已结案。
- 当前任务状态：G4 No-Go；全部已解锁任务完成，L5-L8 按前置门禁关闭不执行。
- 负责人：Codex。
- 领取日期：2026-07-21。
- LSTM 研究：用户明确要求构建；T4.4 只授权离线训练与验证，不解锁最终测试、ONNX 或 cBot 集成。

## 目标

设计一个以确定性 K 线形态为候选事件、由 Python 模型评估方向和交易质量、由 cTrader C# cBot 执行硬风控的机器学习系统。

首版研究 Pinbar、吞没形态和孕线。形态识别不是机器学习任务：每种形态先由可测试的 OHLC 规则产生候选事件，再由模型判断候选事件是否值得交易。模型必须证明相对同一规则基线具有样本外增量价值，否则不得进入 cBot 集成阶段。

## 适用范围

- 训练端：Python，负责数据审计、样本生成、训练、评估、校准和 ONNX 导出。
- 推理端：C#，使用 `cAlgo.API`，只加载冻结模型并执行确定性推理。
- 初始模式：单品种、单周期、单形态分别训练和评估。
- 信号时点：仅在 K 线收盘后生成特征与推理。
- 时间基准：UTC。
- cBot 权限：优先验证嵌入资源并使用 `AccessRights.None`；若 ONNX 运行时或模型文件确需额外权限，必须单独评审。

## 范围边界

### 首版包含

- Pinbar、吞没形态、孕线的确定性候选识别。
- 每种形态独立的规则基线、数据集、模型和阈值。
- Python 可重复训练流水线。
- 方向分类与成本后交易质量评估。
- 时间序列切分、Walk-forward、概率校准和成本压力测试。
- ONNX 模型、特征模式和元数据的版本化交付。
- C# 与 Python 黄金样本推理一致性测试。
- 最大点差、硬止损、交易量合法化、最大持仓、日亏损和连续亏损保护设计。

### 首版不包含

- 在线学习、边运行边训练或自动换模。
- 多模型加权集成和自动特征搜索。
- 模型直接绕过规则、风控或订单状态机下单。
- 随机打乱时间序列做训练/测试切分。
- 马丁、网格、摊平、无限加仓或无止损交易。
- 网络模型服务、模型自动下载和真实账户自动部署。

## 核心设计决策

### 候选事件优先

模型不扫描每一根 K 线猜测形态。系统先用固定规则产生候选事件：

```text
已收盘 OHLC
  -> 形态规则检测器
  -> 候选事件与唯一 SignalId
  -> 特征计算
  -> Python 模型评分
  -> 交易规则与硬风控
  -> 允许或拒绝
```

这样可以分别度量形态出现频率、规则基线表现、模型过滤价值和交易成本影响。

### 按形态分别建模

Pinbar、吞没形态和孕线代表不同的价格结构。首版不使用单一模型混合训练；只有各自模型通过样本外门禁后，才能研究共享模型或多任务模型。

### 简单模型先行

模型研究顺序固定为：

1. 规则基线，不使用机器学习。
2. Logistic Regression 概率基线。
3. 受限深度的梯度提升树或 LightGBM 对照。
4. 原则上只有简单模型提供稳定增量后才评估更复杂的序列模型；本项目按用户明确要求增加隔离的 LSTM 离线对照，但不降低任何去留门槛。

不直接采用原始参考文档中的固定 LSTM、XGBoost、随机森林权重。模型与权重必须由冻结验证集和成本后指标决定。

用户明确要求设计并构建 LSTM 模型，用于验证序列建模和训练链路。真实数据、规则基线和简单模型对照现已完成，因此解锁 T4.4 离线代码实现；该授权不包含最终测试访问、ONNX 导出或交易集成。

## LSTM 模型专项设计

### 研究目标

LSTM 不负责识别 K 线形态，而是在 Pinbar、吞没形态或孕线规则已经产生候选事件后，读取候选事件之前的一段已收盘 K 线序列，输出未来方向概率和候选交易质量。

首版只对一种已经冻结定义的形态训练一个模型。不同形态、品种和周期不得直接混合训练，避免模型把品种或形态差异误当作可泛化规律。

### 输入张量

模型输入形状定义为：

```text
[batch_size, sequence_length, feature_count]
```

建议初始研究配置：

| 参数 | 建议初值 | 说明 |
| --- | --- | --- |
| `sequence_length` | 60 | 候选信号之前及信号 K 线在内的已收盘序列长度 |
| `feature_count` | 16-24 | 以冻结特征模式实际数量为准 |
| `batch_size` | 64 | 只影响训练，不进入模型业务契约 |
| `hidden_size` | 64 | LSTM 隐状态宽度 |
| `num_layers` | 2 | 堆叠 LSTM 层数 |
| `dropout` | 0.20 | 仅在多层网络之间使用 |

输入序列的最后一个时间步必须是候选事件确认时已经收盘的 K 线。任何未来 K 线、未来指标值或标签窗口统计均不得进入输入。

### 每时间步特征

所有价格距离使用前收盘价、ATR 或当前 K 线波幅归一化，避免绝对价格尺度污染模型：

- Open、High、Low、Close 相对前收盘价的变化。
- 实体、上影线、下影线占整根波幅比例。
- True Range 相对 ATR14。
- Tick Volume 的对数变化；缺失时使用显式缺失标记，不用未来值填充。
- EMA20 与 EMA50 的距离和斜率。
- RSI14。
- 布林带宽度相对历史滚动窗口的位置。
- 距最近 20 根高点和低点的 ATR 距离。
- UTC 小时与星期，使用正余弦周期编码。

候选形态自身的固定属性作为静态特征，可复制到每个时间步或在 LSTM 输出后拼接：形态方向、实体比例、影线比例、母线波幅、突破缓冲、止损距离和信号时点点差。首选在 LSTM 输出后拼接，保持序列特征与事件特征边界清晰。

### 网络结构

```text
序列特征
  -> 输入标准化
  -> 2 层单向 LSTM(hidden=64, dropout=0.20)
  -> 最后时间步隐藏状态
  -> LayerNorm
  -> 拼接候选形态静态特征
  -> Dense(98 -> 32) + ReLU + Dropout(0.20)
  -> 方向头：Dense(32 -> 3) + Softmax
  -> 质量头：Dense(32 -> 1)
```

必须使用单向 LSTM。双向 LSTM 会在每个序列内部读取后续时间步，不适合作为按时间推进的在线推理契约。

### 模型输出

- `probability_short`：未来做空标签概率。
- `probability_flat`：未来无交易标签概率。
- `probability_long`：未来做多标签概率。
- `expected_net_r`：扣除冻结成本假设后的期望 R 倍数。

方向头使用三分类交叉熵；质量头使用 Huber Loss。联合损失建议从下式开始研究：

```text
total_loss = direction_cross_entropy + 0.5 * quality_huber_loss
```

损失权重只能在训练区和验证区调整。若质量回归不稳定，应移除质量头，而不是根据最终测试结果反复修改权重。

### 标签契约

方向标签沿用三重障碍定义，而不是固定百分比涨跌：

- Long：先触及做多盈利障碍。
- Short：先触及做空盈利障碍。
- Flat：时间障碍到期、净收益优势不足或结果不可交易。

`expected_net_r` 标签必须扣除点差、佣金、滑点和保守的同根冲突处理。标签窗口从候选信号之后开始，标签计算代码与特征计算代码必须物理分离。

### 标准化与缺失值

- 标准化均值和标准差只能在训练区拟合。
- 验证区、最终测试区和 cBot 使用完全相同的冻结参数。
- 标准差接近零的特征应拒绝或固定为 1，不允许产生无穷值。
- NaN、Infinity、字段缺失或序列长度不足时默认拒绝生成样本和交易信号。
- 标准化参数必须随模型元数据一起版本化。

### 训练策略

- 优化器：AdamW。
- 初始学习率：`0.001`。
- 权重衰减：`0.0001`。
- 最大 Epoch：50。
- 早停：验证损失连续 8 个 Epoch 无改善时停止。
- 梯度裁剪：全局范数上限 1.0。
- 类别不平衡：只根据训练区类别频率计算权重。
- 随机种子：固定 Python、NumPy 和训练框架种子，并记录确定性设置。
- Batch 内样本可分批读取，但不得改变训练、验证和测试的时间归属。

训练报告必须同时保存最后 Epoch 和最佳验证 Epoch；最终导出的模型只能使用最佳验证状态，不得根据最终测试指标选择 Epoch。

### 时间序列验证

数据按连续时间区间切分：

```text
训练区 -> purge/embargo -> 验证区 -> purge/embargo -> 最终测试区
```

`purge` 至少覆盖标签最大持有窗口，防止训练样本标签访问验证区价格。最终模型研究还必须执行多个 Walk-forward 窗口，不能只报告一次固定切分。

### 模型去留门禁

LSTM 只有同时满足以下条件才允许进入 ONNX 导出任务：

- 相同数据、标签、成本和切分下优于规则基线及 Logistic Regression 基线。
- 验证区 PR-AUC、Brier Score 和成本后平均 R 均有可解释改善。
- 改善不是由单一年份、单一时段或少数极端交易贡献。
- 概率分桶基本单调，置信度与实际命中率没有严重背离。
- 成本压力和阈值邻域测试没有立即失效。
- 至少两个 Walk-forward 验证窗口通过冻结标准。

若简单模型表现相当或更好，应判定 LSTM No-Go，保留简单模型以降低推理和维护复杂度。

### Python 训练模块边界

T4.4 已实现数据加载、训练、评估和研究制品保存；只有 G4/G5 通过后才允许实现 ONNX 导出和黄金样本：

```text
data_loader
  -> data_auditor
  -> feature_calculator
  -> label_generator
  -> chronological_splitter
  -> lstm_trainer
  -> evaluator
  -> onnx_exporter
  -> golden_sample_generator
```

训练入口必须接收版本化配置文件，不得把品种、周期、时间范围、阈值和特征顺序散落在源码常量中。

### ONNX 推理契约

通过模型门禁后，导出的 ONNX 输入为 `float32`：

```text
name: sequence_features
shape: [batch, sequence_length, feature_count]
```

如使用静态事件特征，则增加：

```text
name: event_features
shape: [batch, event_feature_count]
```

输出名称固定为 `direction_probabilities` 和 `expected_net_r`。ONNX、标准化参数、字段顺序、形态版本、标签版本和阈值必须由同一份元数据绑定，并通过 Python 与 C# 黄金样本一致性测试。

## 形态定义边界

每种形态必须在训练前形成独立冻结文档，至少明确：

- 使用几根已收盘 K 线。
- OHLC 几何公式与等号边界。
- 最小实体、影线、母线或波幅要求。
- 多空方向是否互斥。
- 连续、重叠和嵌套形态如何归属。
- 异常 OHLC、零波幅和数据不足如何处理。
- SignalId 的稳定生成规则。

已有 `InsideBarMachineLearning` 和 `PinbarOnnxBot` 的冻结定义应优先复用，不得静默创建第二套冲突口径。吞没形态需要新建规则冻结任务。

## Python 训练工程

### 推荐目录

```text
CandlestickPatternML/
  README.md
  pyproject.toml
  configs/
    research.yaml
  src/candlestick_ml/
    data/
    patterns/
    features/
    labels/
    training/
    evaluation/
    export/
  tests/
  schemas/
  reports/
  artifacts/
    <pattern>/<model-version>/
```

`artifacts` 只保存模型、元数据、校准参数和小型黄金样本，不提交大规模原始行情或任何账户信息。

### 数据输入契约

每根 K 线至少包含：

| 字段 | 类型 | 规则 |
| --- | --- | --- |
| `open_time_utc` | UTC 时间 | 严格升序且唯一 |
| `open` | 浮点数 | 有限值且大于 0 |
| `high` | 浮点数 | 不低于 Open、Close、Low |
| `low` | 浮点数 | 不高于 Open、Close、High |
| `close` | 浮点数 | 位于 Low 与 High 之间 |
| `tick_volume` | 非负数 | 缺失时标记，不用未来值填充 |
| `symbol` | 字符串 | 使用平台规范名称 |
| `timeframe` | 字符串 | 固定规范值 |

数据清洗不得用相邻未来 K 线均值修复价格或成交量。异常行应拒绝、隔离或显式标记，避免制造不存在的市场信息。

## 特征模式 v1

所有价格距离优先转换为 ATR、K 线波幅或 pip 的相对量，降低不同价格尺度造成的失真。

### 形态几何

- 实体占整根波幅比例。
- 上影线和下影线占比。
- 当前波幅相对 ATR14。
- 形态方向。
- 多 K 线实体、波幅和重叠比例。
- 形态收盘位置百分位。

### 市场环境

- 最近 5、10、20 根收益率。
- EMA20 与 EMA50 的距离和斜率。
- ATR14 及其滚动百分位。
- RSI14。
- 布林带宽度的滚动百分位。
- 最近 N 根高低点距离。
- UTC 小时、星期和交易时段类别。

### 成本与可交易性

- 信号时点点差，单位为 pip 和 ATR 比例。
- 预估佣金与滑点场景。
- 候选止损距离。
- 目标距离与成本后最小盈亏比。

每个特征必须记录名称、数据类型、公式、单位、可用时点、缺失值规则和字段顺序。训练与 C# 推理必须使用同一个 `feature_schema_version`。

## 标签设计

原始参考文档采用“未来 5 根涨跌超过 2%”作为所有品种通用标签，这会忽略周期、波动率和交易成本。首版使用与候选事件绑定的三重障碍标签：

- 上障碍：入场参考价上方 `take_profit_r * stop_distance`。
- 下障碍：入场参考价下方 `stop_distance`。
- 时间障碍：最多观察 `max_holding_bars` 根 K 线。

其中 `stop_distance` 由形态失效位和 ATR 下限共同决定。标签至少输出：

- `direction_label`：Long、Short 或 None。
- `net_return_r`：扣除点差、佣金和滑点后的 R 倍数。
- `mfe_r` 与 `mae_r`。
- `bars_to_exit`。
- `ambiguous_intrabar`：OHLC 无法确定同根止盈止损先后时为 true。

同根同时触及上下障碍的样本按保守结果处理，或从主训练集隔离并在 Tick 数据中单独复核。不得选择对回测更有利的成交顺序。

## 数据切分与防泄漏

- 按时间顺序切分训练、验证和最终测试区，禁止随机打乱。
- 最终测试区在模型、特征、标签和阈值冻结前保持封存。
- 归一化、缺失值统计和类别权重只能在训练区拟合。
- 标签观察窗口跨越切分边界的样本必须清除或使用 purge/embargo。
- 同一形态事件及其重叠窗口不得跨集合。
- 每次数据生成保存配置、代码版本、行数、时间范围和 SHA-256。

## 模型输出与决策

每个形态模型输出：

- `probability_long`。
- `probability_short`。
- `expected_net_r` 或质量分数。
- `model_version` 与 `feature_schema_version`。

交易候选必须同时满足：

```text
形态规则通过
AND 模型版本与特征版本匹配
AND 方向概率超过冻结阈值
AND 预期成本后收益超过冻结阈值
AND 点差、止损、仓位、日亏损和连续亏损门禁通过
```

模型异常、NaN、字段缺失、版本不匹配或推理超时时默认拒绝交易。

## 评估指标

### 机器学习指标

- 每类 Precision、Recall、F1 和样本数。
- PR-AUC，避免只看类别不平衡下的 Accuracy。
- Brier Score、校准曲线和置信度分桶。
- 不同年份、波动率和交易时段的稳定性。

### 交易指标

- 扣除成本后的平均 R、Profit Factor 和交易数。
- 最大回撤、回撤持续时间和连续亏损。
- 模型相对规则基线保留和过滤的盈利/亏损交易。
- 点差、佣金和滑点恶化下的压力结果。
- 阈值附近的参数敏感性。

准确率、F1、收益率和模型权重不得预先写成“最优值”。所有结果必须来自可重复的样本外报告。

## ONNX 交付契约

每个通过门禁的模型目录包含：

```text
model.onnx
metadata.json
feature-schema.json
calibration.json
golden-samples.json
training-report.md
```

`metadata.json` 至少记录模型版本、形态版本、特征版本、训练区间、验证区间、输入/输出名称、阈值、哈希和 Python 依赖锁文件哈希。C# 启动时必须验证这些契约；不匹配时停止信号处理。

## cTrader C# 集成边界

- `[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]` 为默认目标。
- 使用唯一 `Label`，查询和管理仓位时同时匹配 `Label` 与 `SymbolName`。
- 在 `OnBarClosed()` 中检测形态、计算特征和推理。
- `OnTick()` 只处理必须实时执行的保护逻辑。
- 所有订单必须带硬止损。
- 交易量必须按 Symbol 最小值、最大值和步进合法化。
- 开仓前检查最大点差、最大持仓、保证金、日亏损和连续亏损。
- 所有交易调用检查 `TradeResult`，失败时记录原因并保持保守状态。
- 模型不得关闭、修改或统计其他 Label 或人工仓位。

## 参数与配置

研究配置至少包含：

| 参数 | 含义 | 首版原则 |
| --- | --- | --- |
| `symbol` | 研究品种 | T0.1 冻结 |
| `timeframe` | 研究周期 | T0.1 冻结 |
| `pattern_type` | 形态类型 | 每次只研究一种 |
| `atr_period` | 波动率周期 | 默认研究值 14 |
| `max_holding_bars` | 时间障碍 | 按形态冻结 |
| `take_profit_r` | 上障碍 R 倍数 | 只在训练/验证区选择 |
| `min_probability_edge` | 最小概率优势 | 校准后冻结 |
| `max_spread_pips` | 最大点差 | 按品种成本审计冻结 |
| `risk_per_trade_percent` | 单笔风险比例 | 模拟盘建议不高于 0.25% |
| `max_positions` | 最大策略持仓 | 首版固定为 1 |

## 开发里程碑与门禁

| 层级 | 任务 | 通过条件 |
| --- | --- | --- |
| L0 | T0.1 市场、周期、数据范围；T0.2 形态规则；T0.3 成本与风控 | 研究契约冻结且无矛盾 |
| L1 | T1.1 数据获取；T1.2 数据质量；T1.3 清单与哈希 | 数据可重复且无未解决高风险问题 |
| L2 | T2.1 规则检测器；T2.2 规则状态机；T2.3 成本完整基线 | 规则、测试和基线报告通过 |
| L3 | T3.1 特征模式；T3.2 标签；T3.3 数据集；T3.4 泄漏审计 | 字段、标签、切分和最终测试区冻结 |
| L4 | T4.1 Logistic 基线；T4.2 受限树模型；T4.3 校准与阈值；T4.4 LSTM 离线对照；G4 模型去留评审 | 验证区稳定且无明显过拟合 |
| L5 | T5.1 样本外评估；T5.2 规则基线对照；G5 去留评审 | 成本后增量价值足以覆盖复杂度 |
| L6 | T6.1 ONNX 导出；T6.2 C# 推理；T6.3 黄金样本一致性 | Python/C# 输出在冻结误差内一致 |
| L7 | T7.1 cBot 集成；T7.2 风控执行；T7.3 编译与组件测试 | cTrader 构建、风控和隔离全部通过 |
| L8 | T8.1 Walk-forward；T8.2 压力测试；T8.3 模拟盘观察 | 独立 Go/No-Go 评审通过 |

每次只领取一个已解锁任务。任务完成代码、文档、测试和验收后立即创建独立 Git 提交，前置门禁未通过时后续任务保持锁定。

## 阶段状态

| 层级 | 状态 | 结论 |
| --- | --- | --- |
| L0-L3 | 已完成 | 研究、数据、规则、成本、特征、标签和数据集门禁通过 |
| L4 | 已完成 | Logistic、受限树、校准阈值和 LSTM 均完成；G4 No-Go |
| L5 | 关闭，不执行 | 无符合资格的最终测试候选 |
| L6 | 关闭，不执行 | 无模型可导出 ONNX 或进行 C# 一致性测试 |
| L7 | 关闭，不执行 | 无模型可集成 cBot 或执行交易风控组件测试 |
| L8 | 关闭，不执行 | 无部署候选可做压力、Walk-forward 或模拟盘观察 |

## 任务状态记录

```text
日期：2026-07-21
任务/门禁编号：G4
原状态：可开始
新状态：No-Go，研究周期结案
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/G4-model-go-no-go-review.md
测试或报告路径：T4.1、T4.2、T4.3、T4.4 四份模型报告；当前项目测试 72 项通过
验收结论：Logistic、受限树和 LSTM 均未同时通过 Macro F1、Macro PR-AUC、Brier 和交易阈值硬门槛；通过模型 0、通过阈值组合 0，最终测试未访问
遗留问题：L5-L8 因前置门禁失败关闭不执行；重新研究必须创建新版本任务并冻结新假设或新数据
解锁的下一任务：无
Git 提交：本门禁独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T4.4
原状态：可开始
新状态：已通过（模型结论 No-Go）
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/models/lstm.py；tools/train_lstm.py；pyproject.toml；uv.lock
测试或报告路径：CandlestickPatternML/tests/test_lstm_model.py；test_calibration_thresholds.py；DevelopmentTasks/CandlestickPatternML/T4.4-lstm-training-report.md；项目测试 72 项通过
验收结论：2 层单向 LSTM 共 58,724 参数，Epoch 4 最佳、12 轮早停；校准后 Macro F1 0.3284、Macro PR-AUC 0.3495、Brier 0.6661、ECE 0.0532，质量 MAE 1.2075R、相关性 0.0499；570 组阈值无覆盖或通过组合；两次 state SHA-256 均为 1f7bfc9658419f3edf41bf152286d17597560b3c3349e05a35a75718515b5e06
遗留问题：LSTM 不可部署；需执行 G4 正式锁定模型阶段结论，最终测试、ONNX 和 cBot 继续封存
解锁的下一任务：G4 L4 模型去留评审
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T4.3
原状态：可开始
新状态：已通过（阈值结论 No-Go）
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/models/calibration.py；tools/analyze_calibration_thresholds.py
测试或报告路径：CandlestickPatternML/tests/test_calibration_thresholds.py；DevelopmentTasks/CandlestickPatternML/T4.3-calibration-threshold-report.md；项目测试 69 项通过
验收结论：Logistic 与受限树各评估 95 组冻结阈值，通过组合均为 0；Logistic 唯一覆盖组合 157 笔、均值 -0.1359R、PF 0.7834、回撤 27.1667R，受限树最多 114 笔、均值 -0.1373R；两次 JSON SHA-256 均为 78d17f06eeca3088d5d62aee7f3891df0e853627d4ac59fc9ae29daa53cc0b03
遗留问题：不冻结校准或交易阈值；按用户要求执行隔离 LSTM 对照，最终测试、ONNX 和 cBot 继续锁定
解锁的下一任务：T4.4 LSTM 离线研究模型
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T4.2
原状态：可开始
新状态：已通过（模型结论 No-Go）
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/models/restricted_tree.py；tools/train_restricted_tree.py
测试或报告路径：CandlestickPatternML/tests/test_restricted_tree_model.py；DevelopmentTasks/CandlestickPatternML/T4.2-restricted-tree-report.md；项目测试 65 项通过
验收结论：固定 300 棵、深度 4、叶节点至少 20 的 Random Forest 在 1,590/360 样本上验证 Macro F1 0.3130、Macro PR-AUC 0.3304、Brier 0.6684、ECE 0.0595；只通过 ECE，分类、排序和 Brier 门槛失败；两次元数据 SHA-256 均为 fa6e0a6fd431f0a1a87b6b30d9f7174a647db438c90c09918389a6b81336ded5
遗留问题：模型不可部署；概率校准/阈值和 LSTM 仍须在相同口径评估，最终测试继续封存
解锁的下一任务：T4.3 概率校准与阈值研究
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T4.1
原状态：可开始
新状态：已通过（模型结论 No-Go）
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/models/metrics.py；models/logistic.py；tools/train_logistic.py
测试或报告路径：CandlestickPatternML/tests/test_model_metrics.py；test_logistic_model.py；DevelopmentTasks/CandlestickPatternML/T4.1-logistic-regression-report.md；项目测试 64 项通过
验收结论：1,590/360 样本 Logistic 验证 Macro F1 0.3299、Macro PR-AUC 0.3239、Brier 0.6844、ECE 0.1026，低于冻结门槛和常数概率基线；两次元数据 SHA-256 均为 4de8d97f6e7025f3d0579d0c901c0dfdbe13fce0ab89e41944d7050f49f999ed
遗留问题：模型不可部署；受限树与 LSTM 必须在同一口径证明增量
解锁的下一任务：T4.2 受限树模型对照
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T3.4 / L3 数据集门禁
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/dataset/audit.py；CandlestickPatternML/tools/audit_dataset.py
测试或报告路径：CandlestickPatternML/tests/test_dataset_audit.py；DevelopmentTasks/CandlestickPatternML/T3.4-data-quality-leakage-audit.md；项目测试 61 项通过
验收结论：2,351 条记录无重复、乱序、维度、非有限、Split 越界、最终测试、零方差或标签/特征名重叠问题；57 个同根冲突保留标记，训练/验证三类分布稳定；L3 门禁通过
遗留问题：公式跨语言一致性与模型可分性等待后续任务
解锁的下一任务：T4.1 Logistic Regression 基线模型
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T3.3-R1
原状态：新增修订任务
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/dataset/generator.py
测试或报告路径：CandlestickPatternML/tests/test_dataset_generator.py；两次真实数据集生成哈希
验收结论：完整样本新增 sequence_start_time_utc 与 label_end_time_utc，可直接证明特征窗和标签窗未跨 Split；数据集哈希按 R1 更新
遗留问题：无
解锁的下一任务：T3.4 数据质量与泄漏审计保持可开始
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T3.3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/features/calculator.py；labels/generator.py；dataset/generator.py；tools/generate_dataset.py
测试或报告路径：CandlestickPatternML/tests/test_feature_calculator.py；test_label_generator.py；test_dataset_generator.py；DevelopmentTasks/CandlestickPatternML/T3.3-dataset-generator-report.md；项目测试 60 项通过
验收结论：v2 产生 2,351 条候选审计记录，其中完整样本 1,950、排除 401；训练 1,590、验证 360，三类均有样本；T3.3-R1 后两次 48,745,115 字节输出 SHA-256 均为 567110f1d8957ccc82a2867985e42c907987e6cce4bd1fc255e27a3a3c1edfe9
遗留问题：重复、非有限、时间重叠、特征标签隔离和分布漂移等待 T3.4 独立审计
解锁的下一任务：T3.4 数据质量与泄漏审计
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T3.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/schemas/label-schema-v1.json；CandlestickPatternML/src/candlestick_ml/labels/schema.py
测试或报告路径：CandlestickPatternML/tests/test_label_schema.py；DevelopmentTasks/CandlestickPatternML/T3.2-label-schema-report.md；项目测试 54 项通过
验收结论：冻结 Short/Flat/Long 双方向成本完整模拟、0.25R 最低质量、0.50R 方向优势、best/pattern Net R、MFE/MAE、不完整原因和 12 根 Purge/Embargo；schema SHA-256 b7eb16404e19f06b9ad23b9cdff5c601cbccef9b928752d19262398e39612d36
遗留问题：真实类别分布和完整样本数量等待 T3.3
解锁的下一任务：T3.3 数据集生成器
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T3.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/schemas/feature-schema-v1.json；CandlestickPatternML/src/candlestick_ml/features/schema.py
测试或报告路径：CandlestickPatternML/tests/test_feature_schema.py；DevelopmentTasks/CandlestickPatternML/T3.1-feature-schema-report.md；项目测试 50 项通过
验收结论：冻结 34 个事件特征与 60×20 LSTM 序列，指标公式、119 根最长预热、硬断点、缺失值拒绝、训练区标准化和禁止输入均已版本化；schema SHA-256 1c89287ce4da3980031c85b7d32bee1474a405b109cd497267eb56fa5460b8f0
遗留问题：特征计算器与训练端/C# 数值一致性等待后续任务
解锁的下一任务：T3.2 标签定义冻结
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T2.3
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/baseline/backtest.py；CandlestickPatternML/tools/run_baseline_backtest.py
测试或报告路径：CandlestickPatternML/tests/test_baseline_backtest.py；DevelopmentTasks/CandlestickPatternML/T2.3-rule-baseline-backtest-report.md；项目测试 46 项通过
验收结论：v2 数据产生 2,351 个信号；基础成本 1,484 笔、均值 -0.1112R、PF 0.805，验证期 265 笔、均值 -0.0379R、PF 0.931；样本覆盖通过但规则策略明确亏损，中重度成本进一步恶化
遗留问题：Reference OHLC 非真实 Bid/Ask；规则基线负期望，后续模型必须同时证明相对和绝对增量
解锁的下一任务：T3.1 特征模式冻结
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T2.2-R2
原状态：新增修订任务
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/baseline/state_machine.py
测试或报告路径：CandlestickPatternML/tests/test_state_machine.py；项目全量测试
验收结论：增加等待信号显式 reject 转换与 COST_FILTER 原因，成本硬门禁拒绝可记录且不可再次入场
遗留问题：无
解锁的下一任务：T2.3 成本完整规则基线保持进行
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T2.2-R1
原状态：新增修订任务
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/baseline/state_machine.py
测试或报告路径：CandlestickPatternML/tests/test_state_machine.py；项目全量测试
验收结论：入场 K 线在止损/止盈判断前计入 bars_held，入场根内立即退出记录为 1 根，12 根时间退出边界保持不变
遗留问题：无
解锁的下一任务：T2.3 成本完整规则基线保持进行
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.3-R2 / L1 数据门禁复核
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/manifests/engulfing-xauusd-h1-2018-2023-v2.json；DevelopmentTasks/CandlestickPatternML/T1.3-R2-v2-manifest-report.md
测试或报告路径：JSON 结构解析、v2 原始数据哈希对照、清单文件 SHA-256
验收结论：v2 清单绑定 35,210 行、SHA-256 fcc28929887d1bea56ae60584d27ec851f2102e4977397c91ab9d1725c048b91、4 根零波幅、1 个异常缺口、Reference OHLC 和最终测试封存；L1 数据门禁重新通过
遗留问题：实际 Bid/Ask 与最终测试数据仍未产生；数据源未来漂移需再次重跑
解锁的下一任务：T2.3 成本完整规则基线
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.2-R1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/data/history.py；CandlestickPatternML/tools/audit_reference_history.py；DevelopmentTasks/CandlestickPatternML/T1.2-R1-v2-data-quality-audit.md
测试或报告路径：CandlestickPatternML/tests/test_history_audit.py；真实 v2 CSV 审计；项目测试 39 项通过
验收结论：v2 35,210 行无重复、乱序、非有限、OHLC、负量或元数据错误；4 根零波幅与 1 个异常缺口冻结为序列断点，旧 2020-06 异常已被数据源回补
遗留问题：39 个节假日候选缺少版本化 session 日历；实际 Bid/Ask 仍缺失
解锁的下一任务：T1.3-R2 v2 项目数据清单
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.1-R1
原状态：新增修订任务
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/tools/Download-CTraderReferenceHistory.ps1；DevelopmentTasks/CandlestickPatternML/T1.1-R1-current-source-materialization.md
测试或报告路径：当前 cTrader MCP 两次完整 2018-2023 下载结果
验收结论：当前源两次均得到 35,210 行、3,616,670 字节和 SHA-256 fcc28929887d1bea56ae60584d27ec851f2102e4977397c91ab9d1725c048b91；历史 v1 与当前源漂移，活动数据升级为 v2
遗留问题：v2 尚未执行结构、缺口、零波幅和序列连续性审计；v1 与 v2 缺少逐行差异文件
解锁的下一任务：T1.2-R1 v2 数据质量审计
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T2.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/baseline/state_machine.py
测试或报告路径：CandlestickPatternML/tests/test_state_machine.py；DevelopmentTasks/CandlestickPatternML/T2.2-baseline-state-machine-report.md
验收结论：实现 SignalId 幂等、ATR/仓位拒绝、下一根过期、单仓、2R、跳空、止损优先冲突、12 根时间退出和多空对称；项目测试 36 项通过
遗留问题：Reference 报价合成、ATR、佣金、滑点、隔夜成本和净 R 等待 T2.3
解锁的下一任务：T2.3 成本完整规则基线
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T2.1
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：CandlestickPatternML/src/candlestick_ml/domain.py；CandlestickPatternML/src/candlestick_ml/patterns/engulfing.py
测试或报告路径：CandlestickPatternML/tests/test_engulfing_detector.py；DevelopmentTasks/CandlestickPatternML/T2.1-engulfing-detector-report.md
验收结论：Python 3.12 纯规则检测器按未舍入 OHLC 实现多空实体吞没、0.20/0.50 边界、至少一侧严格越过、异常数据拒绝和稳定 SignalId；17 项测试通过
遗留问题：ATR 可交易条件、信号生命周期、单仓和退出状态等待 T2.2
解锁的下一任务：T2.2 规则交易状态机
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.3-R1
原状态：新增修订任务
新状态：已通过
负责人：Codex
交付物路径：.gitattributes；DevelopmentTasks/CandlestickPatternML/T1.3-data-manifest-reproducibility-report.md
测试或报告路径：git check-attr；Get-FileHash SHA256；JSON 结构解析
验收结论：项目清单 JSON 强制使用 LF，避免 Windows CRLF 检出改变文件字节 SHA-256；原清单哈希保持不变
遗留问题：无
解锁的下一任务：T2.1 吞没规则检测器保持可开始
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.3 / L1 数据门禁
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/manifests/engulfing-xauusd-h1-2018-2023.json；DevelopmentTasks/CandlestickPatternML/T1.3-data-manifest-reproducibility-report.md
测试或报告路径：JSON 结构解析、字段断言、原始数据哈希对照和清单文件 SHA-256
验收结论：项目独立清单绑定共享原始数据哈希、T0.1-T1.2 版本、Reference OHLC、质量隔离和最终测试封存；L1 数据门禁通过
遗留问题：原始 CSV 需按哈希从受控目录挂载；实际 Bid/Ask 与最终测试数据未产生
解锁的下一任务：T2.1 吞没规则检测器
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.2
原状态：可开始
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/T1.2-data-quality-audit.md
测试或报告路径：PinbarOnnxBot.Tests.Data，共 8 项通过
验收结论：35,423 行结构质量通过；5 根零波幅和 2 个异常缺口冻结为派生序列断点，ATR14/LSTM60 重新预热，跨缺口标签与持仓隔离；Reference OHLC 成本口径通过
遗留问题：41 个节假日候选缺少版本化 session 日历；实际 Bid/Ask 与最终测试数据仍未获取
解锁的下一任务：T1.3 项目数据清单与哈希
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.3-R1
原状态：进行中
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/T0.3-R1-reference-price-cost-model.md；T0.3-risk-cost-cbot-boundaries.md
测试或报告路径：cTrader 官方 Bars/Bar 参考页与仓库 MCP 来源元数据审查；修订文档内公式一致性门禁
验收结论：单一历史 OHLC 冻结为 Reference OHLC，以完整点差对称合成 Bid/Ask；不再猜测 Mid/Bid/Ask，25/40/60 pip 成本和其余风险边界不变
遗留问题：Reference 合成不是历史真实点差，后续仍需实际 Bid/Ask 高精度复核
解锁的下一任务：T1.2 数据质量审计
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.3-R1
原状态：新增修订任务
新状态：进行中
负责人：Codex
交付物路径：待创建
测试或报告路径：cTrader 官方 Bars/Bar 参考页与仓库 MCP 获取记录审查
验收结论：T1.2 前置审查发现单一 OHLC 报价侧无法从官方文档或来源元数据证实，已回退成本口径修订
遗留问题：需要冻结不依赖 Mid/Bid/Ask 猜测的 Reference OHLC 合成 Bid/Ask 规则，并重验 L0 一致性
解锁的下一任务：无；T1.2 暂停解锁
Git 提交：本次修订任务领取记录独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.1
原状态：进行中
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/T1.1-historical-data-acquisition-report.md
测试或报告路径：PinbarOnnxBot.Tests 中 HistoricalBarNormalizerTests 与 HistoricalDataManifestTests，共 6 项通过
验收结论：复用已完成两轮一致性验证的 2018-2023 GOLD H1 共享原始行情资产；来源、范围、行数、字节数、SHA-256、导出契约和最终测试封存边界已记录
遗留问题：报价口径、5 根零波幅、2 个无法解释缺口和吞没序列连续性等待 T1.2 审计；当前会话未重新连接 cTrader
解锁的下一任务：T1.2 数据质量审计
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T1.1
原状态：可开始
新状态：进行中
负责人：Codex
交付物路径：待创建
测试或报告路径：待创建
验收结论：已领取，尚未验收
遗留问题：需要确认共享 GOLD H1 数据资产、导出契约、数据范围、来源元数据、获取限制和最终测试封存边界
解锁的下一任务：无；T1.2 继续锁定
Git 提交：本次任务领取记录独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.3 / L0 门禁
原状态：进行中
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/T0.3-risk-cost-cbot-boundaries.md
测试或报告路径：T0.1、T0.2、T0.3 三份冻结文档交叉一致性检查
验收结论：基础与压力成本、0.25% 单笔风险、交易量、点差、保证金、日亏损、连续亏损、唯一 Label、AccessRights.None 和模型异常保护已冻结；L0 门禁通过
遗留问题：报价口径、PipSize、合约与实际成本等待 L1 数据审计；ONNX 与 AccessRights.None 兼容性等待后续实机门禁
解锁的下一任务：T1.1 历史数据获取与清单
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.3
原状态：可开始
新状态：进行中
负责人：Codex
交付物路径：待创建
测试或报告路径：待创建
验收结论：已领取，尚未验收
遗留问题：需要冻结成本场景、交易量、最大点差、保证金、日亏损、连续亏损、唯一 Label、权限和异常保护
解锁的下一任务：无；L1 数据任务继续锁定
Git 提交：本次任务领取记录独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.2
原状态：进行中
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/T0.2-engulfing-signal-exit-rules.md
测试或报告路径：DevelopmentTasks/CandlestickPatternML/T0.2-engulfing-signal-exit-rules.md 内人工边界样例
验收结论：实体吞没几何、等号边界、SignalId、下一根市价成交、ATR 结构止损、2R 目标、12 根时间退出和同根止损优先规则已冻结
遗留问题：点差、佣金、滑点、仓位计算、日亏损和连续亏损门禁等待 T0.3 冻结
解锁的下一任务：T0.3 成本、仓位与风控假设冻结
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.2
原状态：可开始
新状态：进行中
负责人：Codex
交付物路径：待创建
测试或报告路径：待创建
验收结论：已领取，尚未验收
遗留问题：需要冻结吞没几何、等号边界、信号身份、下一根成交、止损止盈、时间退出和同根冲突规则
解锁的下一任务：无；T0.3 继续锁定
Git 提交：本次任务领取记录独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.1
原状态：进行中
新状态：已通过
负责人：Codex
交付物路径：DevelopmentTasks/CandlestickPatternML/T0.1-research-scope.md
测试或报告路径：DevelopmentTasks/CandlestickPatternML/T0.1-research-scope.md
验收结论：已冻结吞没形态、GOLD/XAUUSD H1、2018-2025 数据范围、时序切分、样本覆盖、简单模型与 LSTM 对照及成本后成功标准
遗留问题：吞没几何、同根冲突、成交退出和成本风控分别等待 T0.2 与 T0.3 冻结；样本数量等待数据任务验证
解锁的下一任务：T0.2 吞没形态、信号与退出规则冻结
Git 提交：本任务独立提交
```

```text
日期：2026-07-21
任务/门禁编号：T0.1
原状态：可开始
新状态：进行中
负责人：Codex
交付物路径：待创建
测试或报告路径：不适用
验收结论：已领取，尚未验收
遗留问题：需要冻结首个研究形态、品种、周期、历史数据范围、数据精度、时序切分和量化成功标准
解锁的下一任务：无；T0.2 继续锁定
Git 提交：本次任务领取记录独立提交
```

## 验收门禁

- Python 单元测试覆盖形态边界、特征可用时点、标签冲突和数据切分。
- 相同数据、配置和代码版本生成相同样本清单与模型报告。
- 不存在未来数据、全数据归一化或重叠事件跨集合泄漏。
- 模型与完全相同成本口径的规则基线比较。
- 最终测试区只在模型、阈值和交易规则冻结后评估一次。
- ONNX 与 Python 在黄金样本上的概率和质量分数一致。
- cBot Release 构建、XML 注释、中文参数和交易风控门禁通过。
- 模拟盘通过前不得创建真实账户部署任务。

## 已知限制

- OHLC 数据无法可靠恢复同一根 K 线内的价格路径，关键冲突需 Tick 数据复核。
- Tick Volume 不是所有市场的真实成交量，不能直接解释为资金流。
- 不同经纪商的报价、点差和历史数据可能导致模型迁移失效。
- ONNX 只解决 Python 到 C# 的推理一致性，不解决过拟合和市场漂移。
- 多形态、多品种和多周期会显著增加多重检验风险，必须逐项通过门禁后再扩展。

## 风险声明

机器学习只能作为候选信号过滤器，不能保证盈利。历史准确率、回测收益和概率校准均可能在未来失效。本任务仅授权研发、回测和模拟盘验证，不构成投资建议，也不授权真实账户自动交易。

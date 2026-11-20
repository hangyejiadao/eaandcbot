# cTrader cBot Pinbar ONNX 机器学习交易系统开发文档

文档版本：V2.0  
文档日期：2026-07-18  
适用品种候选：XAUUSD、EURUSD、GBPUSD  
适用周期候选：M30、H1  
策略内核：Pinbar 反转多因子 + ONNX 二分类模型  
运行方式：C# cBot 本地加载 ONNX 模型推理

## 1. 系统定位

本系统使用 Python 或其他离线训练工具完成数据研究与模型训练，将最终模型导出为 ONNX；交易运行端使用 C#、`cAlgo.API` 和 ONNX Runtime，在 cTrader cBot 进程内完成特征计算、模型推理、信号过滤、风险检查和订单执行。

系统不再使用 cTrader OpenAPI，不需要 OAuth、Client ID、Client Secret、Refresh Token、Flask 服务或远程预测接口。

模型只负责为 Pinbar 候选信号评分，不能绕过确定性交易规则与硬风控。

## 2. 核心架构

```text
cTrader 历史行情或受控离线数据
  -> Pinbar 识别与统一特征工程
  -> 无泄漏标签与时间序列切分
  -> 离线模型训练与校准
  -> ONNX 导出和模型契约
  -> C# ONNX 推理一致性测试
  -> cBot 已收盘 K 线信号
  -> 风控与订单执行
  -> 回测、优化和模拟盘观察
```

训练端和 cBot 必须使用相同的特征公式、字段顺序、数据类型、缺失值规则、归一化参数和输出解释。

## 3. 技术选型

### 3.1 cBot 运行端

- 语言：C#。
- API：`cAlgo.API`。
- 基类：`Robot`。
- 默认时区：`TimeZones.UTC`。
- 默认权限：`AccessRights.FullAccess`。
- 信号事件：优先使用 `OnBarClosed()`。
- 推理引擎：ONNX Runtime，具体 NuGet 版本须通过 cTrader 编译兼容性验证后冻结。
- 模型加载：优先将 `.onnx` 作为项目资源随 cBot 发布；禁止运行时网络下载模型。

### 3.2 离线训练端

- 可使用 Python 进行数据分析、基线训练、树模型训练和 ONNX 导出。
- 训练端不是交易运行时，不接触账户或下单接口。
- 模型只有通过 ONNX 导出、结构检查和 C# 推理一致性测试后才能进入 cBot。

### 3.3 禁止架构

- cTrader OpenAPI 远程交易客户端。
- Flask、FastAPI 或其他预测服务。
- cBot 通过 HTTP 请求模型预测。
- 运行时在线训练、自动替换模型或下载模型。
- 在源码中保存账号、Token、密钥或真实账户信息。

## 4. 推荐目录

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

历史行情、训练数据和临时模型默认不提交 Git。只有通过门禁的 ONNX 模型及其元数据才允许作为明确版本化交付物提交，并且不能包含账户信息。

## 5. Pinbar 规则

### 5.1 基础量

```text
range = high - low
body = abs(close - open)
upper_shadow = high - max(open, close)
lower_shadow = min(open, close) - low
```

`range <= 0`、OHLC 不合法、非有限值或实体小于冻结阈值时，K 线无效。

### 5.2 看涨 Pinbar

- `lower_shadow / body >= 2.0`。
- `upper_shadow / body <= 0.3`。
- 实体与整根 K 线比例满足冻结的十字线过滤阈值。

### 5.3 看跌 Pinbar

- `upper_shadow / body >= 2.0`。
- `lower_shadow / body <= 0.3`。
- 实体与整根 K 线比例满足冻结的十字线过滤阈值。

影线比例、实体下限和等号边界必须参数化或在规则冻结文档中固定，并通过边界测试。

## 6. 模型特征

首版候选特征：

- `body_atr`。
- `lower_shadow_ratio`。
- `upper_shadow_ratio`。
- `is_bull_pin`。
- `is_bear_pin`。
- ATR14。
- ADX14。
- RSI14。
- `plus_di_14`。
- `minus_di_14`。
- MA20 归一化斜率。
- 收盘价相对 MA20 的 ATR 标准化距离。

每个特征必须记录名称、类型、公式、单位、可用时点、缺失值规则和固定顺序。cBot 只能使用当前已收盘 K 线及更早数据。

## 7. 标签与数据切分

- 信号点为已收盘 Pinbar。
- 使用冻结的观察窗口、ATR 止盈、ATR 止损和成本假设生成结果标签。
- 仅先触发 TP 的样本标为盈利，先触发 SL 的样本标为亏损。
- 同根 OHLC 同时覆盖 TP/SL 时标记为不确定并排除，除非有更高精度数据确认顺序。
- 未入场、超时、数据不足和不确定样本分别记录，不能全部当成亏损样本。
- 按时间顺序划分训练、验证和最终测试区，禁止随机打乱。
- 归一化参数只能在训练区拟合。
- 最终测试区在模型、阈值和参数冻结前不得访问。

## 8. 模型训练与 ONNX 导出

### 8.1 模型研究顺序

1. 常数分类基线。
2. 逻辑回归基线。
3. 可稳定导出 ONNX 的受控树模型或梯度提升模型。

模型类型不能只因名称是 LightGBM 而固定；必须先证明训练库、ONNX 转换器和 ONNX Runtime 运算符兼容。若 LightGBM 导出不稳定，应选择可验证的等价模型，不得引入运行时 Python。

### 8.2 评估指标

- 基准率、Precision、Recall、F1。
- PR-AUC、ROC-AUC。
- Log Loss、Brier 分数和概率校准表。
- 成本后每笔期望、Profit Factor、最大回撤、最长连亏和交易数。

`Precision >= 0.6` 只能作为候选指标，不能单独解锁交易系统。

### 8.3 ONNX 契约

每个模型版本必须固定：

- 模型版本和 SHA-256。
- ONNX opset。
- 输入节点名、形状和 `float32` 数据类型。
- 特征版本、字段顺序和归一化参数。
- 输出节点名、概率或 logits 语义、正类索引。
- 训练、验证和测试时间范围。
- 概率阈值和适用品种周期。

### 8.4 导出验收

- ONNX 模型通过结构检查。
- 固定黄金样本上，训练端与 C# ONNX Runtime 输出误差不超过冻结上限。
- 缺失特征、字段错序、形状错误、模型损坏或版本不匹配时 cBot 必须失败关闭。

## 9. cBot 运行流程

1. `OnStart()` 校验参数、模型版本、特征数量、输出节点和风险边界。
2. 初始化指标、ONNX 推理会话、策略状态和唯一 `Label`。
3. `OnBarClosed()` 只处理已收盘 K 线。
4. 检测 Pinbar；非 Pinbar 记录或跳过。
5. 组装固定顺序的 `float32` 特征张量。
6. 执行本地 ONNX 推理并校验输出有限且位于合法范围。
7. 依次执行 ADX、概率、点差、持仓、日亏损、保证金和交易量检查。
8. 条件全部通过后，设置硬止损和止盈并下单。
9. 检查 `TradeResult`，记录成功或拒绝原因。
10. `OnError()` 记录错误；连续异常进入保护模式并停止新开仓。

## 10. 强制风控

- 单笔风险不得超过账户权益 1%，默认值应更保守。
- 同品种同策略最多一笔仓位，不允许加仓。
- 每笔订单必须在创建时设置硬止损。
- 最大点差必须是中文 cTrader 参数。
- 日累计亏损达到 3% 或冻结阈值后停止新开仓。
- 连续亏损达到上限后停止新开仓。
- 交易量必须按品种最小值、最大值和步进向下合法化，并复核实际风险。
- 所有仓位查询和操作必须同时匹配 `Label` 与 `SymbolName`。
- 模型异常、数据不足、参数非法、保证金不足或交易结果失败时禁止继续开仓。
- 禁止马丁、网格、摊平、无限加仓和无止损路径。

## 11. 参数与注释规范

- 所有 `[Parameter]` 显示名称和 `Group` 必须使用中文。
- 显示名称必须包含必要单位，例如 pip、百分比、UTC 和 K 线数。
- 每个参数属性和每个方法必须有 XML `<summary>`。
- 每个方法参数必须有 XML `<param>`，非 `void` 方法必须有 `<returns>`。
- C# 标识符保持英文，不使用中文变量名或方法名。
- 参数必须有 `MinValue`、`MaxValue` 或代码级边界校验。

## 12. 回测与验收

### 12.1 模型门禁

- 有效 Pinbar 样本达到冻结的最低数量。
- 模型相对常数、逻辑回归和无模型规则基线有稳定增量。
- 概率具有基本校准能力。
- 最终样本外成本后净期望为正且不依赖少数交易。

### 12.2 回测门禁

原文参考值：Profit Factor >= 1.5、最大回撤 <= 15%、夏普 >= 1.2、最长连亏 <= 6。最终阈值必须在开发前结合品种、周期、样本数和成本模型冻结。

还必须完成：

- 多个 walk-forward 窗口。
- 参数邻域敏感性测试。
- 点差、手续费和滑点压力测试。
- ONNX 模型与规则基线同口径对照。
- cTrader Release 编译和规范校验。

### 12.3 模拟盘门禁

- 连续运行不少于 30 个自然日并达到冻结的最少信号数。
- 信号、特征、概率、订单、滑点、错误和熔断日志完整。
- cBot 重启后不重复处理信号、不误操作其他仓位。
- 模型推理错误、订单拒绝和网络中断可识别并安全恢复。

## 13. 权限与模型发布

- cBot 按需求默认使用 `AccessRights.FullAccess`，用于加载外部 ONNX 模型文件及 ONNX Runtime 所需原生组件。
- README 必须说明 FullAccess 权限可访问文件、网络和系统资源的风险，并记录最小权限替代方案。
- 文件访问仅允许冻结的模型目录和元数据文件；禁止扫描账户目录、用户文档或任务范围外路径。
- 即使具备 FullAccess 权限，也禁止网络下载模型、上传日志、调用远程预测服务或访问未声明网络地址。
- 模型路径必须通过规范化和目录边界校验，禁止相对路径穿越。
- 后续若验证嵌入资源可在 `AccessRights.None` 下稳定运行，应作为降低权限的独立安全任务评估，不得静默切换行为。
- 模型、特征和 cBot 版本必须一一对应。
- 不允许运行时自动替换模型。

## 14. 已知限制

- ONNX Runtime NuGet 包、目标框架、原生依赖和 cTrader FullAccess 权限运行环境兼容性需要通过最小编译与运行探针确认。
- 不同训练库导出的树模型可能依赖不同 ONNX 运算符；必须实际验证，不能只验证文件扩展名。
- OHLC 回测无法可靠判断同一根 K 线内止盈止损顺序。
- 历史回测不能完整复现实盘滑点、流动性和跳空。
- 30 天模拟盘可能不足以覆盖低频策略的全部市场状态。
- 历史表现和模型概率均不能保证未来盈利。

## 15. 风险声明

本系统仅用于研发、回测和模拟盘验证，不构成投资建议，也不授权自动实盘部署。杠杆、模型失效、数据漂移、滑点和平台故障可能造成严重亏损。任何真实账户部署必须作为独立任务重新评审并获得明确授权。

# GoldShortMlBot：黄金 M5/M15 量价机器学习 cBot

## 目标

依据本项目内的《黄金短线策略设计方案.md》实现一条可复现的研发链：

1. Python 读取 XAUUSD/GOLD 的已收盘 M5 OHLCV。
2. 计算价格行为、技术指标、tick volume 与 M15 趋势共 28 项冻结特征。
3. 使用未来 10 根内先触达 `±1.5 × ATR14` 的方向作为二分类标签。
4. 按 60%/20%/20% 严格时序切分，训练 LightGBM 并导出 ONNX。
5. C# cBot 在 M5 已收盘 K 线上本地推理，叠加趋势、形态、量比、RSI、结构空间和硬风控后执行。

这是一套 **v0.1 研发实现**，不是盈利证明，也不授权自动实盘部署。

## 适用范围

- 品种：经纪商的 `GOLD` 或 `XAUUSD`（需要自行核对 pip、合约和 tick volume 定义）。
- 执行周期：M5。
- 趋势周期：M15，由 M5 按 UTC 15 分钟桶聚合。
- 模型：LightGBM 二分类，输出 `P(up)`；做空概率为 `1 - P(up)`。
- 数据：UTC、已收盘、时间递增的 OHLCV；`volume` 使用 cTrader tick volume。

## 项目结构

```text
GoldShortMlBot/
  GoldShortMlBot.slnx
  GoldShortMlBot/                 # cAlgo.API Robot、特征与风控
  GoldShortMlBot.Onnx/            # ONNX Runtime 推理封装
  config/                         # 凭据占位示例；真实 secret 不进 Git
  Research/
    gold_short_ml/                # Python 数据、特征、标签、训练、Open API 和导出
    scripts/train_model.py        # 端到端训练入口
    scripts/fetch_ctrader_data.py # Open API 授权与 M5 历史数据下载
    requirements.txt
    requirements-openapi.txt
    datasets/                     # Git 忽略
    runs/                         # Git 忽略
  runtime/                        # Git 忽略；部署模型与 scaler
```

## Python 训练

### 1. 安装训练依赖

```powershell
py -3.12 -m venv .\GoldShortMlBot\Research\.venv
.\GoldShortMlBot\Research\.venv\Scripts\python.exe -m pip install -r .\GoldShortMlBot\Research\requirements.txt
```

### 2. 安装 cTrader Open API 依赖

官方 `ctrader-open-api` SDK 固定了旧版 protobuf，和 ONNX 训练依赖分环境安装最稳妥：

```powershell
py -3.12 -m venv .\GoldShortMlBot\Research\.venv-openapi
.\GoldShortMlBot\Research\.venv-openapi\Scripts\python.exe -m pip install -r .\GoldShortMlBot\Research\requirements-openapi.txt
```

### 3. 安全配置凭据

不要把 Client Secret 写入项目文件、README、命令行参数或 Git。先交互式保存到系统凭据管理器：

```powershell
.\GoldShortMlBot\Research\.venv-openapi\Scripts\python.exe .\GoldShortMlBot\Research\scripts\fetch_ctrader_data.py set-credentials
```

也可以用环境变量提供：`CTRADER_CLIENT_ID`、`CTRADER_CLIENT_SECRET`、`CTRADER_REDIRECT_URI`、`CTRADER_HOST`。示例见 `config/credentials.example.env`，其中只有占位符。

### 4. 完成 OAuth 并下载 M5 CSV

```powershell
# 1) 生成授权 URL，在浏览器登录并完成应用授权
.\GoldShortMlBot\Research\.venv-openapi\Scripts\python.exe .\GoldShortMlBot\Research\scripts\fetch_ctrader_data.py auth-url

# 2) 将回调中的 code 换为 token（token 保存到系统凭据管理器）
.\GoldShortMlBot\Research\.venv-openapi\Scripts\python.exe .\GoldShortMlBot\Research\scripts\fetch_ctrader_data.py exchange-code --code <authorization_code>

# 3) 列出账号，确认 demo/live 与 ctidTraderAccountId
.\GoldShortMlBot\Research\.venv-openapi\Scripts\python.exe .\GoldShortMlBot\Research\scripts\fetch_ctrader_data.py list-accounts

# 4) 下载 GOLD/XAUUSD M5（按 7 天分页，输出前执行 OHLCV 审计）
.\GoldShortMlBot\Research\.venv-openapi\Scripts\python.exe .\GoldShortMlBot\Research\scripts\fetch_ctrader_data.py fetch `
  --symbol GOLD --from 2024-01-01 --to 2026-09-18 `
  --out .\GoldShortMlBot\Research\datasets\ctrader\GOLD_M5.csv
```

也可以使用自有 CSV。固定列如下：

```text
time,open,high,low,close,volume
2024-01-02T00:00:00Z,2062.10,2062.80,2061.70,2062.50,1532
```

要求：

- `time` 为 UTC M5 开盘时间，每行是一根已收盘 K 线。
- 不允许重复时间、非有限值、负成交量或非法 OHLC。
- 建议至少两年以上数据；原始行情不得提交 Git。

### 5. 训练真实数据

```powershell
.\GoldShortMlBot\Research\.venv\Scripts\python.exe .\GoldShortMlBot\Research\scripts\train_model.py `
  --csv D:\data\gold_m5.csv
```

输出位于 `Research/runs/<UTC时间>/`：

- `dataset.csv`：含标签的 28 项特征数据集。
- `model.txt`：LightGBM 原生模型。
- `model.onnx`：cBot 使用的本地推理模型。
- `scaler.json`：训练段均值/标准差和冻结特征顺序。
- `metrics.json`：训练、验证、测试指标和特征重要性。
- `onnx_parity.json`：LightGBM 与 ONNX Runtime 概率一致性。

### 6. 管线冒烟测试

```powershell
.\GoldShortMlBot\Research\.venv\Scripts\python.exe .\GoldShortMlBot\Research\scripts\train_model.py `
  --synthetic --bars 12000 --out .\GoldShortMlBot\Research\runs\smoke
```

合成数据只验证代码可运行，不能用于回测、交易或模型有效性结论。

## 冻结模型合同

- 输入节点：`input`，`float32 [N, 28]`。
- 输出节点：`probabilities`，`float32 [N, 2]`。
- 第 2 列：`P(up)`。
- 特征顺序：`Research/gold_short_ml/config.py` 与 C# `FeatureContract.Names` 必须完全一致。
- 标签：未来 10 根内，上障碍 `close + 1.5×ATR` 先触达为 1；下障碍先触达为 0；同根双触达或未触达剔除。
- 切分：60% 训练、20% 验证、20% 测试，不 shuffle；边界前清除标签前视窗口。

任何特征、公式、顺序、周期、标签、标准化或 ONNX 节点变更都会使旧模型失效，必须重新训练和验证。

## cBot 构建与部署

```powershell
dotnet build .\GoldShortMlBot\GoldShortMlBot.slnx -c Release
```

部署步骤：

1. 把同一次训练生成的 `model.onnx` 与 `scaler.json` 放到 cBot 可访问目录。
2. 在 cTrader Algo 编译并把 cBot 挂到 `GOLD/XAUUSD M5` 图表。
3. 参数中填写两个文件路径；先使用回测和模拟账户。
4. 核对经纪商 pip、最小手数、tick volume 和交易时段。
5. 禁止在未完成门禁前用于真实账户。

### AccessRights 提权说明

Robot 使用 `AccessRights.FullAccess`，仅因为需要读取本地 `model.onnx`、`scaler.json` 并加载 ONNX Runtime 原生组件。代码不访问网络、不保存账号密码、不启动外部进程。FullAccess 会扩大文件访问面；部署时应只指向 cBot 自己的受控模型目录。若目标 cTrader 版本验证嵌入模型可在 `AccessRights.None` 下运行，应另行降权。

## 入场规则

做多必须同时满足：

- M15 EMA20 > EMA50 且 M15 收盘在 EMA200 上方。
- M5 看涨 Pin Bar、看涨吞没、看涨内包或 EMA20 附近止跌候选。
- 量比 ≥ 1.20。
- RSI14 为 40~65。
- 距过去 20 根前高 ≥ 0.8 ATR。
- `P(up) ≥ 0.55`；`0.55~0.62` 为弱信号，风险减半。

做空使用镜像规则，RSI14 为 35~60，概率为 `1-P(up)`。

## 参数与风险控制

| 参数 | 默认值 | 说明 |
| --- | ---: | --- |
| 强/弱概率阈值 | 0.62 / 0.55 | 弱信号风险减半、目标缩至 1 ATR |
| 单笔风险 | 0.50% | 上限 1%；按止损距离反推 units |
| 止损 | 1.2 ATR | 每笔订单强制设置 |
| 初始盈亏比 | 2.0R | 强信号初始止盈 |
| 第一目标位 | 1.5 ATR | 尝试平半仓并移保本 |
| 时间止损 | 15 根 | 浮盈不足 0.3 ATR 则平仓 |
| 单日/单周亏损 | 3% / 6% | 触及后停止开新仓 |
| 最大持仓 | 1 | 仅统计本 Label 和当前品种 |
| 每日最大交易 | 10 | 防止过度交易 |
| 连亏 2/3/5 笔 | 减半/停1天/停7天 | 不通过加仓追回亏损 |

## 测试与验收门禁

最低要求：

1. `dotnet build` 通过，cBot 标准校验脚本通过。
2. Python 合成数据端到端管线通过。
3. ONNX 与 LightGBM 上涨概率最大误差 `< 1e-6`。
4. 使用至少两年真实 M5 数据，并保留最近 20% 严格样本外测试。
5. 回测至少 300 笔；胜率 ≥45%、盈亏比 ≥1.8、最大回撤 ≤12%、夏普 ≥1.2。
6. 完成滚动 6 月训练 + 1 月测试的 Walk-Forward、参数敏感性和交易顺序蒙特卡洛。
7. cTrader 中人工抽样核对 Python/C# 特征；未完成逐值一致性验证前视为 No-Go。
8. 模拟盘至少运行一个月，再评审是否进入微仓阶段。

## 已知限制

- 当前未接入财经日历；非农、CPI、FOMC 前后 15 分钟必须由操作者手动停用 cBot。
- 训练端使用固定训练集 scaler，属于可部署合同；设计方案中的“滚动 1000 根 Z-Score”未在 v0.1 启用，避免训练端与 cBot 端窗口状态难以审计。若启用必须作为新模型版本重做一致性验证。
- M15 由当前可见 M5 聚合；每个 15 分钟桶内的 5、10 分钟时点使用不完整 M15 桶，训练和 cBot 口径一致，但需在回测中评估。
- tick volume 不是交易所集中成交量，跨经纪商可能发生分布漂移。
- Open API 拉取模块已通过离线转换和分页测试，但尚未使用真实授权账号执行端到端下载；首次接入应先拉取 1 天 M5，核对价格缩放、成交量与预期 K 线数量。
- 本地未包含真实历史数据、已训练生产模型或盈利回测报告。
- Python/C# 特征虽然按同一公式实现，仍需用真实黄金样本建立自动逐值 parity 工具后才能发布。

## 风险声明

该项目仅供研究和软件验证，不构成投资建议。杠杆、滑点、跳空、经纪商合约差异、模型漂移和过拟合都可能造成超出回测的损失。历史表现不代表未来收益；任何真实资金使用都应由用户独立评审并承担风险。


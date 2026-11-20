# AgentSignalBot — OpenAI 兼容 Chat Completions API（DeepSeek）多周期量化分析 cBot

## 目标

基于 OpenAI 兼容 Chat Completions API（当前对接 DeepSeek），用「量化提示词」让智能体对当前图表品种做多周期（1H / 4H / D1）行情分析，返回结构化的方向、置信度、止损与止盈，经内置风控门禁后自动下单。

## 适用范围

- cTrader Algo cBot（C#，`Robot`）。
- 目标品种：运行实例所挂载的**当前图表品种**（`SymbolName`）。
- 多周期：H1 / H4 / D1，可单独开关。
- 运行模式：默认 `Simulation`（只分析、不实盘），切到 `Live` 才真正下单。

## 边界（重要）

1. **权限**：本 cBot 默认使用 `AccessRights.None`，通过 cTrader 官方“网络访问”功能的 `cAlgo.API.Http` 访问互联网。官方文档说明 `AccessRights.None` 即可访问网络资源，无需提权。
2. **密钥**：`API 密钥` 只作为 cBot 运行时参数使用，**绝不写入源码，也不得提交到 Git**。仓库规范禁止在源码中保存账号、密码、Token、真实账户信息。
3. **禁止特性**：本策略不实现马丁、网格、无限加仓、无止损逻辑；不绕过新闻风控。
4. **不触碰非本策略仓位**：所有订单使用唯一 `Label`（`EAHubs.AgentSignalBot.v0.1`）隔离，只管理本标签在本品种上的仓位。

## 已知限制

- **无法在 cTrader 回测中调用外部智能体 API**（回测环境通常离线/网络不可用）。因此本 cBot 只能通过 **模拟盘或实盘** 验证，无法进行可靠的历史回测。
- 分析结论依赖智能体质量与模型能力，存在不可复现、误判与延迟风险。
- API 调用会产生费用；`信号间隔（分钟）` 用于控制调用频率。
- 多周期输入使用“最近已收盘 K 线”（按参考时间对齐），避免把未收盘的粗周期 K 线送入提示词。

## 参数说明

| 参数 | 代码字段 | 默认值 | 说明 |
| --- | --- | --- | --- |
| API 密钥 | `ApiKey` | 空 | OpenAI API 密钥，运行参数，勿提交。 |
| API 接口地址 | `ApiEndpoint` | `https://api.deepseek.com/chat/completions` | DeepSeek Chat Completions API 地址。 |
| 模型名称 | `Model` | `deepseek-v4-flash` | 以 DeepSeek 当前可用模型为准。 |
| 策略提示词 | `StrategyPrompt` | 内置多周期量化分析指令（`DefaultStrategy`） | 只负责「策略」：发送给智能体的系统指令中的策略部分；留空时使用默认策略。返回格式约束固定追加，不可通过此参数修改。 |
| 运行模式 | `ExecutionMode` | `Simulation` | `Simulation` 仅分析不下单；`Live` 才会下单。 |
| 纳入 1H 周期 | `UseH1` | 开 | 是否把 H1 纳入分析。 |
| 纳入 4H 周期 | `UseH4` | 开 | 是否把 H4 纳入分析。 |
| 纳入 D1 周期 | `UseD1` | 开 | 是否把 D1 纳入分析。 |
| 每周期K线数量 | `BarsPerTimeframe` | 30 | 每个周期纳入提示词的已收盘 K 线数。 |
| 最低置信度 | `MinConfidence` | 0.60 | 低于该值的信号不交易。 |
| 最大持仓数 | `MaxPositions` | 1 | 该策略允许的最大同时持仓数。 |
| 仓位计算方式 | `SizingMode` | `RiskPercent` | 按风险百分比或固定交易单位数。 |
| 每单风险百分比 | `RiskPercent` | 0.5 | 每单风险占账户权益的百分比。 |
| 固定交易单位数 | `FixedVolumeUnits` | 1000 | 固定单位数；FX 品种 1000 单位通常约 0.01 手。 |
| 信号间隔（分钟） | `MinSignalIntervalMinutes` | 60 | 两次分析之间的最小间隔。 |
| 最小止损距离（pip） | `MinStopPips` | 5.0 | 允许的最小止损距离。 |
| 采用智能体止损止盈 | `UseAiStopLossTakeProfit` | 开 | 优先使用智能体给出的止损止盈价。 |
| 回退止损距离（pip） | `FallbackStopLossPips` | 20.0 | 智能体未给合理止损时的回退距离。 |
| 回退止盈距离（pip） | `FallbackTakeProfitPips` | 40.0 | 智能体未给合理止盈时的回退距离。 |

## 工作流程

`OnBarClosed`（当前图表 K 线收盘）→ 采集 H1/H4/D1 最近已收盘 K 线 → 组装量化提示词 → 调用 OpenAI 兼容 Chat Completions API（`response_format=json_object` 结构化输出）→ 解析方向/置信度/止损/止盈 → 风控门禁（方向、置信度、持仓数、止损止盈合法性）→ 计算仓位 → `Simulation` 仅打印，`Live` 执行市价单（唯一 Label + 止损止盈）。

## 安装与使用

1. 在 cTrader Algo 中导入 `AgentSignalBot.algo`。
2. 将 cBot 拖到任意品种图表（建议 H1 及以上）。
3. 填 `API 密钥`，并按需调整模型与风控参数。
4. 先用 `运行模式 = Simulation` 观察输出，确认无误后再切 `Live`。
5. 开启 AutoTrading 后才会执行下单。

## 项目结构

```text
AgentSignalBot/
  AgentSignalBot.slnx
  AgentSignalBot/
    AgentSignalBot.cs           # Robot 入口
    Models/                     # 信号与请求 DTO
    Services/                   # 提示词、OpenAI 客户端、风控、仓位
  README.md
  docs/
    strategy-spec.md
    risk-model.md
```

## 风险声明

自动交易不能保证盈利。历史回测不代表未来表现。外部 AI 分析存在不可控的不确定性。请仅在可承受损失的账户上运行，并先在 Simulation / 模拟账户充分观察。

## 官方资料

- cTrader Algo 网络访问：https://help.ctrader.com/ctrader-algo/how-tos/all-algos/use-network-access/
- DeepSeek API（Chat Completions）：https://api-docs.deepseek.com/api/create-chat-completion
# MacdRsiCrossBot（cTrader cBot + Docker 部署版）

## 1. 目标

将 MQL5 策略 `MacdRsiDivergence/MacdRsiDivergenceAlgo.mq5`（RSI 超卖/超买 + 自定义周期 MACD 金叉/死叉 + ATR 止盈止损 + 三档每手金额移动止损）完整移植为 cTrader C# cBot，支持在 cTrader Desktop、cTrader Cloud 以及无头 Linux Docker 容器（`ghcr.io/spotware/ctrader-console:5.9.11`）中运行。

## 2. 适用范围与目录结构

```text
cbots/MacdRsiCrossBot/
  MacdRsiCrossBot.sln                  # 解决方案（兼容 .NET 8 Docker 与本地 .NET SDK）
  MacdRsiCrossBot.Core/                # 纯 C# 策略状态机、跨周期收盘计算、ATR/移动止损、执行保护与日志格式化
  MacdRsiCrossBot/                     # cTrader Robot 分层运行层，编译生成 MacdRsiCrossBot.algo
    MacdRsiCrossBot.cs                 # Robot 宿主入口（生命周期回调与模块组装）
    MacdRsiCrossBot.Parameters.cs      # cTrader 可视化/CLI 参数声明分部类
    Application/                       # 应用编排层（TradingSessionCoordinator）
    MarketData/                        # 行情与指标数据层（IndicatorMarketDataFeed）
    Execution/                         # 风控门禁、下单执行与分档移动止损服务
    Logging/                           # 结构化中文日志层（StrategyLogger）
  MacdRsiCrossBot.Tests/               # xUnit 核心逻辑、执行保护与风控单元测试
  Dockerfile                           # 多阶段 Docker 构建与单测验证
  compose.yaml                         # 本地一键构建并导出 .algo 产物
  deploy/                              # ctrader-console Docker 运行配置与 .env.example
  docs/
    strategy-spec.md                   # 策略规则说明
    risk-model.md                      # 风控边界与异常保护说明
```

## 3. 边界

- 权限固定为 `AccessRights.None`，时区固定为 `TimeZones.UTC`。
- 不包含马丁、网格、无止损或无限加仓逻辑。
- 仅管理与 `BotLabel` 和当前 `SymbolName` 同时匹配的持仓，绝不触碰人工或其他策略仓位。
- 默认 `EnableTrading = false`（仅记录信号日志），需人工在模拟盘核验后显式启用。

## 4. 参数说明

| 分组 | 中文显示名 | C# 属性 / CLI 环境变量名 | 默认值 | 说明 |
| --- | --- | --- | --- | --- |
| RSI 参数 | RSI 周期(根) | `RsiPeriod` | `14` | 图表周期 RSI 根数 |
| RSI 参数 | RSI 计算价格 | `RsiAppliedPrice` | `Close` | RSI 价格口径 |
| RSI 参数 | RSI 超卖阈值 | `OversoldLevel` | `30.0` | `<=` 该值判为超卖 |
| RSI 参数 | RSI 超买阈值 | `OverboughtLevel` | `70.0` | `>=` 该值判为超买 |
| MACD 参数 | 启用自定义MACD周期 | `UseCustomMacdTimeFrame` | `true` | `false` 时自动跟随图表/CLI `PERIOD` |
| MACD 参数 | MACD 应用时间周期 | `MacdTimeFrame` | `Minute30` | 开启自定义周期时生效（默认半小时周期） |
| MACD 参数 | MACD 快线周期(根) | `MacdFastPeriod` | `12` | 须小于慢线周期 |
| MACD 参数 | MACD 慢线周期(根) | `MacdSlowPeriod` | `26` | 须大于快线周期 |
| MACD 参数 | MACD 信号线周期(根) | `MacdSignalPeriod` | `9` | 信号线周期 |
| MACD 参数 | MACD 计算价格 | `MacdAppliedPrice` | `Close` | MACD 价格口径 |
| 交易与风控 | 启用实际下单 | `EnableTrading` | `false` | `false` 时只打日志不下单 |
| 交易与风控 | 每次交易手数(手) | `LotSize` | `0.10` | 下单前按品种规则标准化 |
| 交易与风控 | 最大允许滑点(pip) | `MaxSlippagePips` | `2.0` | `> 0` 使用市价范围单，`0` 为普通市价单 |
| 交易与风控 | 最大允许点差(pip) | `MaxSpreadPips` | `5.0` | `0` 关闭点差过滤 |
| 交易与风控 | 最大同时持仓数(笔) | `MaxPositions` | `1` | 同品种同标签最大持仓数 |
| 交易与风控 | 策略持仓标签 | `BotLabel` | `EAHubs.MacdRsiCrossBot.v1` | 仓位隔离标签 |
| ATR 止盈止损 | 启用ATR止损 | `UseAtrStopLoss` | `true` | 开启实际下单时必须为 `true` |
| ATR 止盈止损 | 止损距离(ATR倍数) | `AtrStopMultiplier` | `1.5` | 基于上一根已收盘图表 ATR |
| ATR 止盈止损 | 启用ATR止盈 | `UseAtrTakeProfit` | `true` | 是否附带 ATR 止盈 |
| ATR 止盈止损 | 止盈距离(ATR倍数) | `AtrTakeProfitMultiplier` | `3.0` | 基于上一根已收盘图表 ATR |
| ATR 止盈止损 | ATR 计算周期(根) | `AtrPeriod` | `14` | 图表周期 ATR 周期 |
| 分档移动止损 | 启用分档移动止损 | `UseTrailingStop` | `false` | 按每手账户货币毛利单向推进止损 |
| 分档移动止损 | 第一档触发金额(每手账户货币) | `TrailTrigger1` | `100.0` | 达该值移至第一档锁利 |
| 分档移动止损 | 第一档锁利金额(每手账户货币) | `TrailLock1` | `10.0` | 第一档锁利金额 |
| 分档移动止损 | 第二档触发金额(每手账户货币) | `TrailTrigger2` | `150.0` | 达该值移至第二档锁利 |
| 分档移动止损 | 第二档锁利金额(每手账户货币) | `TrailLock2` | `50.0` | 第二档锁利金额 |
| 分档移动止损 | 第三档触发金额(每手账户货币) | `TrailTrigger3` | `200.0` | 达该值移至第三档锁利 |
| 分档移动止损 | 第三档锁利金额(每手账户货币) | `TrailLock3` | `60.0` | 第三档锁利金额 |

## 5. 服务器部署（全局 GitHub Actions 变量）

- **全局 Repository Variables**：
  - 服务器连接：`CTRADER_DEPLOY_HOST`（默认 `38.247.136.245`）、`CTRADER_DEPLOY_USER`（默认 `administrator`）、`CTRADER_DEPLOY_PORT`（可选，默认 `22`）、`CTRADER_DEPLOY_PASSWORD`（Ubuntu SSH 密码，运行时日志自动脱敏）。
  - cTrader 账号：`CTRADER_CTID`、`CTRADER_ACCOUNT`、`CTRADER_PASSWORD`（运行时日志自动脱敏）。
  - 策略参数：`MACD_RSI_CROSS_CBOTSET`（可选，标准 `.cbotset` JSON；未配置时自动使用仓库默认预设 [MacdRsiCrossBot-M30Macd.cbotset](presets/MacdRsiCrossBot-M30Macd.cbotset)）。
- **目标路径**：`/home/quant/macd-rsi-cross-bot`（独立 Compose 项目名 `macd-rsi-cross-bot`，与 `/home/quant` 下已有 cBot 完全隔离）。
- **自动化部署流水线**：`.github/workflows/macd-rsi-cross-ctrader.yml`（推送 `master` 或手动 `workflow_dispatch` 构建测试通过后自动部署，PR 与 `develop` 仅构建验证不部署）。
- 完整手动与自动部署步骤见 [deploy/README.md](deploy/README.md)。

## 6. 测试与验收门禁

1. `dotnet build MacdRsiCrossBot.sln -c Release`：通过 C# 编译、cTrader `.algo` 打包及 `Validate-CBotStandards.ps1` 注释/中文参数校验。
2. `dotnet test MacdRsiCrossBot.Tests/MacdRsiCrossBot.Tests.csproj -c Release`：全部核心状态机、跨周期排序、ATR 保护与分档移动止损单测通过。
3. 上线前必须在 cTrader 模拟账户或回测中完成样本内/样本外测试，并用 `ctrader-console metadata` 验证 `.algo`。

## 7. 已知限制

- cBot 重启后内存中的“已超卖/超买等待状态”会重新从当前已收盘 K 线开始观测，不持久化未触发的等待标记。
- cTrader 中 `Symbol.TickValue` 在实例启动时采样，极端汇率波动品种的每手金额折算可能存在轻微偏差。
- 与 MT5 相比，不同经纪商的报价源、K 线切分时间及 `PipSize` 定义可能存在差异，上线前须按具体品种校准 `MaxSpreadPips` 与 `MaxSlippagePips`。

## 8. 风险声明

自动交易不保证盈利，历史回测不代表未来表现。请先在模拟账户与小手数条件下充分验证参数、点差、滑点和容器运维监控后再考虑实盘。

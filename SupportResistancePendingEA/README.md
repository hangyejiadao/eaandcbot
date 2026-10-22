# 支撑阻力挂单 cBot（cTrader / C#）

本目录包含可编译的 cTrader cBot、纯 C# 核心算法、自动化测试，以及用 Docker 构建 `.algo` 产物后通过 `ctrader-cli.exe run` 启动机器人的脚本。

- [详细开发设计文档](docs/开发设计文档.md)
- [测试验收清单](docs/测试验收清单.md)
- [Docker 与 cTrader CLI 部署](docs/Docker与CTraderCLI部署.md)

硬性规则：**一次一单、每单随挂单提交有效止损、不加仓**。挂单、发送中、撤单中、持仓或平仓中都占唯一名额；上一单完全结束后，最早下一根进场 K 线才评估下一笔。

## 已实现

- H1 已收盘摆动点识别、支撑阻力聚类、评分、触碰、失效、过期与消耗
- W 底支撑、M 顶阻力及颈线突破持久确认
- M15 回踩 Buy Limit / Sell Limit，随单绝对 SL/TP 和服务器到期时间
- 最近对侧区域止盈、净收益风险比、动态金额估值与风险预算 units
- 唯一交易名额、持仓 SL 核对、日损失锁定、连亏暂停
- Docker 内执行测试并构建 `SupportResistancePendingBot.algo`
- PowerShell 启动脚本调用 `ctrader-cli.exe run`

## 构建产物

```powershell
pwsh ./scripts/Build-Artifact.ps1
```

成功后产物位于：

```text
artifacts/SupportResistancePendingBot.algo
```

脚本会执行：

1. Docker 内运行核心测试
2. Docker 内构建 cBot
3. 导出 `.algo`
4. 调用 `ctrader-cli build`
5. 调用 `ctrader-cli metadata` 校验机器人名称

## 用 cTrader CLI 执行

密码只通过密码文件提供，不写入脚本或仓库：

```powershell
$env:CTRADER_CTID = 'your-ctid-or-email'
$env:CTRADER_PWD_FILE = 'C:\secure\ctrader-password.txt'
$env:CTRADER_ACCOUNT = '1234567'
$env:CTRADER_SYMBOL = 'EURUSD'

pwsh ./scripts/Run-CTraderCli.ps1 -Period h1 -ValidateOnly
pwsh ./scripts/Run-CTraderCli.ps1 -Period h1
```

默认 `EnableTrading=false`，只运行分析。确认品种、参数和风险后在本次命令中启用交易：

```powershell
pwsh ./scripts/Run-CTraderCli.ps1 `
  -Period h1 `
  -EnableTrading `
  -CommissionPerLot 7 `
  -UsePatternNecklineFilter
```

说明：`ctrader-cli.exe` 是 Windows cTrader Algo 工具，实际机器人运行在 cTrader 环境中；Linux Docker 负责可重复构建、测试和导出 `.algo`，不能替代 cTrader 的实时行情与账户会话。

## 本地验证

```powershell
dotnet build SupportResistancePendingEA.sln -c Release -p:AlgoPublish=false
dotnet test tests/SupportResistance.Core.Tests/SupportResistance.Core.Tests.csproj -c Release
```

当前状态：源码、Docker 构建和 CLI 元数据校验已完成；真实账户模拟交易与样本外回测仍需使用目标经纪商执行。默认参数不是盈利承诺。

版本 V1.3；日期 2026-10-23。

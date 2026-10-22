# Docker 与 cTrader CLI 部署

## 1. 执行边界

`ctrader-cli.exe` 是 Windows cTrader Algo 工具，`run` 会连接 cTrader 账户并启动 cBot。Linux Docker 容器不能提供 cTrader 桌面 Algo 会话，因此本项目采用两段式流程：

```text
Windows 主机 / Docker
  构建、单元测试、导出 .algo
        ↓
Windows 主机 / ctrader-cli.exe
  校验 .algo 并执行机器人
```

Docker 的作用是让构建和测试可重复；真正执行机器人的命令始终是 `ctrader-cli.exe run`。

## 2. 前置条件

- Docker Desktop 已启动
- 本机已安装 cTrader 5.9 或更高版本
- `ctrader-cli.exe` 位于 `%LOCALAPPDATA%\Spotware\cTrader\<实例ID>`，或通过 `CTRADER_CLI_PATH` 指定
- 已准备 cTID、交易账户、交易品种和密码文件

密码文件只保存密码文本。不要提交到 Git，也不要通过命令行明文传密码。

## 3. 构建产物

```powershell
pwsh ./scripts/Build-Artifact.ps1
```

脚本行为：

1. `docker compose build artifact-builder`
2. Docker 内执行 `dotnet test`
3. Docker 内构建 cBot
4. 导出 `artifacts/SupportResistancePendingBot.algo`
5. 本机调用 `ctrader-cli build <project> -q`
6. 本机调用 `ctrader-cli metadata <algo>`

成功标志：

```text
artifacts/SupportResistancePendingBot.algo
```

元数据名称必须为：

```text
SupportResistancePendingBot
```

## 4. 只校验，不连接账户

```powershell
pwsh ./scripts/Run-CTraderCli.ps1 -ValidateOnly
```

该命令只检查本地 `.algo` 和 `ctrader-cli metadata`，不需要凭据。

## 5. 环境变量

```powershell
$env:CTRADER_CTID = 'your-ctid-or-email'
$env:CTRADER_PWD_FILE = 'C:\secure\ctrader-password.txt'
$env:CTRADER_ACCOUNT = '1234567'
$env:CTRADER_SYMBOL = 'EURUSD'
$env:CTRADER_CLI_PATH = 'C:\Users\you\AppData\Local\Spotware\cTrader\<instance>\ctrader-cli.exe'
```

后两项中，`CTRADER_SYMBOL` 必须与账户中实际存在的 symbol 名称一致。

## 6. 分析模式启动

```powershell
pwsh ./scripts/Run-CTraderCli.ps1 -Period h1
```

cBot 默认 `EnableTrading=false`。它会输出区域和计划日志，但不会发送订单。

## 7. 启用交易

先确认 `CommissionPerLot` 与目标账户实际费用一致：

```powershell
pwsh ./scripts/Run-CTraderCli.ps1 `
  -Period h1 `
  -EnableTrading `
  -CommissionPerLot 7
```

启用 W/M 颈线过滤：

```powershell
pwsh ./scripts/Run-CTraderCli.ps1 `
  -Period h1 `
  -EnableTrading `
  -CommissionPerLot 7 `
  -UsePatternNecklineFilter
```

脚本实际执行的核心命令等价于：

```text
ctrader-cli.exe run <algo> \
  --ctid=<cTID> \
  --pwd-file=<password-file> \
  --account=<account> \
  --symbol=<symbol> \
  --period=h1 \
  --exit-on-stop \
  --CustomParameterEnableTrading=true \
  --CustomParameterCommissionPerLot=7 \
  --CustomParameterUsePatternNecklineConfirmation=true
```

`ctrader-cli run` 会阻塞并持续输出 cBot 日志，直到机器人停止或进程被终止。

## 8. 其他参数

使用 `-Parameters` 传入任意 cBot 参数：

```powershell
pwsh ./scripts/Run-CTraderCli.ps1 `
  -Period h1 `
  -Parameters @{
    RiskPercent = 0.5
    MaxDailyLossPercent = 2
    MinNetRR = 1.8
    PendingExpiryBars = 8
  }
```

参数名使用 `[Parameter]` 属性名，例如 `RiskPercent`、`MinNetRR`、`PendingExpiryBars`。

## 9. 可选的离线分析服务

如需通过 HTTP 调用同一核心算法：

```powershell
docker compose --profile analyzer up -d
```

接口：

```text
GET  /health
GET  /api/v1/parameters/defaults
POST /api/v1/analyze
```

离线分析服务只返回计划和区域，不连接 cTrader，也不代替 `ctrader-cli run`。

## 10. 安全注意事项

- 先将 `EnableTrading` 保持为 `false`，确认 CLI 参数、symbol、period 和日志正确
- 首次实盘前必须使用目标经纪商模拟账户验证随单绝对 SL/TP、到期时间和单位换算
- 不要把密码写入 README、脚本、日志、Git 或 Docker 镜像
- 一次只允许一个 cBot 实例和一笔活动交易

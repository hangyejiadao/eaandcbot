# Ubuntu 服务器部署说明（`.cbotset` 环境变量配置版）

本目录使用 Spotware 官方无头 Linux 镜像 `ghcr.io/spotware/ctrader-console:5.9.11` 运行编译产物 `MacdRsiCrossBot.algo`，并通过标准 cBot 参数文件 `config/MacdRsiCrossBot.cbotset` 传入全部策略参数（含品种、图表周期、MACD 半小时周期等）。

## 1. 目标服务器与目录隔离

- **服务器地址**：仓库级全局 GitHub Actions 变量 `CTRADER_DEPLOY_HOST`（默认 `38.247.136.245`）
- **SSH 用户与端口**：可选全局变量 `CTRADER_DEPLOY_USER`（默认 `administrator`）与 `CTRADER_DEPLOY_PORT`（默认 `22`）
- **部署目录**：`/home/quant/macd-rsi-cross-bot`
- **Compose 项目名**：`macd-rsi-cross-bot`（与 `/home/quant` 下的 `SupportResistancePendingBot` 完全隔离，互不影响）

最终服务器目录结构：

```text
/home/quant/macd-rsi-cross-bot/
  docker-compose.yml
  .env
  config/MacdRsiCrossBot.cbotset
  artifacts/MacdRsiCrossBot.algo
  secrets/ctrader-cli.pwd
  ctrader-data/
```

## 2. GitHub Actions 一键构建与部署（推荐）

工作流文件：`.github/workflows/macd-rsi-cross-ctrader.yml`

### 2.1 在 GitHub 配置 Repository Variables

打开仓库 **Settings → Secrets and variables → Actions → Variables → Repository variables**：

| Variable 名称 | 是否必填 | 说明 |
| --- | --- | --- |
| `CTRADER_DEPLOY_HOST` | 可选（默认 `38.247.136.245`） | 部署目标服务器 IP（例如 `38.247.136.245`） |
| `CTRADER_DEPLOY_USER` | 可选（默认 `administrator`） | SSH 用户名 |
| `CTRADER_DEPLOY_PORT` | 可选（默认 `22`） | SSH 端口号 |
| `CTRADER_DEPLOY_PASSWORD` | 必填 | 目标 Ubuntu 服务器 SSH 登录密码（工作流运行时自动 `::add-mask::` 脱敏） |
| `CTRADER_CTID` | 必填 | cTrader ID（登录 cTrader 的邮箱地址或 cTID 用户名，非交易账户号） |
| `CTRADER_ACCOUNT` | 必填 | 默认 cTrader 数字交易账户号（若未配置 `MACD_RSI_CROSS_ACCOUNT` 则使用此账户） |
| `MACD_RSI_CROSS_ACCOUNT` | 可选 | `MacdRsiCrossBot` 专用 cTrader 数字交易账户号（如激石 `5387929`），优先于 `CTRADER_ACCOUNT` |
| `CTRADER_PASSWORD` | 必填 | 该 cTrader ID（cTID）的登录密码（工作流运行时自动 `::add-mask::` 脱敏） |
| `MACD_RSI_CROSS_CBOTSET` | 可选 | 标准 cBot `.cbotset` JSON 参数内容（未设置时自动使用仓库默认预设 `presets/MacdRsiCrossBot-M30Macd.cbotset`） |

`MACD_RSI_CROSS_CBOTSET` 标准 `.cbotset` JSON（MACD 半小时周期 `Minute30`，其余对齐 MT5 默认参数）：

```json
{
  "Chart": {
    "Symbol": "XAUUSD",
    "Period": "h1"
  },
  "Parameters": {
    "RsiPeriod": "14",
    "RsiAppliedPrice": "Close",
    "OversoldLevel": "30",
    "OverboughtLevel": "70",
    "UseCustomMacdTimeFrame": "True",
    "MacdTimeFrame": "Minute30",
    "MacdFastPeriod": "12",
    "MacdSlowPeriod": "26",
    "MacdSignalPeriod": "9",
    "MacdAppliedPrice": "Close",
    "EnableTrading": "True",
    "LotSize": "0.1",
    "MaxPositions": "1",
    "BotLabel": "EAHubs.MacdRsiCrossBot.v1",
    "UseAtrStopLoss": "True",
    "AtrStopMultiplier": "1.5",
    "UseAtrTakeProfit": "True",
    "AtrTakeProfitMultiplier": "3",
    "AtrPeriod": "14",
    "UseTrailingStop": "False",
    "TrailTrigger1": "100",
    "TrailLock1": "10",
    "TrailTrigger2": "150",
    "TrailLock2": "50",
    "TrailTrigger3": "200",
    "TrailLock3": "60"
  }
}
```

> 说明：
> - 工作流会自动校验 JSON 合法性，将 `Chart.Symbol` 和 `Chart.Period` 写入 `.env`，并将整份 JSON 写入服务器 `config/MacdRsiCrossBot.cbotset`。
> - 你也可以在 cTrader Desktop 中调整参数后点击 **Save Parameters** 导出 `.cbotset`，直接复制内容粘贴到 `MACD_RSI_CROSS_CBOTSET`。
> - 首次联调如需只观察日志不下单，将 `"EnableTrading"` 改为 `"False"` 即可。

### 2.2 触发方式

- **推送 `master`**：自动编译、运行单测、校验 `.cbotset` 与 `.algo` 元数据，通过后**自动部署**到 `/home/quant/macd-rsi-cross-bot`。
- **推送 `develop` / 发起 PR**：仅执行编译、单测和 `.algo` 校验，不部署。
- **手动触发 `workflow_dispatch`**：立即按当前 `MACD_RSI_CROSS_CBOTSET`（未配置时使用默认预设 `presets/MacdRsiCrossBot-M30Macd.cbotset`）构建并部署到 `/home/quant/macd-rsi-cross-bot`。

## 3. 手动部署方式（不经过 Actions）

```bash
mkdir -p /home/quant/macd-rsi-cross-bot/{artifacts,config,secrets,ctrader-data}
cd /home/quant/macd-rsi-cross-bot
cp .env.example .env
# 将 presets/MacdRsiCrossBot-M30Macd.cbotset 复制到 config/MacdRsiCrossBot.cbotset
# 将编译产物复制到 artifacts/MacdRsiCrossBot.algo
printf '%s' 'YOUR_CTID_PASSWORD' > secrets/ctrader-cli.pwd
chmod 700 secrets
chmod 600 .env secrets/ctrader-cli.pwd
docker compose pull
docker compose up -d
```

## 4. 运维查看日志与停止

```bash
cd /home/quant/macd-rsi-cross-bot
docker compose ps
docker compose logs -f --tail=200
docker compose down
```

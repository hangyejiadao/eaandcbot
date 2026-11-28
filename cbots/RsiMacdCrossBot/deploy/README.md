# Ubuntu 服务器部署说明（全局 GitHub Actions 变量版）

本目录使用 Spotware 官方无头 Linux 镜像 `ghcr.io/spotware/ctrader-console:5.9.11` 运行编译产物 `RsiMacdCrossBot.algo`，不需要图形界面或 cTrader Desktop。

## 1. 目标服务器与目录隔离

- **服务器地址**：通过仓库级全局 GitHub Actions 变量 `CTRADER_DEPLOY_HOST` 配置（例如 `49.51.199.210`）
- **SSH 用户**：通过可选全局变量 `CTRADER_DEPLOY_USER` 配置（未设置时默认 `ubuntu`）
- **部署目录**：`/home/quant/rsi-macd-cross-bot`
- **Compose 项目名**：`rsi-macd-cross-bot`（与 `/home/quant` 下的 `SupportResistancePendingBot` 完全隔离，互不影响）

最终服务器目录结构：

```text
/home/quant/rsi-macd-cross-bot/
  docker-compose.yml
  .env
  artifacts/RsiMacdCrossBot.algo
  secrets/ctrader-cli.pwd
  ctrader-data/
```

## 2. 推荐方式：GitHub Actions 一键构建与部署

工作流文件：`.github/workflows/rsi-macd-cross-ctrader.yml`

### 2.1 在 GitHub 配置全局 Repository Variables（非敏感）

打开仓库 **Settings → Secrets and variables → Actions → Variables → Repository variables**，添加：

| Variable 名称 | 示例值 | 是否必填 | 说明 |
| --- | --- | --- | --- |
| `CTRADER_DEPLOY_HOST` | `49.51.199.210` | 必填 | cTrader Docker 部署服务器 IP（供 `rsi-macd-cross-ctrader.yml` 与 `support-resistance-ctrader.yml` 共享） |
| `CTRADER_DEPLOY_USER` | `ubuntu` | 可选 | SSH 登录用户名，不配时默认 `ubuntu` |

### 2.2 在 GitHub 配置 Repository Secrets（敏感凭据）

打开仓库 **Settings → Secrets and variables → Actions → Secrets → Repository secrets**（若已配置在 `production` Environment secrets 中也可自动读取）：

| Secret 名称 | 说明 |
| --- | --- |
| `SR_DEPLOY_SSH_KEY` | 服务器 SSH 私钥完整内容 |
| `SR_DEPLOY_KNOWN_HOSTS` | 目标服务器 SSH `known_hosts` 记录 |
| `CTRADER_CTID` | cTrader ID（登录 cTrader 的邮箱地址或 cTID 用户名，非交易账户号） |
| `CTRADER_ACCOUNT` | 该 cTID 名下要运行 cBot 的数字交易账户号 |
| `CTRADER_PASSWORD` | 该 cTrader ID（cTID）的登录密码 |

### 2.3 触发方式

- **推送 `master` / `develop`**：自动编译、运行 12 项单测并用 `ctrader-console metadata` 校验 `.algo`，**不自动部署**。
- **手动触发 `workflow_dispatch`**：
  - 勾选 `deploy = true` 即可自动打包并部署到 `${CTRADER_DEPLOY_USER}@${CTRADER_DEPLOY_HOST}:/home/quant/rsi-macd-cross-bot`。
  - 支持在触发界面直接配置 `enable_trading`、`symbol`、`period`、`use_custom_macd_tf`、`macd_timeframe`、`lot_size`、`max_spread_pips`、`use_trailing_stop`、`bot_label`。

## 3. 手动部署方式（不经过 Actions）

### 3.1 构建 `.algo` 产物

在项目根目录 `cbots/RsiMacdCrossBot/` 下任选一种方式：

```bash
# 方式 A：Docker 构建（推荐）
docker compose run --rm artifact-builder

# 方式 B：本机 .NET SDK 构建
dotnet build RsiMacdCrossBot/RsiMacdCrossBot.csproj -c Release -p:AlgoPublish=false
```

将 `RsiMacdCrossBot.algo` 上传到服务器 `/home/quant/rsi-macd-cross-bot/artifacts/RsiMacdCrossBot.algo`，同时上传本目录 `docker-compose.yml` 与 `.env.example`。

### 3.2 在目标服务器初始化并启动

```bash
mkdir -p /home/quant/rsi-macd-cross-bot/{artifacts,secrets,ctrader-data}
cd /home/quant/rsi-macd-cross-bot
cp .env.example .env
# 编辑 .env 填入 CTRADER_CTID、CTRADER_ACCOUNT、CTRADER_SYMBOL、CTRADER_PERIOD 等
printf '%s' 'YOUR_CTID_PASSWORD' > secrets/ctrader-cli.pwd
chmod 700 secrets
chmod 600 .env secrets/ctrader-cli.pwd

docker compose pull
docker compose up -d
```

## 4. 运维查看日志与停止

```bash
cd /home/quant/rsi-macd-cross-bot
docker compose ps
docker compose logs -f --tail=200
```

停止并移除容器（不会影响 `/home/quant` 下的其他 cBot）：

```bash
cd /home/quant/rsi-macd-cross-bot
docker compose down
```

## 5. 安全边界

- 容器不开放任何监听端口。
- 镜像固定 `ghcr.io/spotware/ctrader-console:5.9.11`，不使用 `latest`。
- `.algo` 文件以只读方式挂载；密码仅通过 `secrets/ctrader-cli.pwd`（权限 `600`）挂载。
- 默认 `CTRADER_ENABLE_TRADING=false`，建议先在模拟账户观察日志确认信号后再改为 `true`。

# Docker 与 cTrader CLI 部署

## 1. 官方镜像

使用 Spotware 官方无 GUI Linux 镜像：

```text
ghcr.io/spotware/ctrader-console:5.9.11
```

该镜像内置 cTrader CLI、.NET SDK 和 Python，支持 `linux/amd64`、`linux/arm64`，不需要 cTrader Desktop 或图形界面。

## 2. 部署目标

- Host：`38.247.136.245`
- User：`administrator`
- 目录：`/home/quant`
- Compose 文件：`deploy/docker-compose.yml`

最终服务器目录：

```text
/home/quant/
  docker-compose.yml
  .env
  artifacts/SupportResistancePendingBot.algo
  secrets/ctrader-cli.pwd
  ctrader-data/
```

## 3. Compose 行为

`deploy/docker-compose.yml` 执行：

```text
ctrader-cli run /mnt/ctrader/algos/SupportResistancePendingBot.algo
  --environment-variables --exit-on-stop
```

cTrader CLI 从环境变量读取：

- `CTID`
- `PWD_FILE`
- `ACCOUNT`
- `SYMBOL`
- `PERIOD`
- cBot 参数 `EnableTrading`
- cBot 参数 `CommissionPerLot`
- cBot 参数 `UsePatternNecklineConfirmation`

容器没有 `ports` 配置，不监听任何端口。

## 4. 密码和配置文件

`.env` 由 GitHub Actions 在部署 job 中生成：

```text
CTRADER_CTID=...
CTRADER_ACCOUNT=...
CTRADER_SYMBOL=EURUSD
CTRADER_PERIOD=h1
CTRADER_ENABLE_TRADING=false
CTRADER_COMMISSION_PER_LOT=7
CTRADER_USE_PATTERN_FILTER=false
```

密码写入：

```text
/home/quant/secrets/ctrader-cli.pwd
```

权限为 `600`，并通过 Compose secret 只读挂载。

## 5. GitHub Actions

工作流：

```text
.github/workflows/support-resistance-ctrader.yml
```

触发方式：

- 推送 `develop` 或 `master`：构建与测试，不部署
- 手动 `workflow_dispatch`：
  - `deploy=false`：只构建
  - `deploy=true`：部署到服务器

手动部署可设置：

- `enable_trading`
- `symbol`
- `period`
- `commission_per_lot`
- `use_pattern_filter`

## 6. GitHub Repository Variables

在仓库 **Settings → Secrets and variables → Actions → Variables** 中配置（仅限私有仓库，工作流运行时自动对密码做 `::add-mask::` 脱敏）：

| Variable | 用途 |
| --- | --- |
| `CTRADER_DEPLOY_HOST` | 部署目标服务器 IP（默认 `38.247.136.245`） |
| `CTRADER_DEPLOY_USER` | SSH 登录用户（默认 `administrator`） |
| `CTRADER_DEPLOY_PORT` | SSH 端口（可选，默认 `22`） |
| `CTRADER_DEPLOY_PASSWORD` | 目标 Ubuntu 服务器 SSH 登录密码 |
| `CTRADER_CTID` | cTrader ID（登录 cTrader 的邮箱或 cTID 用户名） |
| `CTRADER_ACCOUNT` | 该 cTID 名下的数字交易账户号 |
| `CTRADER_PASSWORD` | cTID 登录密码 |

不要把密码或 `.env` 提交到仓库。

## 7. 服务器前置条件

Ubuntu 服务器需要：

```bash
docker --version
docker compose version
```

当前用户必须能访问 Docker daemon。部署目录需要可写：

```bash
mkdir -p /home/quant/artifacts /home/quant/secrets /home/quant/ctrader-data
chmod 700 /home/quant/secrets
```

## 8. 手工验证部署

部署完成后：

```bash
cd /home/quant
docker compose ps
docker compose logs -f --tail=200
```

停止：

```bash
docker compose down
```

## 9. 安全边界

- 不使用 HTTP 服务
- 不暴露端口
- 官方镜像固定版本，不使用 `latest`
- `.algo` 只读挂载
- 密码只通过 secret 文件挂载
- 默认 `EnableTrading=false`
- 首次实盘前必须先在模拟账户验证 symbol、单位、佣金、SL/TP 和账户权限
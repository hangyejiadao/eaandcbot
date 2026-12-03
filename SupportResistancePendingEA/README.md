# 支撑阻力挂单 cBot（cTrader / C#）

本目录包含可编译的 cTrader cBot、纯 C# 核心算法、自动化测试，以及部署到 Ubuntu 服务器的 Docker Compose 与 GitHub Actions 配置。

- [详细开发设计文档](docs/开发设计文档.md)
- [测试验收清单](docs/测试验收清单.md)
- [Docker 与 cTrader CLI 部署](docs/Docker与CTraderCLI部署.md)
- [回测操作手册](docs/回测操作手册.md)
- [运行值守与故障处理](docs/运行值守与故障处理.md)
- [参数调优速查](docs/参数调优速查.md)
- [变更记录](CHANGELOG.md)

硬性规则：**一次一单、每单随挂单提交有效止损、不加仓**。挂单、发送中、撤单中、持仓或平仓中都占唯一名额；上一单完全结束后，最早下一根进场 K 线才评估下一笔。

## 已实现

- H1 已收盘摆动点识别、支撑阻力聚类、评分、触碰、失效、过期与消耗
- W 底支撑、M 顶阻力及颈线突破持久确认
- M15 回踩 Buy Limit / Sell Limit，随单绝对 SL/TP 和服务器到期时间
- 最近对侧区域止盈、净收益风险比、动态金额估值与风险预算 units
- 唯一交易名额、持仓 SL 核对、日损失锁定、连亏暂停
- 使用 Spotware 官方无 GUI Linux 镜像运行 cTrader CLI
- 无端口监听；密码通过 Docker secret 文件只读挂载

## 官方运行镜像

```text
ghcr.io/spotware/ctrader-console:5.9.11
```

官方镜像支持 `linux/amd64` 和 `linux/arm64`，内置 cTrader CLI、.NET SDK 和 Python；不需要 cTrader Desktop、GUI 或 X Server。

## GitHub Actions 部署

工作流：

```text
.github/workflows/support-resistance-ctrader.yml
```

- push / pull request：只构建、测试并验证 `.algo`
- 手动 `workflow_dispatch` 且勾选 `deploy=true`：部署到
  `administrator@38.247.136.245:/home/quant`

服务器最终目录：

```text
/home/quant/
  docker-compose.yml
  .env
  artifacts/SupportResistancePendingBot.algo
  secrets/ctrader-cli.pwd
  ctrader-data/
```

GitHub 仓库需要配置以下 Repository Variables：

- `CTRADER_DEPLOY_HOST`：部署目标服务器 IP（默认 `38.247.136.245`）
- `CTRADER_DEPLOY_USER`：SSH 用户名（默认 `administrator`）
- `CTRADER_DEPLOY_PASSWORD`：目标 Ubuntu 服务器 SSH 登录密码
- `CTRADER_CTID`
- `CTRADER_ACCOUNT`
- `CTRADER_PASSWORD`

部署命令由工作流执行：

```bash
cd /home/quant
docker compose pull
docker compose up -d --remove-orphans
```

查看日志：

```bash
docker compose logs -f --tail=200
```

默认 `EnableTrading=false`。确认模拟账户、成本、symbol 和参数后再在手动部署时启用交易。

## 本地验证

```powershell
dotnet build SupportResistancePendingEA.sln -c Release -p:AlgoPublish=false
dotnet test tests/SupportResistance.Core.Tests/SupportResistance.Core.Tests.csproj -c Release
docker run --rm -v "$PWD/artifacts:/mnt/ctrader/algos:ro" `
  ghcr.io/spotware/ctrader-console:5.9.11 `
  metadata /mnt/ctrader/algos/SupportResistancePendingBot.algo
```

当前状态：源码、4 项核心测试、`.algo` 构建和官方镜像元数据校验已通过；真实账户和样本外回测仍需部署后验证。

版本 V1.5；日期 2026-10-23。
# Portainer CE（Docker 容器与日志管理平台）

本目录用于在目标 Ubuntu 服务器上通过 Docker Compose 部署官方长期支持版 **Portainer CE LTS**（`portainer/portainer-ce:lts`），方便在浏览器中统一查看所有 cBot 容器实时日志、检索关键词、启停或重启容器。

## 1. 服务器目录与隔离

- **部署目录**：`/home/quant/portainer`
- **Compose 项目名**：`portainer`（与 `/home/quant` 和 `/home/quant/rsi-macd-cross-bot` 互相独立，不会影响运行中的交易容器）
- **监听端口**：仅开放 HTTPS `9443`（可通过仓库变量 `PORTAINER_PORT` 自定义；不暴露明文 HTTP `9000` 和未使用的 `8000`）
- **持久化数据**：`/home/quant/portainer/data`

## 2. GitHub Actions 自动部署

工作流文件：`.github/workflows/deploy-portainer.yml`

复用你已配置好的仓库变量与密钥，无需新增任何 Secret：

- **Repository variables**：
  - `CTRADER_DEPLOY_HOST`（必填，目标服务器 IP）
  - `CTRADER_DEPLOY_USER`（可选，默认 `ubuntu`）
  - `PORTAINER_PORT`（可选，默认 `9443`）
- **Repository / Environment Secrets**：
  - `SR_DEPLOY_SSH_KEY`
  - `SR_DEPLOY_KNOWN_HOSTS`

触发方式：

- **推送 `master`**（修改 `deploy/portainer/**` 或工作流文件）：校验 Compose 配置后自动部署到 `/home/quant/portainer`。
- **手动触发 `workflow_dispatch`**：
  - `action = deploy`：更新并启动 Portainer。
  - `action = restart`：重启 Portainer（若首次启动超过 5 分钟未设置管理员密码导致安全锁定，可直接点 `restart` 重新解锁 5 分钟设置窗口）。

## 3. 首次访问与查看 cBot 日志

1. **放行云服务器安全组**：在云控制台（如腾讯云/阿里云安全组）放行 TCP `9443` 入站端口（建议仅放行你常用办公/家庭 IP，更安全）。
2. **浏览器打开**：
   ```text
   https://<服务器IP>:9443
   ```
   首次访问会提示自签名 HTTPS 证书告警，点击“高级 → 继续前往”即可。
3. **5 分钟内创建管理员账号**：设置强密码（至少 12 位）。如果超时被锁定，到 GitHub Actions 手动运行 `Deploy Portainer CE` 并选 `restart` 即可重新打开 5 分钟初始化窗口。
4. **查看容器日志**：登录后进入 **Environments → local → Containers**，点击对应 cBot 容器右侧的 **Logs** 图标，即可开启 **Auto-refresh logs** 实时滚动看日志、搜索关键词或下载日志文件。

## 4. 安全建议

- 尽量在云安全组中限制 `9443` 端口仅允许你的 IP 访问；或仅绑定 `127.0.0.1:9443` 并配合 SSH 隧道访问。
- 管理员密码请使用高强度随机密码（至少 12 位，含大小写字母、数字与符号），勿在仓库或聊天中明文保存。

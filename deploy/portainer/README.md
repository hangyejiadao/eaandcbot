# Portainer CE（Docker 容器与日志管理平台）

本目录用于在 Ubuntu 服务器 `38.247.136.245` 上通过 Docker Compose 部署官方长期支持版 **Portainer CE LTS**（`portainer/portainer-ce:lts`），并通过宿主机 Nginx + Let's Encrypt HTTPS 以 `https://docker.hangyejiadao.vip` 对外提供安全访问。

## 1. 架构与隔离

- **部署目录**：`/home/quant/portainer`
- **Compose 项目名**：`portainer`（与 `/home/quant` 和 `/home/quant/macd-rsi-cross-bot` 互相独立，不会影响运行中的交易容器）
- **本地监听**：仅绑定 `127.0.0.1:19000 -> 9000`（不直接对外暴露任何管理端口）
- **外部访问**：Nginx `/etc/nginx/conf.d/docker-hangyejiadao.conf` 提供 `https://docker.hangyejiadao.vip` 反向代理与 WebSocket 升级（用于实时滚动日志和终端）
- **持久化数据**：`/home/quant/portainer/data`

## 2. GitHub Actions 自动部署

工作流文件：`.github/workflows/deploy-portainer.yml`

复用仓库级 **Repository variables**，无需额外配置 Secret：

- `CTRADER_DEPLOY_HOST`（可选，默认 `38.247.136.245`，目标服务器 IP）
- `CTRADER_DEPLOY_USER`（可选，默认 `administrator`）
- `CTRADER_DEPLOY_PORT`（可选，默认 `22`）
- `CTRADER_DEPLOY_PASSWORD`（必填，Ubuntu SSH 登录密码，运行时日志自动脱敏）
- `PORTAINER_PORT`（可选，默认 `19000`，仅绑定 `127.0.0.1`）

触发方式：

- **推送 `master`**（修改 `deploy/portainer/**` 或工作流文件）：自动更新并启动 `/home/quant/portainer`。
- **手动触发 `workflow_dispatch`**：
  - `action = deploy`：更新并启动 Portainer。
  - `action = restart`：重启 Portainer（若首次启动超过 5 分钟未设置管理员密码导致安全锁定，可直接点 `restart` 重新解锁 5 分钟设置窗口）。

## 3. 首次访问与查看 cBot 日志

1. 浏览器打开 `https://docker.hangyejiadao.vip`（无需端口号，自动受 Let's Encrypt HTTPS 保护）。
2. **5 分钟内创建管理员账号**：设置强密码（至少 12 位）。如果超时被锁定，到 GitHub Actions 手动运行 `Deploy Portainer CE` 并选 `restart` 即可重新打开 5 分钟初始化窗口。
3. **查看容器日志**：登录后进入 **Environments → local → Containers**，点击对应 cBot 容器右侧的 **Logs** 图标，开启 **Auto-refresh logs** 即可实时滚动查看、搜索关键词或下载日志。

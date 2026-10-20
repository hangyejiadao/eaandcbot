# OpenOrders 自动部署

GitHub Actions 会在 `develop` 或 `main` 分支变更 `Other/OpenOrders` 后执行：

1. 还原并测试 .NET 项目。
2. 生成 `win-x64` 自包含发布包。
3. 通过 OpenSSH/SCP 上传到 `47.93.32.219`。
4. 在服务器上停止旧服务、保留 `App_Data` 和日志，并用 NSSM 注册/启动 `OpenOrders` 服务。

服务器要求：

- Windows Server；
- 已安装并启用 OpenSSH Server，SSH 端口默认是 `22`；
- 服务器已启用 Windows OpenSSH Server，并允许执行 `powershell.exe`；
- `SERVER_USERNAME` 对应的 SSH 用户有管理员权限，能够创建 Windows 服务；
- 防火墙放行 TCP `22` 和应用 TCP `35697`；
- 不需要预装 .NET Runtime，因为发布包是 self-contained。

GitHub 仓库需要配置以下 Actions Secrets 和 Variables：

路径：仓库 `Settings` → `Secrets and variables` → `Actions`。

- Secrets 页面新建 `SERVER_USERNAME`：服务器 SSH 用户名；
- Secrets 页面新建 `SERVER_PASSWORD`：服务器 SSH 密码。不要写入 YAML 或仓库文件；
- Variables 页面新建 `APPSETTINGS_PRODUCTION_JSON`：服务器使用的完整 `appsettings.Production.json` 内容。工作流会通过 `${{ vars.APPSETTINGS_PRODUCTION_JSON }}` 注入到 `env.APPSETTINGS_PRODUCTION_JSON`。

`APPSETTINGS_PRODUCTION_JSON` 示例见同目录的 `appsettings.Production.example.json`。真实 GitHub Token、服务器密码和私钥都不能提交到仓库。

首次部署前，在服务器上确认：

- `sshd` 服务正在运行；
- SSH 用户可以执行 PowerShell；
- 运行服务安装需要管理员权限；
- `http://47.93.32.219:35697` 能通过防火墙访问。

部署脚本位置：

- `Other/OpenOrders/deploy/install-service.ps1`

服务信息：

- 服务名：`OpenOrders`
- 安装目录：`C:\Apps\OpenOrders`
- 日志目录：`C:\Apps\OpenOrders\logs`
- 数据目录：`C:\Apps\OpenOrders\App_Data`

如果服务器 SSH 禁止密码登录，把工作流里的 `password` 改为 `key`，并使用 `SERVER_SSH_KEY` Secret。

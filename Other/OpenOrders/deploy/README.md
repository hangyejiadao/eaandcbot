# OpenOrders 自动部署

GitHub Actions 会在 `master` 分支变更 `Other/OpenOrders` 后执行：

1. 还原并发布 Web 与 API 两个 `win-x64` 自包含程序。
2. 通过 OpenSSH/SCP 上传统一部署包。
3. 在服务器上停止旧服务，保留 `App_Data` 和日志。
4. 注册并启动 `OpenOrders.Api` 和 `OpenOrders` 两个 NSSM 服务。

服务器要求：

- Windows Server；
- 已安装并启用 OpenSSH Server；
- SSH 用户具有管理员权限，能够创建 Windows 服务；
- 防火墙放行 TCP `22`、Web `35697` 和 API `35698`；
- 不需要预装 .NET Runtime，因为发布包是 self-contained。

GitHub 仓库需要配置以下 Actions Secrets 和 Variables：

路径：仓库 `Settings` → `Secrets and variables` → `Actions`。

- Secrets 页面新建 `SERVER_USERNAME`：服务器 SSH 用户名；
- Secrets 页面新建 `SERVER_PASSWORD`：服务器 SSH 密码。不要写入 YAML 或仓库文件；
- Variables 页面新建 `APPSETTINGS_PRODUCTION_JSON`：Web 与 API 共用的完整 Production JSON。工作流会通过 `${{ vars.APPSETTINGS_PRODUCTION_JSON }}` 注入到 `env.APPSETTINGS_PRODUCTION_JSON`，并写入两个发布项目。

`APPSETTINGS_PRODUCTION_JSON` 示例见同目录的 `appsettings.Production.example.json`。必须至少包含：

```json
{
  "OpenOrders": {
    "DataDirectory": "C:\\Apps\\OpenOrders\\App_Data",
    "LogDirectory": "C:\\Apps\\OpenOrders\\logs"
  },
  "OpenOrdersApi": {
    "BaseUrl": "http://127.0.0.1:35698/"
  },
  "Authentication": {
    "UserName": "admin",
    "Password": "replace-with-strong-password"
  }
}
```

真实 GitHub Token、管理员密码、服务器密码和私钥都不能提交到仓库。Actions Variables 不加密；如果完整 JSON 含敏感令牌，建议仍改用 Actions Secret，并同步调整工作流引用。

服务信息：

- API 服务：`OpenOrders.Api`，监听 `35698`，Swagger 路径 `/swagger`；
- Web 服务：`OpenOrders`，监听 `35697`；
- 安装目录：`C:\Apps\OpenOrders`；
- Web 目录：`C:\Apps\OpenOrders\Web`；
- API 目录：`C:\Apps\OpenOrders\Api`；
- 数据目录：`C:\Apps\OpenOrders\App_Data`；
- 日志目录：`C:\Apps\OpenOrders\logs`。

部署脚本：

- `Other/OpenOrders/deploy/install-service.ps1`

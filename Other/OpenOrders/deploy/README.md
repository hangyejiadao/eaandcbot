# OpenOrders 部署

统一宿主项目为 `OpenOrders/OpenOrders.csproj`，发布包包含 `web` 目录。
服务监听 `35697`，健康检查为 `/api/system/health`，Swagger 为 `/swagger`。

GitHub Actions 仅部署 `master`。允许直接在 `master` 修改代码，并在完成必要验证和差异检查后提交；也可按需使用其他分支后合并到 `master`。

## GitHub Secrets

- `SERVER_USERNAME`：Windows SSH 用户名。
- `SERVER_PASSWORD`：Windows SSH 密码。
- `APPSETTINGS_PRODUCTION_JSON`：完整生产配置，参考 `appsettings.Production.example.json`。

发版成功通知使用以下 GitHub Actions Variables：

- `RELEASE_EMAIL_TO`：通知收件人和 SMTP 登录账号。
- `RELEASE_EMAIL_AUTH_CODE`：发件邮箱的 SMTP 授权码，不能使用网页登录密码。
- `RELEASE_SMTP_SERVER`：SMTP 服务器，例如 `smtp.qq.com`。
- `RELEASE_SMTP_PORT`：SMTP 端口，例如 `465`。
- `RELEASE_SMTP_USE_SSL`：是否使用隐式 SSL，QQ 邮箱填写 `true`。

Actions Variable 为明文配置，仓库内有 Actions 读取权限的成员可以看到这些值。

生产配置包含图床令牌等凭据，必须放在 Secret，不能放在 Actions Variable。管理员初始账户由程序内硬编码凭据在用户表为空时创建，不再写入生产配置。
配置使用标准英文双引号。工作流会先校验 JSON，校验失败不会连接服务器执行安装。
历史日志若已暴露密码或令牌，应更换相关凭据并清理日志；迁移到 Secret 不会清除历史内容。

## 安装与检查

`install-service.ps1` 在停止现有服务前再次校验包内配置，然后更新统一服务，保留 `App_Data` 和 `logs`。
发布包禁止包含 `App_Data` 或任何数据库文件（`*.db`、`*.db-wal`、`*.db-shm`、`*.sqlite`），工作流和安装脚本都会在停止服务前拒绝这类包，服务器上的 `App_Data\OpenOrders.db` 不随发版替换。
旧版独立 API 服务会被移除。服务进入 `Running` 后，还必须连续三次通过 HTTP 健康检查，发布才算成功。
默认启动检查超时为 90 秒，可通过 `StartupTimeoutSeconds` 调整。

启动失败时，在服务器查看 `C:\Apps\OpenOrders\logs` 内的 `OpenOrders-err.log`、`OpenOrders-out.log` 和 `web-log-*.txt`。
脚本不会把原始应用日志上传到 Actions，避免泄露配置或交易数据。
当前安装流程不会自动回滚数据库或发布文件。

部署检查使用 PowerShell 7：

```powershell
pwsh -File ./Other/OpenOrders/deploy/tests/Test-Deployment.ps1
```

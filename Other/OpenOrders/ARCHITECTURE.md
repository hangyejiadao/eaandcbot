# OpenOrders 分层与前后端分离

## 项目结构

- `OpenOrders.Domain`：领域实体、分页值对象和仓储契约，不依赖 EF Core、ASP.NET Core 或外部服务。
- `OpenOrders.Application`：应用层 DTO、只读用例和仓储抽象的使用方式，不包含数据库实现。
- `OpenOrders.Infrastructure`：EF Core、SQLite 迁移、MCP、BotSharp、微信、EA、邮件、截图上传和后台任务实现。
- `OpenOrders.Api`：独立 Web API、Swagger、认证、后台任务宿主和所有业务接口。
- `OpenOrders`：纯 Razor Pages 前端，只保留页面状态、展示格式化和 Cookie 登录；业务操作统一通过 `OpenOrdersApiClient` 调用 API。
- `OpenOrders.Tests`：覆盖领域隔离、应用查询、API 控制器、基础设施服务和安全边界。

## 运行方式

先启动 API：

```powershell
dotnet run --project .\OpenOrders.Api\OpenOrders.Api.csproj
```

再启动 Web：

```powershell
dotnet run --project .\OpenOrders\OpenOrders.csproj
```

默认地址：

- Web：`http://localhost:35697`
- Swagger：`http://localhost:35698/swagger`
- API 健康检查：`http://localhost:35698/api/system/health`

开发环境 API 登录配置位于 `OpenOrders.Api/appsettings.Development.json`。生产环境必须通过 `APPSETTINGS_PRODUCTION_JSON` 提供 `Authentication:UserName` 和 `Authentication:Password`，不能使用示例密码。

## 请求边界

浏览器只访问 Web。Web 的 `cshtml.cs` 不注入 `OpenOrdersDbContext`、EF Core、NetMQ、BotSharp、微信或调度服务，而是通过 `OpenOrdersApiClient` 转发请求。服务端调用会转发当前 Cookie，API 校验同一密钥环中的认证 Cookie。

API 与 Web 默认使用相邻目录的 `../App_Data` 作为共享密钥环和 SQLite 数据目录；生产部署会显式注入 `OpenOrders__DataDirectory=C:\Apps\OpenOrders\App_Data` 和 `OpenOrders__LogDirectory=C:\Apps\OpenOrders\logs`。
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 MT5 账号档案的保存校验、经 MCP login 工具切换终端账号（参数按工具声明组装、密码错不落标记、切换后确认生效）、当前账号钉住解析与下单对账闸门；MCP 全程走带状态的假终端，不接触真实账户。</summary>
public sealed class Mt5AccountServiceTests
{
    /// <summary>保存合法档案：名称被去空白，登录号与服务器原样落库。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task SaveProfile_ValidData_NormalizesFields()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        (Mt5AccountService service, _) = CreateService(db, new FakeTerminalMcpHandler());
        AiConfiguration configuration = await db.AiConfigurations.FirstAsync();

        Mt5AccountProfile profile = await service.SaveProfileAsync(
            null,
            " 甲账号 ",
            configuration.Id,
            "111111",
            "ServerA",
            "admin",
            CancellationToken.None);

        Assert.Equal("甲账号", profile.Name);
        Assert.Equal("111111", profile.Login);
        Assert.Equal("ServerA", profile.Server);
    }

    /// <summary>登录号为空或含非数字字符会被拒绝。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task SaveProfile_InvalidLogin_Rejected()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        (Mt5AccountService service, _) = CreateService(db, new FakeTerminalMcpHandler());
        AiConfiguration configuration = await db.AiConfigurations.FirstAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveProfileAsync(
            null, "甲账号", configuration.Id, "", "ServerA", "admin", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveProfileAsync(
            null, "甲账号", configuration.Id, "111abc", "ServerA", "admin", CancellationToken.None));
    }

    /// <summary>服务器名为空、或绑定不存在的 MCP 配置会被拒绝。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task SaveProfile_EmptyServerOrUnknownConfiguration_Rejected()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        (Mt5AccountService service, _) = CreateService(db, new FakeTerminalMcpHandler());
        AiConfiguration configuration = await db.AiConfigurations.FirstAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveProfileAsync(
            null, "甲账号", configuration.Id, "111111", " ", "admin", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveProfileAsync(
            null, "甲账号", 9999, "111111", "ServerA", "admin", CancellationToken.None));
    }

    /// <summary>切换：login 工具按其声明收到整数登录号、密码与服务器；目标档案成为唯一当前档案；终端确认生效，对账一致；EA 未连入时结论里带加载提示。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task Switch_CallsLoginAndActivatesTarget()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        var handler = new FakeTerminalMcpHandler();
        (Mt5AccountService service, _) = CreateService(db, handler);
        (Mt5AccountProfile first, Mt5AccountProfile second) = await CreateTwoProfilesAsync(service, db);

        Mt5AccountStatus status = await service.SwitchAsync(second.Id, "pass-b", "admin", CancellationToken.None);

        (string loginRaw, string password, string server) = Assert.Single(handler.LoginCalls);
        Assert.Equal("222222", loginRaw);
        Assert.Equal("pass-b", password);
        Assert.Equal("ServerB", server);
        List<Mt5AccountProfile> profiles = await db.Mt5AccountProfiles.AsNoTracking().ToListAsync();
        Assert.False(profiles.Single(item => item.Id == first.Id).IsActive);
        Assert.True(profiles.Single(item => item.Id == second.Id).IsActive);
        Assert.True(status.Consistent);
        Assert.NotNull(status.McpAccount);
        Assert.Equal("222222", status.McpAccount.Login);
        Assert.Contains("EA 尚未重新连入", status.Message);
        Assert.Null(await service.CheckEaTradingBlockAsync(CancellationToken.None));
    }

    /// <summary>密码错误：login 工具返回失败，切换抛错且当前档案保持不变（先切到甲成功，再用错密码切乙失败，当前仍是甲）。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task Switch_WrongPassword_KeepsPreviousActive()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        var handler = new FakeTerminalMcpHandler();
        (Mt5AccountService service, _) = CreateService(db, handler);
        (Mt5AccountProfile first, Mt5AccountProfile second) = await CreateTwoProfilesAsync(service, db);
        await service.SwitchAsync(first.Id, "pass-a", "admin", CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SwitchAsync(
            second.Id, "wrong-pass", "admin", CancellationToken.None));

        Mt5AccountProfile? active = await service.GetActiveProfileAsync(CancellationToken.None);
        Assert.NotNull(active);
        Assert.Equal(first.Id, active.Id);
    }

    /// <summary>MCP 没有 login 工具时切换被明确拒绝，并说明替代办法。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task Switch_NoLoginTool_Rejected()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        var handler = new FakeTerminalMcpHandler { IncludeLoginTool = false };
        (Mt5AccountService service, _) = CreateService(db, handler);
        (Mt5AccountProfile first, _) = await CreateTwoProfilesAsync(service, db);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SwitchAsync(
            first.Id, "pass-a", "admin", CancellationToken.None));
        Assert.Contains("没有提供 login 工具", exception.Message);
    }

    /// <summary>钉住解析：没有当前档案时返回空（调用方走旧方式）；切换后返回档案绑定的那条配置，而不是编号最小的那条。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task ResolvePinnedMcp_FollowsActiveProfile()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        var handler = new FakeTerminalMcpHandler();
        (Mt5AccountService service, _) = CreateService(db, handler);
        IDataProtectionProvider protection = DataProtectionProvider.Create("OpenOrders.Tests");
        (_, Mt5AccountProfile second) = await CreateTwoProfilesAsync(service, db);
        AiConfiguration configurationB = await db.AiConfigurations.FirstAsync(item => item.Name == "mt5-b");

        var before = await Mt5AccountService.ResolvePinnedMcpAsync(db, protection, "admin", CancellationToken.None);
        Assert.Null(before);

        await service.SwitchAsync(second.Id, "pass-b", "admin", CancellationToken.None);

        var after = await Mt5AccountService.ResolvePinnedMcpAsync(db, protection, "admin", CancellationToken.None);
        Assert.NotNull(after);
        Assert.Equal(configurationB.Id, after.Value.Configuration.Id);
        Assert.Equal("token-b", after.Value.Token);
    }

    /// <summary>终端被手动换号后：对账发现实时登录号与当前档案不一致，下单闸门给出拦截原因。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task Status_TerminalMovedManually_BlocksTrading()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        var handler = new FakeTerminalMcpHandler();
        (Mt5AccountService service, _) = CreateService(db, handler);
        (Mt5AccountProfile first, _) = await CreateTwoProfilesAsync(service, db);
        await service.SwitchAsync(first.Id, "pass-a", "admin", CancellationToken.None);

        handler.CurrentLogin = "333333";

        Mt5AccountStatus status = await service.GetStatusAsync(CancellationToken.None);
        Assert.False(status.Consistent);
        Assert.Contains("333333", status.Message);
        string? blockReason = await service.CheckEaTradingBlockAsync(CancellationToken.None);
        Assert.NotNull(blockReason);
        Assert.Contains("已拦截", blockReason);
    }

    /// <summary>当前生效的档案不能删除，必须先切换走。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task DeleteProfile_ActiveProfile_Rejected()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        var handler = new FakeTerminalMcpHandler();
        (Mt5AccountService service, _) = CreateService(db, handler);
        (Mt5AccountProfile first, _) = await CreateTwoProfilesAsync(service, db);
        await service.SwitchAsync(first.Id, "pass-a", "admin", CancellationToken.None);

        await Assert.ThrowsAsync<ArgumentException>(() => service.DeleteProfileAsync(
            first.Id,
            "admin",
            CancellationToken.None));
    }

    /// <summary>EA 下单闸门：终端实际账号与档案不一致时拦截下单类请求，只读查询不被闸门拦截（会因 EA 未连接按原有行为失败，但原因不是对账）。</summary>
    /// <returns>异步任务。</returns>
    [Fact]
    public async Task EaOrderClient_GateBlocksMutatingOnly()
    {
        using OpenOrdersDbContext db = await CreateDatabaseAsync();
        var handler = new FakeTerminalMcpHandler();
        (Mt5AccountService service, EaWebSocketClientService eaClient) = CreateService(db, handler);
        (Mt5AccountProfile first, _) = await CreateTwoProfilesAsync(service, db);
        await service.SwitchAsync(first.Id, "pass-a", "admin", CancellationToken.None);
        handler.CurrentLogin = "333333";
        var orderClient = new EaOrderClient(
            eaClient,
            NullLogger<EaOrderClient>.Instance,
            service);

        InvalidOperationException blocked = await Assert.ThrowsAsync<InvalidOperationException>(
            () => orderClient.SendAsync("/api/Buy?Symbol=XAUUSD&Lot=0.01&Sl=3900", CancellationToken.None));
        Assert.Contains("已拦截", blocked.Message);

        InvalidOperationException notConnected = await Assert.ThrowsAsync<InvalidOperationException>(
            () => orderClient.SendAsync("/api/GetIndicatorData?Symbol=XAUUSD", CancellationToken.None));
        Assert.DoesNotContain("已拦截", notConnected.Message);
    }

    /// <summary>创建带两条已启用 MCP 配置（同属 admin、都指向同一个假终端）的内存数据库。</summary>
    /// <returns>已初始化的数据库上下文。</returns>
    private static async Task<OpenOrdersDbContext> CreateDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
            .UseSqlite("Data Source=:memory:").Options;
        var db = new OpenOrdersDbContext(options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        db.AiConfigurations.Add(new AiConfiguration
        {
            UserName = "admin",
            Kind = "mcp",
            Type = "http",
            Name = "mt5-a",
            Url = "http://127.0.0.1:22346/mcp",
            Secret = "token-a",
            Enabled = true
        });
        db.AiConfigurations.Add(new AiConfiguration
        {
            UserName = "admin",
            Kind = "mcp",
            Type = "http",
            Name = "mt5-b",
            Url = "http://127.0.0.1:22346/mcp",
            Secret = "token-b",
            Enabled = true
        });
        await db.SaveChangesAsync();
        return db;
    }

    /// <summary>组装账号服务（共享同一内存数据库与数据保护器，确认与 EA 等待时限改小以便测试快速完成），并返回它内部共用的 EA 客户端。</summary>
    /// <param name="db">内存数据库。</param>
    /// <param name="handler">带状态的假终端处理器。</param>
    /// <returns>账号服务与 EA WebSocket 客户端。</returns>
    private static (Mt5AccountService Service, EaWebSocketClientService EaClient) CreateService(
        OpenOrdersDbContext db,
        FakeTerminalMcpHandler handler)
    {
        IDataProtectionProvider protection = DataProtectionProvider.Create("OpenOrders.Tests");
        var eaSettings = new EaCommunicationSettingsService(db, NullLogger<EaCommunicationSettingsService>.Instance);
        var mcp = new McpClientService(new TestHttpClientFactory(handler));
        var eaClient = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);
        var superEaConfigs = new SuperEaConfigService(
            db,
            TimeProvider.System,
            eaClient,
            NullLogger<SuperEaConfigService>.Instance);
        var service = new Mt5AccountService(
            db,
            protection,
            eaSettings,
            mcp,
            eaClient,
            superEaConfigs,
            NullLogger<Mt5AccountService>.Instance,
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(1));
        return (service, eaClient);
    }

    /// <summary>用给定服务建两份档案：甲 111111@ServerA 绑第一条配置，乙 222222@ServerB 绑第二条配置。</summary>
    /// <param name="service">账号服务。</param>
    /// <param name="db">内存数据库。</param>
    /// <returns>甲、乙两份档案。</returns>
    private static async Task<(Mt5AccountProfile First, Mt5AccountProfile Second)> CreateTwoProfilesAsync(
        Mt5AccountService service,
        OpenOrdersDbContext db)
    {
        AiConfiguration configurationA = await db.AiConfigurations.FirstAsync(item => item.Name == "mt5-a");
        AiConfiguration configurationB = await db.AiConfigurations.FirstAsync(item => item.Name == "mt5-b");
        Mt5AccountProfile first = await service.SaveProfileAsync(
            null,
            "甲账号",
            configurationA.Id,
            "111111",
            "ServerA",
            "admin",
            CancellationToken.None);
        Mt5AccountProfile second = await service.SaveProfileAsync(
            null,
            "乙账号",
            configurationB.Id,
            "222222",
            "ServerB",
            "admin",
            CancellationToken.None);
        return (first, second);
    }

    /// <summary>把假处理器暴露给 McpClientService 的测试工厂；每次创建新客户端且不释放共享处理器，模拟真实工厂行为。</summary>
    /// <param name="handler">假 MCP 处理器。</param>
    private sealed class TestHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        /// <summary>忽略客户端名称，返回绑定同一假处理器的新客户端。</summary>
        /// <param name="name">客户端名称。</param>
        /// <returns>新测试客户端。</returns>
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    /// <summary>模拟一个 MT5 终端背后的 MCP：带当前登录状态，login 工具按参数换号（密码为 wrong-pass 时返回失败），账号查询返回当前状态。</summary>
    private sealed class FakeTerminalMcpHandler : HttpMessageHandler
    {
        /// <summary>获取或设置假终端当前登录号，测试可直接改它来模拟在终端里手动换号。</summary>
        public string CurrentLogin { get; set; } = "111111";

        /// <summary>获取或设置假终端当前服务器名。</summary>
        public string CurrentServer { get; set; } = "ServerA";

        /// <summary>获取或设置工具列表里是否包含 login 工具。</summary>
        public bool IncludeLoginTool { get; set; } = true;

        /// <summary>获取已经收到的 login 调用参数（登录号原文、密码、服务器），用于核对参数组装。</summary>
        public List<(string LoginRaw, string Password, string Server)> LoginCalls { get; } = [];

        /// <summary>按 JSON-RPC 方法返回初始化、工具发现与工具调用的固定响应。</summary>
        /// <param name="request">MCP 请求。</param>
        /// <param name="cancellationToken">请求取消标记。</param>
        /// <returns>模拟的 MCP 响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var method = document.RootElement.GetProperty("method").GetString()!;
            var id = document.RootElement.TryGetProperty("id", out var idElement) ? idElement.GetInt32() : 0;
            if (method == "notifications/initialized")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("", Encoding.UTF8, "application/json")
                };
            }

            object? result = method switch
            {
                "initialize" => new { protocolVersion = "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "fake-mt5", version = "1" } },
                "tools/list" => new { tools = BuildToolList() },
                "tools/call" => BuildToolResult(document.RootElement),
                _ => null
            };
            var envelope = new { jsonrpc = "2.0", id, result };
            var body = $"event: message\ndata: {JsonSerializer.Serialize(envelope)}\n\n";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "text/event-stream")
            };
        }

        /// <summary>构造工具列表：账号查询与持仓工具恒有，login 工具按开关决定是否出现；login 的参数声明里登录号是整数类型。</summary>
        /// <returns>工具列表。</returns>
        private object[] BuildToolList()
        {
            var tools = new List<object>
            {
                new { name = "get_trading_account_info", description = "Account", inputSchema = new { type = "object" } },
                new { name = "get_trading_open_positions", description = "Positions", inputSchema = new { type = "object" } }
            };
            if (IncludeLoginTool)
            {
                tools.Add(new
                {
                    name = "login",
                    description = "Login",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            login = new { type = "integer" },
                            password = new { type = "string" },
                            server = new { type = "string" }
                        }
                    }
                });
            }

            return tools.ToArray();
        }

        /// <summary>按工具名构造工具调用结果：login 记录参数并按密码决定成败（成功即换号），账号查询返回假终端当前状态。</summary>
        /// <param name="root">JSON-RPC 请求根元素。</param>
        /// <returns>工具结果对象。</returns>
        private object BuildToolResult(JsonElement root)
        {
            var name = root.GetProperty("params").GetProperty("name").GetString()!;
            JsonElement arguments = root.GetProperty("params").GetProperty("arguments");
            string text;
            if (name == "login")
            {
                JsonElement loginElement = arguments.GetProperty("login");
                string loginRaw = loginElement.GetRawText();
                string loginValue = loginElement.ValueKind == JsonValueKind.String
                    ? loginElement.GetString() ?? ""
                    : loginRaw;
                string password = arguments.GetProperty("password").GetString() ?? "";
                string server = arguments.GetProperty("server").GetString() ?? "";
                LoginCalls.Add((loginRaw, password, server));
                if (password == "wrong-pass")
                {
                    text = "{\"success\":false,\"message\":\"Invalid password\"}";
                }
                else
                {
                    CurrentLogin = loginValue;
                    CurrentServer = server;
                    text = "{\"success\":true}";
                }
            }
            else if (name == "get_trading_account_info")
            {
                double balance = CurrentLogin switch
                {
                    "111111" => 1000.00,
                    "222222" => 2000.00,
                    _ => 500.00
                };
                text = JsonSerializer.Serialize(new
                {
                    account = new
                    {
                        server = CurrentServer,
                        login = long.Parse(CurrentLogin),
                        balance,
                        margin = 0.0,
                        margin_free = balance,
                        profit = 0.0,
                        equity = balance,
                        currency = "USD"
                    }
                });
            }
            else
            {
                text = "{\"success\":true}";
            }

            return new
            {
                content = new[] { new { type = "text", text } },
                isError = false
            };
        }
    }
}

using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;
using OpenOrders.Application.RequestLogs;
using OpenOrders.Application.TradeOrders;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Common;
using OpenOrders.Application.Services;
using OpenOrders.Logging;
using Serilog;
using Serilog.AspNetCore;
using TickerQ.DependencyInjection;

namespace OpenOrders;

/// <summary>配置并运行 OpenOrders Web 宿主、后台任务、数据库和统一日志管道。</summary>
public class Program
{
    /// <summary>启动宿主，完整记录致命异常，并在退出前刷新全部日志接收器。</summary>
    /// <param name="args">命令行启动参数。</param>
    /// <returns>API 运行任务。</returns>
    public static async Task Main(string[] args)
    {
        const string outputTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{ExceptionJson}";
        Log.Logger = new LoggerConfiguration()
            .Enrich.With(new ExceptionJsonEnricher())
            .WriteTo.Console(outputTemplate: outputTemplate)
            .CreateLogger();
        try
        {
            await RunAsync(args, outputTemplate);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "OpenOrders 宿主异常退出");
            throw;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    /// <summary>构建并运行应用服务，日志同时写入控制台、滚动文件和通过 EF Core 访问的应用日志数据库。</summary>
    /// <param name="args">命令行启动参数。</param>
    /// <param name="outputTemplate">控制台和文件共用的完整异常输出模板。</param>
    /// <returns>应用停止后完成的运行任务。</returns>
    private static async Task RunAsync(string[] args, string outputTemplate)
    {
        var builder = WebApplication.CreateBuilder(args);
        int sitePort = builder.Configuration.GetValue("OpenOrders:Port", 80);
        builder.WebHost.UseKestrel(options =>
        {
            options.ListenAnyIP(sitePort);
            if (sitePort != 35697)
            {
                // 兼容旧地址：EA 微信推送等既有调用方仍指向 35697，一并监听避免改默认端口后推送失效。
                options.ListenAnyIP(35697);
            }
        });
        string configuredDataDirectory = builder.Configuration["OpenOrders:DataDirectory"] ?? string.Empty;
        string dataDirectory = string.IsNullOrWhiteSpace(configuredDataDirectory)
            ? Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "App_Data"))
            : Path.GetFullPath(configuredDataDirectory, builder.Environment.ContentRootPath);
        Directory.CreateDirectory(dataDirectory);
        string imageUploadDirectory = Path.Combine(dataDirectory, "uploads");
        Directory.CreateDirectory(imageUploadDirectory);
        string dataProtectionKeyDirectory = Path.Combine(dataDirectory, "DataProtection-Keys");
        Directory.CreateDirectory(dataProtectionKeyDirectory);
        string configuredLogDirectory = builder.Configuration["OpenOrders:LogDirectory"] ?? "logs";
        string logDirectory = Path.GetFullPath(configuredLogDirectory, builder.Environment.ContentRootPath);
        Directory.CreateDirectory(logDirectory);
        string databasePath = Path.Combine(dataDirectory, "OpenOrders.db");
        string logDatabasePath = Path.Combine(logDirectory, "serilog-log.db");
        string logConnectionString = $"Data Source={logDatabasePath}";
        var applicationLogOptions = new DbContextOptionsBuilder<ApplicationLogDbContext>()
            .UseSqlite(logConnectionString)
            .AddInterceptors(new ApplicationLogConnectionInterceptor())
            .Options;
        await using (var applicationLogDatabase = new ApplicationLogDbContext(applicationLogOptions))
        {
            await applicationLogDatabase.Database.EnsureCreatedAsync();
        }

        Log.Logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Enrich.With(new ExceptionJsonEnricher())
            .WriteTo.Console(outputTemplate: outputTemplate)
            // 文件日志按天滚动，只保留最近三天，避免日志文件无限增长占满磁盘。
            .WriteTo.File(
                Path.Combine(logDirectory, "web-log-.txt"),
                rollingInterval: RollingInterval.Day,
                retainedFileTimeLimit: TimeSpan.FromDays(3),
                outputTemplate: outputTemplate)
            .WriteTo.Sink(new BatchingApplicationLogSink(applicationLogOptions))
            .CreateLogger();

        builder.Services.AddDbContext<ApplicationLogDbContext>(options => options
            .UseSqlite(logConnectionString)
            .AddInterceptors(new ApplicationLogConnectionInterceptor()));
        builder.Services.AddScoped<SerilogQueryService>();
        builder.Services.AddScoped<LogRetentionService>();
        builder.Services.AddScoped<LogRetentionScheduler>();
        builder.Services.AddScoped<DiskMonitorService>();
        builder.Services.AddScoped<DiskMonitorScheduler>();
        builder.Services.AddRazorPages();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddTransient<HttpRequestLoggingHandler>();
        builder.Services.ConfigureHttpClientDefaults(httpClient =>
            httpClient.AddHttpMessageHandler<HttpRequestLoggingHandler>());
        builder.Services.AddHttpClient<OpenOrdersApiClient>(client =>
        {
            client.BaseAddress = new Uri($"http://127.0.0.1:{sitePort}/");
            client.Timeout = AiTimeouts.Proxy;
        });
        builder.Services.AddScoped<ITradeOrderQueryService, TradeOrderQueryService>();
        builder.Services.AddScoped<IRequestLogQueryService, RequestLogQueryService>();
        builder.Services.AddScoped<UserAccountService>();
        builder.Services.AddScoped<PortForwardService>();
        builder.Services.AddSingleton<PortForwardRuntime>();
        builder.Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<PortForwardRuntime>());
        builder.Services.AddControllers();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyDirectory))
            .SetApplicationName("OpenOrders");
        builder.Services.AddHttpClient("AiChat", client => client.Timeout = AiTimeouts.Client);
        builder.Services.AddHttpClient<GitHubImageUploader>();
        builder.Services.AddHttpClient<GiteeImageUploader>();
        builder.Services.AddSingleton(new LocalImageUploader(imageUploadDirectory));
        builder.Services.AddTransient<IImageUploader>(serviceProvider =>
        {
            IConfiguration imageConfiguration = serviceProvider.GetRequiredService<IConfiguration>();
            string imageProvider = imageConfiguration["ImageBed:Provider"] ?? string.Empty;
            IImageUploader uploader = string.Equals(imageProvider.Trim(), "Gitee", StringComparison.OrdinalIgnoreCase)
                ? serviceProvider.GetRequiredService<GiteeImageUploader>()
                : serviceProvider.GetRequiredService<GitHubImageUploader>();
            if (uploader.IsConfigured)
            {
                return uploader;
            }

            // 图床未配置（令牌或仓库为空）时改存本地数据目录，图片经 /uploads 路径对外提供。
            return serviceProvider.GetRequiredService<LocalImageUploader>();
        });
        builder.Services.AddScoped<TradeOrderScreenshotService>();
        builder.Services.AddHostedService<TradeOrderScreenshotWorker>();
        builder.Services.AddScoped<McpClientService>();
        builder.Services.AddScoped<Mt5TradeManagementService>();
        builder.Services.AddScoped<Mt5SymbolCatalogService>();
        builder.Services.AddScoped<Mt5AccountService>();
        builder.Services.AddScoped<UserSymbolFavoriteService>();
        builder.Services.AddScoped<PriceAlertService>();
        builder.Services.AddHostedService<PriceAlertMonitorService>();
        builder.Services.AddScoped<EaCommunicationSettingsService>();
        builder.Services.AddScoped<ServerInfoService>();
        builder.Services.AddSingleton<EaWebSocketClientService>();
        builder.Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<EaWebSocketClientService>());
        builder.Services.AddScoped<TradingStrategyService>();
        builder.Services.AddScoped<SuperEaConfigService>();
        builder.Services.AddScoped<EaOrderClient>();
        builder.Services.AddScoped<AutoTradeService>();
        builder.Services.AddScoped<AutoTradeEngine>();
        builder.Services.AddHttpClient(LicenseSettingsService.VerifyHttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        }).ConfigureAdditionalHttpMessageHandlers((handlers, _) =>
        {
            // 授权验证请求体里带完整授权码，而默认请求日志处理器会记录请求正文；
            // 专用客户端摘除该处理器，避免授权码落入请求日志。
            for (int index = handlers.Count - 1; index >= 0; index--)
            {
                if (handlers[index] is HttpRequestLoggingHandler)
                {
                    handlers.RemoveAt(index);
                }
            }
        });
        builder.Services.AddScoped<LicenseSettingsService>();
        builder.Services.AddScoped<LicenseAccountCheckService>();
        builder.Services.AddHostedService<LicenseMonitorService>();
        builder.Services.AddScoped(serviceProvider => new AiChatAttachmentService(
            Path.Combine(dataDirectory, "AiChatAttachments"),
            serviceProvider.GetRequiredService<ILogger<AiChatAttachmentService>>()));
        builder.Services.AddScoped(serviceProvider => new SuperEaAnalysisFileService(
            Path.Combine(dataDirectory, "SuperEaAnalysis"),
            serviceProvider.GetRequiredService<ILogger<SuperEaAnalysisFileService>>()));
        builder.Services.AddOpenOrdersBotSharp(Path.Combine(dataDirectory, "BotSharp"));
        builder.Services.AddOpenOrdersInfrastructure(databasePath);
        builder.Services.AddOpenOrdersScheduledTasks();
        builder.Services.MapTicker<LogRetentionJob, LogRetentionRequest>().WithMaxConcurrency(1);
        builder.Services.AddOpenOrdersWeixin();
        builder.Services.AddSerilog();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.ExpireTimeSpan = TimeSpan.FromHours(12);
                options.SlidingExpiration = false;
                options.Events.OnRedirectToLogin = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api"))
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    }
                    else
                    {
                        context.Response.Redirect(context.RedirectUri);
                    }
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();

        WebApplication app = builder.Build();

        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            OpenOrdersDbContext database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
            await database.Database.MigrateAsync(CancellationToken.None);
            UserAccountService userAccounts = scope.ServiceProvider.GetRequiredService<UserAccountService>();
            await userAccounts.EnsureSeedUserAsync(CancellationToken.None);
            AiScheduledTaskService scheduledTasks = scope.ServiceProvider.GetRequiredService<AiScheduledTaskService>();
            await scheduledTasks.RecoverInterruptedAsync(CancellationToken.None);
            LogRetentionScheduler logRetention = scope.ServiceProvider.GetRequiredService<LogRetentionScheduler>();
            await logRetention.InitializeAsync(CancellationToken.None);
            DiskMonitorScheduler diskMonitor = scope.ServiceProvider.GetRequiredService<DiskMonitorScheduler>();
            await diskMonitor.InitializeAsync(CancellationToken.None);
        }

        app.UseTickerQ();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
        app.UseMiddleware<RequestLogMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} -> {StatusCode} ({Elapsed:0.0000} ms)";
            options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
            {
                diagnosticContext.Set("RequestTraceId", httpContext.TraceIdentifier);
            };
        });
        app.UseSwagger();
        app.UseSwaggerUI();
        app.MapGet("/", context =>
        {
            context.Response.Redirect("/Account/Login");
            return Task.CompletedTask;
        });
        app.MapGet("/version", async (OpenOrdersApiClient api, CancellationToken cancellationToken) =>
        {
            ApiResult result = await api.GetRawAsync("api/system/version", cancellationToken);
            return Results.Content(
                result.Content,
                result.ContentType ?? "text/plain; charset=utf-8",
                statusCode: result.StatusCode);
        });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(imageUploadDirectory),
            RequestPath = LocalImageUploader.RequestPath
        });
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseLicenseGate();
        app.Map("/eawebsocket", relayBranch => relayBranch.Run(HandleEaWebSocketRelayAsync));
        app.MapControllers();
        app.MapStaticAssets();
        app.MapRazorPages().WithStaticAssets();
        await app.RunAsync();
    }

    /// <summary>处理 /eawebsocket 中转连接：仅登录用户可用；浏览器把成帧的只读行情请求直发过来，本方法登记中转后经站点的 EA 连接原样转发，EA 的应答由客户端服务按编号回帧给浏览器。下单等写命令不在允许名单内，交易仍走开仓页的受控接口。</summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <returns>连接关闭后结束的任务。</returns>
    private static async Task HandleEaWebSocketRelayAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("该地址仅接受 WebSocket 连接。");
            return;
        }

        string? owner = context.User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
        var clientService = context.RequestServices.GetRequiredService<EaWebSocketClientService>();
        Log.Information("浏览器 EA 中转 WebSocket 已连接，用户={UserName}", owner);
        byte[] buffer = new byte[8192];
        using var message = new MemoryStream();
        try
        {
            while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, context.RequestAborted);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                if (result.MessageType != WebSocketMessageType.Text)
                {
                    continue;
                }

                message.Write(buffer, 0, result.Count);
                if (message.Length > 64 * 1024)
                {
                    Log.Warning("浏览器 EA 中转消息超过 64KB 上限，主动断开，用户={UserName}", owner);
                    break;
                }

                if (!result.EndOfMessage)
                {
                    continue;
                }

                string text = Encoding.UTF8.GetString(message.ToArray());
                message.SetLength(0);
                if (!EaWsMessage.TryDecode(text, out string requestId, out string payload))
                {
                    Log.Warning("浏览器 EA 中转收到未成帧消息，已忽略，用户={UserName}", owner);
                    continue;
                }

                if (!IsRelayAllowedRequest(payload))
                {
                    string denied = EaWsMessage.Encode(requestId, "{\"error\":\"该通道仅允许只读行情请求（GetChartHistory / GetIndicatorData）。\"}");
                    await clientService.SendToRelayTargetAsync(socket, denied, context.RequestAborted);
                    continue;
                }

                clientService.RegisterRelay(requestId, socket);
                bool sent = await clientService.SendRawToEaAsync(text, context.RequestAborted);
                if (!sent)
                {
                    clientService.UnregisterRelay(requestId);
                    string offline = EaWsMessage.Encode(requestId, "{\"error\":\"EA 未连接，请确认 MT5 已启动、EA 已加载。\"}");
                    await clientService.SendToRelayTargetAsync(socket, offline, context.RequestAborted);
                }
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // 站点停止或浏览器断开导致的取消，属正常结束。
        }
        catch (WebSocketException exception)
        {
            Log.Warning(exception, "浏览器 EA 中转 WebSocket 连接异常结束，用户={UserName}", owner);
        }
        finally
        {
            clientService.UnregisterRelaysFor(socket);
        }

        if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None);
            }
            catch (WebSocketException)
            {
                // 浏览器已断开时关闭握手失败属正常情况。
            }
        }
    }

    /// <summary>判断一条 EA 请求是否属于 /eawebsocket 中转允许的只读行情命令。</summary>
    /// <param name="payload">浏览器帧的正文（原 EA 请求文本）。</param>
    /// <returns>仅 GetChartHistory 与 GetIndicatorData 两个只读命令返回真。</returns>
    private static bool IsRelayAllowedRequest(string payload)
    {
        return IsRelayPath(payload, "/api/GetChartHistory") || IsRelayPath(payload, "/api/GetIndicatorData");
    }

    /// <summary>判断请求文本是否以指定路径开头且路径边界正确（后接查询字符串、结尾或空白）。</summary>
    /// <param name="payload">原 EA 请求文本。</param>
    /// <param name="path">允许的路径。</param>
    /// <returns>路径匹配且边界正确时返回真。</returns>
    private static bool IsRelayPath(string payload, string path)
    {
        if (!payload.StartsWith(path, StringComparison.Ordinal))
        {
            return false;
        }

        return payload.Length == path.Length || payload[path.Length] is '?' or ' ' or '&';
    }

}

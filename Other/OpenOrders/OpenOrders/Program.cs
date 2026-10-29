using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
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
        builder.WebHost.UseKestrel(options => options.ListenAnyIP(35697));
        string configuredDataDirectory = builder.Configuration["OpenOrders:DataDirectory"] ?? string.Empty;
        string dataDirectory = string.IsNullOrWhiteSpace(configuredDataDirectory)
            ? Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "App_Data"))
            : Path.GetFullPath(configuredDataDirectory, builder.Environment.ContentRootPath);
        Directory.CreateDirectory(dataDirectory);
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
            .Options;
        await using (var applicationLogDatabase = new ApplicationLogDbContext(applicationLogOptions))
        {
            await applicationLogDatabase.Database.EnsureCreatedAsync();
        }

        Log.Logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Enrich.With(new ExceptionJsonEnricher())
            .WriteTo.Console(outputTemplate: outputTemplate)
            .WriteTo.File(
                Path.Combine(logDirectory, "web-log-.txt"),
                rollingInterval: RollingInterval.Day,
                outputTemplate: outputTemplate)
            .WriteTo.Sink(new EfCoreApplicationLogSink(applicationLogOptions))
            .CreateLogger();

        builder.Services.AddDbContext<ApplicationLogDbContext>(options => options.UseSqlite(logConnectionString));
        builder.Services.AddScoped<SerilogQueryService>();
        builder.Services.AddScoped<LogRetentionService>();
        builder.Services.AddScoped<LogRetentionScheduler>();
        builder.Services.AddRazorPages();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddTransient<HttpRequestLoggingHandler>();
        builder.Services.ConfigureHttpClientDefaults(httpClient =>
            httpClient.AddHttpMessageHandler<HttpRequestLoggingHandler>());
        builder.Services.AddHttpClient<OpenOrdersApiClient>(client =>
        {
            client.BaseAddress = new Uri("http://127.0.0.1:35697/");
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
        builder.Services.AddScoped<TradeOrderScreenshotService>();
        builder.Services.AddHostedService<TradeOrderScreenshotWorker>();
        builder.Services.AddScoped<McpClientService>();
        builder.Services.AddScoped<Mt5TradeManagementService>();
        builder.Services.AddScoped<Mt5SymbolCatalogService>();
        builder.Services.AddScoped<UserSymbolFavoriteService>();
        builder.Services.AddScoped<EaCommunicationSettingsService>();
        builder.Services.AddSingleton<EaWebSocketClientService>();
        builder.Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<EaWebSocketClientService>());
        builder.Services.AddScoped<TradingStrategyService>();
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
        builder.Services.AddScoped(serviceProvider => new AiChatAttachmentService(
            Path.Combine(dataDirectory, "AiChatAttachments"),
            serviceProvider.GetRequiredService<ILogger<AiChatAttachmentService>>()));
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
                options.ExpireTimeSpan = TimeSpan.FromHours(2);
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
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapStaticAssets();
        app.MapRazorPages().WithStaticAssets();
        await app.RunAsync();
    }

}

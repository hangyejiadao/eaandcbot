using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using OpenOrders.Application.RequestLogs;
using OpenOrders.Application.TradeOrders;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Common;
using OpenOrders.Application.Services;
using Serilog;
using TickerQ.DependencyInjection;

namespace OpenOrders;

/// <summary>??? OpenOrders ?????????????????</summary>
public class Program
{
    /// <summary>?????????????????????????</summary>
    /// <param name="args">命令行启动参数。</param>
    /// <returns>API 运行任务。</returns>
    public static async Task Main(string[] args)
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
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .WriteTo.File(Path.Combine(logDirectory, "web-log-.txt"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        builder.Services.AddRazorPages();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddHttpClient<OpenOrdersApiClient>(client =>
        {
            client.BaseAddress = new Uri("http://127.0.0.1:35697/");
            client.Timeout = AiTimeouts.Proxy;
        });
        builder.Services.AddScoped<ITradeOrderQueryService, TradeOrderQueryService>();
        builder.Services.AddScoped<IRequestLogQueryService, RequestLogQueryService>();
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
        builder.Services.AddOpenOrdersBotSharp(Path.Combine(dataDirectory, "BotSharp"));
        builder.Services.AddOpenOrdersInfrastructure(databasePath);
        builder.Services.AddOpenOrdersScheduledTasks();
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
            AiScheduledTaskService scheduledTasks = scope.ServiceProvider.GetRequiredService<AiScheduledTaskService>();
            await scheduledTasks.RecoverInterruptedAsync(CancellationToken.None);
        }

        app.UseTickerQ();
        app.UseMiddleware<RequestLogMiddleware>();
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

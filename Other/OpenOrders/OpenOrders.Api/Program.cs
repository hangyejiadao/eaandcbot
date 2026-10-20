using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Infrastructure.Services;
using Serilog;
using TickerQ.DependencyInjection;

namespace OpenOrders.Api;

/// <summary>初始化独立 OpenOrders API、Swagger、认证和基础设施服务。</summary>
public class Program
{
    /// <summary>启动 API，应用数据库迁移并恢复中断的后台任务。</summary>
    /// <param name="args">命令行启动参数。</param>
    /// <returns>API 运行任务。</returns>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.UseKestrel(options => options.ListenAnyIP(35698));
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
            .WriteTo.File(Path.Combine(logDirectory, "api-log-.txt"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        builder.Services.AddControllers();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyDirectory))
            .SetApplicationName("OpenOrders");
        builder.Services.AddHttpClient("AiChat", client => client.Timeout = TimeSpan.FromSeconds(120));
        builder.Services.AddHttpClient<GitHubImageUploader>();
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
                options.ExpireTimeSpan = TimeSpan.FromDays(7);
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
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
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.RunAsync();
    }
}

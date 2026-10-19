using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;
using Serilog;
using OpenOrders.Services;
using TickerQ.DependencyInjection;

namespace OpenOrders
{
    /// <summary>初始化网站服务、数据库及请求处理管道。</summary>
    public class Program
    {
        /// <summary>启动应用，并自动应用数据库迁移。</summary>
        /// <param name="args">命令行启动参数。</param>
        /// <returns>应用运行任务。</returns>
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.WebHost.UseKestrel(x=>x.ListenAnyIP(35697));
            var databaseDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
            Directory.CreateDirectory(databaseDirectory);
            var dataProtectionKeyDirectory = Path.Combine(databaseDirectory, "DataProtection-Keys");
            Directory.CreateDirectory(dataProtectionKeyDirectory);
            var databasePath = Path.Combine(databaseDirectory, "OpenOrders.db");
            Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();
            // Add services to the container.
            builder.Services.AddRazorPages();
            builder.Services.AddDataProtection()
                .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyDirectory))
                .SetApplicationName("OpenOrders");
            builder.Services.AddHttpClient("AiChat", client => client.Timeout = TimeSpan.FromSeconds(120));
            builder.Services.AddHttpClient<GitHubImageUploader>();
            builder.Services.AddScoped<McpClientService>();
            builder.Services.AddOpenOrdersBotSharp(Path.Combine(databaseDirectory, "BotSharp"));
            builder.Services.AddDbContext<OpenOrdersDbContext>(options =>
                options.UseSqlite($"Data Source={databasePath}"));
            builder.Services.AddOpenOrdersScheduledTasks();
            builder.Services.AddOpenOrdersWeixin();
            builder.Services.AddSerilog();
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.LoginPath = "/Account/Login";
                    options.ExpireTimeSpan = TimeSpan.FromDays(7);
                });

            var app = builder.Build();

            await using (var scope = app.Services.CreateAsyncScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
                await database.Database.MigrateAsync();
                var scheduledTasks = scope.ServiceProvider.GetRequiredService<AiScheduledTaskService>();
                await scheduledTasks.RecoverInterruptedAsync(CancellationToken.None);
            }

            app.UseTickerQ();

            app.UseMiddleware<RequestLogMiddleware>();

            app.Use(async (context, next) =>
            {
                if (false)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "text/html; charset=utf-8";
                    await context.Response.WriteAsync("""
                        <!DOCTYPE html>
                        <html lang="zh-CN">
                        <head>
                            <meta charset="utf-8" />
                            <meta name="viewport" content="width=device-width, initial-scale=1" />
                            <title>禁止访问</title>
                            <style>
                                body {
                                    margin: 0;
                                    min-height: 100vh;
                                    display: flex;
                                    align-items: center;
                                    justify-content: center;
                                    font-family: Arial, "Microsoft YaHei", sans-serif;
                                    background: #f6f7f9;
                                    color: #1f2937;
                                }

                                main {
                                    width: min(88vw, 420px);
                                    padding: 32px 24px;
                                    text-align: center;
                                    background: #fff;
                                    border: 1px solid #e5e7eb;
                                    border-radius: 8px;
                                    box-shadow: 0 10px 30px rgba(15, 23, 42, .08);
                                }

                                h1 {
                                    margin: 0 0 12px;
                                    font-size: 24px;
                                }

                                p {
                                    margin: 0;
                                    line-height: 1.7;
                                    color: #4b5563;
                                }
                            </style>
                        </head>
                        <body>
                            <main>
                                <h1>禁止手机访问</h1>
                                <p>该网站不支持手机端打开，请使用电脑浏览器访问。</p>
                            </main>
                        </body>
                        </html>
                        """);
                    return;
                }

                await next();
            });


            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
            }
            app.MapGet("/", context =>
            {
                context.Response.Redirect("/Account/Login");
                return Task.CompletedTask;
            });
            app.MapGet("/version", async (IWebHostEnvironment environment, CancellationToken cancellationToken) =>
            {
                var releaseLogPath = Path.Combine(environment.ContentRootPath, "release.log");
                if (!File.Exists(releaseLogPath))
                {
                    return Results.NotFound(new { message = "Release log is unavailable." });
                }

                var releaseLog = await File.ReadAllTextAsync(releaseLogPath, cancellationToken);
                return Results.Text(releaseLog, "text/plain; charset=utf-8");
            });
            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();
            app.MapRazorPages()
               .WithStaticAssets();

            app.Run();
        }

        private static bool IsMobileDevice(string? userAgent)
        {
            if (string.IsNullOrWhiteSpace(userAgent))
            {
                return false;
            }

            string[] mobileKeywords =
            [
                "android.*mobile",
                "iphone",
                "ipod",
                "windows phone",
                "blackberry",
                "bb10",
                "opera mini",
                "opera mobi",
                "mobile safari",
                "iemobile"
            ];

            return mobileKeywords.Any(keyword =>
                System.Text.RegularExpressions.Regex.IsMatch(
                    userAgent,
                    keyword,
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        }
    }
}



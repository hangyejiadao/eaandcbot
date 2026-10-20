using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using OpenOrders.Services;
using Serilog;

namespace OpenOrders
{
    /// <summary>初始化纯前端 Web 进程、共享密钥环和 OpenOrders API 客户端。</summary>
    public class Program
    {
        /// <summary>启动 Razor Pages 前端，不加载数据库、后台任务或业务服务。</summary>
        /// <param name="args">命令行启动参数。</param>
        /// <returns>Web 前端运行任务。</returns>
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
            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .WriteTo.File(Path.Combine(logDirectory, "web-log-.txt"), rollingInterval: RollingInterval.Day)
                .CreateLogger();

            builder.Services.AddRazorPages();
            builder.Services.AddHttpContextAccessor();
            string openOrdersApiBaseUrl = builder.Configuration["OpenOrdersApi:BaseUrl"] ?? "http://localhost:35698/";
            builder.Services.AddHttpClient<OpenOrdersApiClient>(client =>
            {
                client.BaseAddress = new Uri(openOrdersApiBaseUrl, UriKind.Absolute);
            });
            builder.Services.AddDataProtection()
                .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyDirectory))
                .SetApplicationName("OpenOrders");
            builder.Services.AddSerilog();
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.LoginPath = "/Account/Login";
                    options.ExpireTimeSpan = TimeSpan.FromDays(7);
                });

            WebApplication app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
            }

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
            app.MapStaticAssets();
            app.MapRazorPages()
                .WithStaticAssets();
            await app.RunAsync();
        }
    }
}

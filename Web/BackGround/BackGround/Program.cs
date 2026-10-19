
using BackGround.Models;

using Hangfire;
using Hangfire.Dashboard;
using Hangfire.Redis.StackExchange;

using Newtonsoft.Json;
using QQMailCleaner;
using Serilog;

using StackExchange.Redis;

using TimeZoneConverter;

namespace BackGround
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // 读取配置文件中的邮箱账号并逐个清空邮箱
            ClearEmail.CleanMailboxes(builder.Configuration);
            builder.WebHost.UseKestrel(x => x.ListenAnyIP(33569));
            Log.Logger  
            = new LoggerConfiguration()
            .WriteTo.File("log.txt", rollingInterval: RollingInterval.Day)
            .WriteTo.Console()
            .CreateLogger();
            builder.Services.AddSerilog(Log.Logger);

            Log.Logger.Information("开始启动");
            // Add services to the container.

            builder.Services.AddControllers();
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();
            var _redisStr = builder.Configuration["Redis"];
            var _redis = await ConnectionMultiplexer.ConnectAsync(_redisStr);
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<Execute>();
            builder.Services.AddHangfire(config =>
            {
                config.UseRedisStorage(_redis, new RedisStorageOptions()
                {
                    Db = 1,
                });
            });
            var app = builder.Build();
            app.UseHangfireServer();
            app.UseHangfireDashboard("/hangfire", new DashboardOptions
            {
                Authorization = new[] { new CustomAuthorizationFilter() }
            });
            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            var _d = await File.ReadAllTextAsync(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "1.json"));
            var _objs = JsonConvert.DeserializeObject<List<BackGround.Models.BackGroundJob>>(_d);
            foreach (var item in _objs)
            {
                var _timeInfo = SafeGetTimeZone("Asia/Shanghai");
                RecurringJob.AddOrUpdate<Execute>(item.Message, x => x.ExecuteAsync(item), item.Cron, new RecurringJobOptions() { TimeZone = _timeInfo });
            }

    

            app.UseAuthorization();

            app.MapControllers();

            app.Run();
        }
        public static TimeZoneInfo SafeGetTimeZone(string timeZoneId)
        {
            try
            {
                // 尝试直接获取（适用于 Linux/macOS）
                return TZConvert.GetTimeZoneInfo(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                Console.WriteLine($"时区 '{timeZoneId}' 未找到");
                return null;
            }
            catch (InvalidTimeZoneException)
            {
                Console.WriteLine($"时区 '{timeZoneId}' 无效");
                return null;
            }
        }

    }


    public class CustomAuthorizationFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context)
        {
            // 在这里实现您的授权逻辑
            return true;
        }
    }
}

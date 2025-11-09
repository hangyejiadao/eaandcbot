
using BackGround.Models;

using Hangfire;
using Hangfire.Dashboard;
using Hangfire.Redis.StackExchange;

using Microsoft.AspNetCore.Mvc.Formatters;

using Newtonsoft.Json;

using StackExchange.Redis;

using System.Linq.Expressions;
using System.Threading.Tasks;

namespace BackGround
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Services.AddControllers();
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();
            var _redisStr = builder.Configuration["Redis"];
            var _redis = await ConnectionMultiplexer.ConnectAsync(_redisStr);
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<Execute>
();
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

                RecurringJob.AddOrUpdate<Execute>(item.Message, x => x.ExecuteAsync(item), item.Cron);
            }
            app.UseAuthorization();

            app.MapControllers();

            app.Run();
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

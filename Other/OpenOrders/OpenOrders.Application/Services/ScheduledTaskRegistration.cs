using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.DependencyInjection;
using TickerQ.EntityFrameworkCore.Customizer;
using TickerQ.EntityFrameworkCore.DependencyInjection;

namespace OpenOrders.Application.Services;

/// <summary>将 TickerQ 调度器接入网站现有的 SQLite 数据库和服务生命周期。</summary>
public static class ScheduledTaskRegistration
{
    /// <summary>注册后台任务管理、执行函数和持久化调度器，默认按北京时间运行循环任务。</summary>
    /// <param name="services">网站依赖注入服务集合。</param>
    /// <returns>完成后台任务注册的服务集合。</returns>
    public static IServiceCollection AddOpenOrdersScheduledTasks(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<AiScheduledTaskService>();
        services.AddScoped<IAiScheduledTaskToolService>(provider =>
            provider.GetRequiredService<AiScheduledTaskService>());
        services.AddTickerQ(options =>
        {
            options.ConfigureScheduler(scheduler =>
            {
                scheduler.SchedulerTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
                scheduler.MaxConcurrency = 2;
            });
            options.AddOperationalStore(persistence =>
                persistence.UseApplicationDbContext<OpenOrdersDbContext>(ConfigurationType.IgnoreModelCustomizer));
        });
        services.MapTicker<AiScheduledTaskJobs, AiScheduledTaskRequest>().WithMaxConcurrency(2);
        services.MapTicker<AutoTradeJobs, AutoTradeRequest>().WithMaxConcurrency(1);
        return services;
    }
}

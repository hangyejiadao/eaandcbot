using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenOrders.Application.RequestLogs;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Repositories;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Infrastructure.Persistence.Repositories;

namespace OpenOrders.Infrastructure;

/// <summary>注册基础设施层的数据访问和应用查询实现。</summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>注册 SQLite 数据库、仓储及应用层查询服务。</summary>
    /// <param name="services">待扩展的依赖注入集合。</param>
    /// <param name="databasePath">SQLite 数据库文件的绝对路径。</param>
    /// <returns>完成基础设施注册的服务集合。</returns>
    /// <exception cref="ArgumentException">数据库路径为空时抛出。</exception>
    public static IServiceCollection AddOpenOrdersInfrastructure(
        this IServiceCollection services,
        string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("数据库路径不能为空。", nameof(databasePath));
        }

        services.AddDbContext<OpenOrdersDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath}"));
        services.AddScoped<ITradeOrderRepository, TradeOrderRepository>();
        services.AddScoped<IRequestLogRepository, RequestLogRepository>();
        services.AddScoped<ITradeOrderQueryService, TradeOrderQueryService>();
        services.AddScoped<IRequestLogQueryService, RequestLogQueryService>();
        return services;
    }
}

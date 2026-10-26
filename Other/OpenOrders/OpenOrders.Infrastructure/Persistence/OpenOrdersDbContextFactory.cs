using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpenOrders.Infrastructure.Persistence;

/// <summary>仅供 EF Core 命令行工具在设计时创建上下文以生成迁移，运行时不参与依赖注入。</summary>
public sealed class OpenOrdersDbContextFactory : IDesignTimeDbContextFactory<OpenOrdersDbContext>
{
    /// <summary>使用占位 SQLite 连接创建上下文；生成迁移只读取模型，不连接真实数据库。</summary>
    /// <param name="args">命令行工具传入的参数，本实现不使用。</param>
    /// <returns>可用于生成迁移的数据库上下文。</returns>
    public OpenOrdersDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<OpenOrdersDbContext> options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
            .UseSqlite("Data Source=OpenOrders.db")
            .Options;
        return new OpenOrdersDbContext(options);
    }
}

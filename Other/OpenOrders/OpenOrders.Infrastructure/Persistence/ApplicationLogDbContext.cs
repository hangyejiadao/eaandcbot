using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Infrastructure.Persistence;

/// <summary>
/// 使用 EF Core 映射独立的应用日志存储；数据库提供程序由宿主配置，查询和清理代码保持数据库无关。
/// </summary>
/// <param name="options">应用日志数据库上下文选项。</param>
public sealed class ApplicationLogDbContext(DbContextOptions<ApplicationLogDbContext> options) : DbContext(options)
{
    /// <summary>
    /// 获取结构化应用日志集合。
    /// </summary>
    public DbSet<ApplicationLogEntry> Events => Set<ApplicationLogEntry>();

    /// <summary>
    /// 将日志实体映射到现有 SerilogEvents 表并建立常用查询索引。
    /// </summary>
    /// <param name="modelBuilder">当前数据库模型构建器。</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApplicationLogEntry>(entity =>
        {
            entity.ToTable("SerilogEvents");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.Level).IsRequired().HasMaxLength(32);
            entity.Property(item => item.MessageTemplate).IsRequired();
            entity.Property(item => item.Message).IsRequired();
            entity.Property(item => item.Properties).IsRequired();
            entity.Property(item => item.TimestampUtc).HasColumnName("Timestamp");
            entity.Property(item => item.TraceId).HasMaxLength(128);
            entity.Property(item => item.SpanId).HasMaxLength(64);
            entity.HasIndex(item => item.TimestampUtc);
            entity.HasIndex(item => item.Level);
            entity.HasIndex(item => item.TraceId);
        });
    }
}

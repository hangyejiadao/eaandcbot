using Microsoft.EntityFrameworkCore;

using TickerQ.EntityFrameworkCore.Configurations;
using TickerQ.Utilities.Entities;

namespace OpenOrders.Data;

/// <summary>
/// 保存网站配置、对话、交易记录及 TickerQ 后台任务数据。
/// </summary>
/// <param name="options">包含 SQLite 连接信息的数据库上下文选项。</param>
public sealed class OpenOrdersDbContext(DbContextOptions<OpenOrdersDbContext> options) : DbContext(options)
{
    /// <summary>Gets saved chart settings.</summary>
    public DbSet<UserChartSettings> UserChartSettings => Set<UserChartSettings>();
    /// <summary>Gets AI provider configurations.</summary>
    public DbSet<AiConfiguration> AiConfigurations => Set<AiConfiguration>();
    /// <summary>Gets AI conversations.</summary>
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    /// <summary>Gets AI messages.</summary>
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    /// <summary>Gets trade order records.</summary>
    public DbSet<TradeOrderRecord> TradeOrderRecords => Set<TradeOrderRecord>();

    /// <summary>保存所有入站 HTTP 请求的审计日志。</summary>
    public DbSet<RequestLog> RequestLogs => Set<RequestLog>();

    /// <summary>保存从 AI 对话创建的后台任务及最近执行结果。</summary>
    public DbSet<AiScheduledTask> AiScheduledTasks => Set<AiScheduledTask>();

    /// <summary>配置持久化数据的主键、字段长度和查询索引。</summary>
    /// <param name="modelBuilder">数据库模型构建器。</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RequestLog>().HasIndex(record => record.CreatedUtc);
        modelBuilder.Entity<UserChartSettings>().HasKey(settings => settings.UserName);
        modelBuilder.Entity<UserChartSettings>().Property(settings => settings.UserName).HasMaxLength(256);
        modelBuilder.Entity<TradeOrderRecord>().HasIndex(record => new { record.UserName, record.CreatedUtc });
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.UserName).HasMaxLength(256);
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.Operation).HasMaxLength(64);
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.Symbol).HasMaxLength(64);

        modelBuilder.Entity<AiScheduledTask>().HasKey(task => task.Id);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.UserName).HasMaxLength(256);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.Name).HasMaxLength(100);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.Kind).HasMaxLength(16);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.Prompt).HasMaxLength(16000);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.McpTool).HasMaxLength(256);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.McpArguments).HasMaxLength(16000);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.Schedule).HasMaxLength(256);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.TimeZoneId).HasMaxLength(128);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.Status).HasMaxLength(32);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.DeduplicationKey).HasMaxLength(128);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.LastResult).HasMaxLength(64000);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.LastError).HasMaxLength(2000);
        modelBuilder.Entity<AiScheduledTask>().HasIndex(task => new { task.UserName, task.CreatedUtc });
        modelBuilder.Entity<AiScheduledTask>().HasIndex(task => new { task.UserName, task.DeduplicationKey }).IsUnique();
        // SQLite 不支持独立 schema；调度表与业务任务表使用同一连接和同一提交。
        modelBuilder.ApplyConfiguration(new TimeTickerConfigurations<TimeTickerEntity>(schema: null));
        modelBuilder.ApplyConfiguration(new CronTickerConfigurations<CronTickerEntity>(schema: null));
        modelBuilder.ApplyConfiguration(new CronTickerOccurrenceConfigurations<CronTickerEntity>(schema: null));
    }
}

/// <summary>Stores chart studies selected by a user.</summary>
public sealed class UserChartSettings
{
    /// <summary>Gets or sets the user name.</summary>
    public string UserName { get; set; } = string.Empty;
    /// <summary>Gets or sets selected studies as JSON.</summary>
    public string StudiesJson { get; set; } = "[]";
    /// <summary>Gets or sets the last update time in UTC.</summary>
    public DateTime UpdatedUtc { get; set; }
}

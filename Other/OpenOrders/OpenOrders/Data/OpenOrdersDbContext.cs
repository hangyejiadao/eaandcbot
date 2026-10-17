using Microsoft.EntityFrameworkCore;

namespace OpenOrders.Data;

/// <summary>
/// Provides persistence for application and trade review data.
/// </summary>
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

    /// <summary>Configures keys, lengths, and indexes for persisted data.</summary>
    /// <param name="modelBuilder">The EF Core model builder.</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserChartSettings>().HasKey(settings => settings.UserName);
        modelBuilder.Entity<UserChartSettings>().Property(settings => settings.UserName).HasMaxLength(256);
        modelBuilder.Entity<TradeOrderRecord>().HasIndex(record => new { record.UserName, record.CreatedUtc });
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.UserName).HasMaxLength(256);
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.Operation).HasMaxLength(64);
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.Symbol).HasMaxLength(64);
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

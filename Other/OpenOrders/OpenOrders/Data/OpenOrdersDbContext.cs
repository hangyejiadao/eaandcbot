using Microsoft.EntityFrameworkCore;

namespace OpenOrders.Data;

public sealed class OpenOrdersDbContext(DbContextOptions<OpenOrdersDbContext> options) : DbContext(options)
{
    public DbSet<UserChartSettings> UserChartSettings => Set<UserChartSettings>();

    public DbSet<AiConfiguration> AiConfigurations => Set<AiConfiguration>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserChartSettings>()
            .HasKey(settings => settings.UserName);

        modelBuilder.Entity<UserChartSettings>()
            .Property(settings => settings.UserName)
            .HasMaxLength(256);
    }
}

public sealed class UserChartSettings
{
    public string UserName { get; set; } = string.Empty;

    public string StudiesJson { get; set; } = "[]";

    public DateTime UpdatedUtc { get; set; }
}

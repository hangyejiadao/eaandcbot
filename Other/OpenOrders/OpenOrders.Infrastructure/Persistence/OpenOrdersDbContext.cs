using OpenOrders.Domain.Entities;
using Microsoft.EntityFrameworkCore;

using TickerQ.EntityFrameworkCore.Configurations;
using TickerQ.Utilities.Entities;

namespace OpenOrders.Infrastructure.Persistence;

/// <summary>
/// 保存网站配置、对话、交易记录及 TickerQ 后台任务数据。
/// </summary>
/// <param name="options">包含 SQLite 连接信息的数据库上下文选项。</param>
public sealed class OpenOrdersDbContext(DbContextOptions<OpenOrdersDbContext> options) : DbContext(options)
{
    /// <summary>Gets saved chart settings.</summary>
    public DbSet<UserChartSettings> UserChartSettings => Set<UserChartSettings>();
    /// <summary>Gets AI provider projects and other AI configurations.</summary>
    public DbSet<AiConfiguration> AiConfigurations => Set<AiConfiguration>();

    /// <summary>获取大模型地址项目下的可选模型。</summary>
    public DbSet<AiProviderModel> AiProviderModels => Set<AiProviderModel>();
    /// <summary>Gets AI conversations.</summary>
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    /// <summary>Gets AI messages.</summary>
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();

    /// <summary>保存 AI 对话消息的附件元数据，文件内容存放在数据目录。</summary>
    public DbSet<AiMessageAttachment> AiMessageAttachments => Set<AiMessageAttachment>();
    /// <summary>Gets trade order records.</summary>
    public DbSet<TradeOrderRecord> TradeOrderRecords => Set<TradeOrderRecord>();

    /// <summary>保存所有入站 HTTP 请求的审计日志。</summary>
    public DbSet<RequestLog> RequestLogs => Set<RequestLog>();

    /// <summary>保存从 AI 对话创建的后台任务及最近执行结果。</summary>
    public DbSet<AiScheduledTask> AiScheduledTasks => Set<AiScheduledTask>();

    /// <summary>保存邮件提交回执，按来源消息及内容防止同轮重复投递。</summary>
    public DbSet<AiEmailDelivery> AiEmailDeliveries => Set<AiEmailDelivery>();

    /// <summary>保存按网站用户隔离的个人微信绑定和加密凭证。</summary>
    public DbSet<WeixinAccount> WeixinAccounts => Set<WeixinAccount>();

    /// <summary>保存扫码人私聊与本人 AI 历史的映射。</summary>
    public DbSet<WeixinConversation> WeixinConversations => Set<WeixinConversation>();

    /// <summary>保存处理前认领的微信消息，防止重放触发重复工具操作。</summary>
    public DbSet<WeixinInboxMessage> WeixinInboxMessages => Set<WeixinInboxMessage>();

    /// <summary>保存可登录网站的账户及密码哈希，登录校验不再直接比对部署配置。</summary>
    public DbSet<AppUser> Users => Set<AppUser>();

    /// <summary>保存 TCP 端口监听转发规则，启用后由转发引擎实际监听。</summary>
    public DbSet<PortForwardRule> PortForwardRules => Set<PortForwardRule>();

    /// <summary>保存用户在行情分析页收藏的交易品种，按用户隔离。</summary>
    public DbSet<UserSymbolFavorite> UserSymbolFavorites => Set<UserSymbolFavorite>();

    /// <summary>保存网站与 EA 的 WebSocket 通信设置（共享令牌），全表只保留一行。</summary>
    public DbSet<EaCommunicationSetting> EaCommunicationSettings => Set<EaCommunicationSetting>();

    /// <summary>保存日志 MCP 的访问设置（启用开关与远程访问令牌），全表只保留一行。</summary>
    public DbSet<LogMcpSetting> LogMcpSettings => Set<LogMcpSetting>();

    /// <summary>保存 MT5 账号档案：每行记录一个交易账号的登录号与服务器并绑定一条 MCP 配置，至多一行处于当前生效状态。</summary>
    public DbSet<Mt5AccountProfile> Mt5AccountProfiles => Set<Mt5AccountProfile>();

    /// <summary>保存软件授权的加密授权码与最近一次验证缓存，全表只保留一行。</summary>
    public DbSet<LicenseSetting> LicenseSettings => Set<LicenseSetting>();

    /// <summary>保存用户自定义的交易策略，开仓时至少选择一条，按用户隔离。</summary>
    public DbSet<TradingStrategy> TradingStrategies => Set<TradingStrategy>();

    /// <summary>保存 SuperEa 每份品种配置的头记录（全局止损止盈、仓位与逆势加仓），按用户与品种隔离。</summary>
    public DbSet<SuperEaStrategyConfig> SuperEaStrategyConfigs => Set<SuperEaStrategyConfig>();

    /// <summary>保存 SuperEa 配置中的每条策略行，条件组以与配置文件同形的 JSON 列保存。</summary>
    public DbSet<SuperEaStrategyEntry> SuperEaStrategyEntries => Set<SuperEaStrategyEntry>();

    /// <summary>保存交易记录与所选策略的关联，策略名称按下单时刻快照。</summary>
    public DbSet<TradeOrderRecordStrategy> TradeOrderRecordStrategies => Set<TradeOrderRecordStrategy>();

    /// <summary>保存大模型自动交易配置：周期、品种、Skill、仓位与止盈止损，按用户隔离。</summary>
    public DbSet<AutoTradeConfig> AutoTradeConfigs => Set<AutoTradeConfig>();

    /// <summary>保存自动交易每一轮的决策、风控与执行记录，供回放与排障。</summary>
    public DbSet<AutoTradeRunLog> AutoTradeRunLogs => Set<AutoTradeRunLog>();

    /// <summary>保存用户设置的价格提醒，后台监控触发后经微信推送，按用户隔离。</summary>
    public DbSet<PriceAlert> PriceAlerts => Set<PriceAlert>();

    /// <summary>配置持久化数据的主键、字段长度和查询索引。</summary>
    /// <param name="modelBuilder">数据库模型构建器。</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PortForwardRule>().HasKey(item => item.Id);
        modelBuilder.Entity<PortForwardRule>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<PortForwardRule>().Property(item => item.Name).HasMaxLength(100);
        modelBuilder.Entity<PortForwardRule>().Property(item => item.TargetHost).HasMaxLength(256);
        modelBuilder.Entity<PortForwardRule>().Property(item => item.Remark).HasMaxLength(500);
        modelBuilder.Entity<PortForwardRule>().HasIndex(item => item.UserName);
        modelBuilder.Entity<PortForwardRule>().HasIndex(item => item.ListenPort).IsUnique();
        modelBuilder.Entity<UserSymbolFavorite>().HasKey(item => item.Id);
        modelBuilder.Entity<UserSymbolFavorite>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<UserSymbolFavorite>().Property(item => item.Symbol).HasMaxLength(64);
        modelBuilder.Entity<UserSymbolFavorite>().HasIndex(item => new { item.UserName, item.Symbol }).IsUnique();
        modelBuilder.Entity<PriceAlert>().HasKey(item => item.Id);
        modelBuilder.Entity<PriceAlert>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<PriceAlert>().Property(item => item.Symbol).HasMaxLength(64);
        modelBuilder.Entity<PriceAlert>().Property(item => item.Condition).HasMaxLength(16);
        modelBuilder.Entity<PriceAlert>().Property(item => item.Note).HasMaxLength(128);
        modelBuilder.Entity<PriceAlert>().HasIndex(item => new { item.UserName, item.IsActive });
        modelBuilder.Entity<PriceAlert>().HasIndex(item => item.Symbol);
        modelBuilder.Entity<EaCommunicationSetting>().HasKey(item => item.Id);
        modelBuilder.Entity<EaCommunicationSetting>().Property(item => item.WsToken).HasMaxLength(128);
        modelBuilder.Entity<EaCommunicationSetting>().Property(item => item.WsHost).HasMaxLength(255);
        modelBuilder.Entity<EaCommunicationSetting>().Property(item => item.UpdatedBy).HasMaxLength(256);
        modelBuilder.Entity<LogMcpSetting>().HasKey(item => item.Id);
        modelBuilder.Entity<LogMcpSetting>().Property(item => item.AccessToken).HasMaxLength(128);
        modelBuilder.Entity<LogMcpSetting>().Property(item => item.UpdatedBy).HasMaxLength(256);
        modelBuilder.Entity<Mt5AccountProfile>().HasKey(item => item.Id);
        modelBuilder.Entity<Mt5AccountProfile>().Property(item => item.Name).HasMaxLength(100);
        modelBuilder.Entity<Mt5AccountProfile>().Property(item => item.Login).HasMaxLength(64);
        modelBuilder.Entity<Mt5AccountProfile>().Property(item => item.Server).HasMaxLength(128);
        modelBuilder.Entity<Mt5AccountProfile>().Property(item => item.UpdatedBy).HasMaxLength(256);
        modelBuilder.Entity<LicenseSetting>().HasKey(item => item.Id);
        modelBuilder.Entity<LicenseSetting>().Property(item => item.ProtectedLicenseKey).HasMaxLength(2048);
        modelBuilder.Entity<LicenseSetting>().Property(item => item.ApplicationName).HasMaxLength(256);
        modelBuilder.Entity<LicenseSetting>().Property(item => item.AppKey).HasMaxLength(128);
        modelBuilder.Entity<LicenseSetting>().Property(item => item.LastVerifyMessage).HasMaxLength(512);
        modelBuilder.Entity<LicenseSetting>().Property(item => item.UpdatedBy).HasMaxLength(256);
        modelBuilder.Entity<LicenseSetting>().Property(item => item.TradingAccount).HasMaxLength(64);
        modelBuilder.Entity<TradingStrategy>().HasKey(item => item.Id);
        modelBuilder.Entity<TradingStrategy>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<TradingStrategy>().Property(item => item.Name).HasMaxLength(100);
        modelBuilder.Entity<TradingStrategy>().Property(item => item.Description).HasMaxLength(1000);
        modelBuilder.Entity<TradingStrategy>().HasIndex(item => new { item.UserName, item.Name }).IsUnique();
        modelBuilder.Entity<SuperEaStrategyConfig>().HasKey(item => item.Id);
        modelBuilder.Entity<SuperEaStrategyConfig>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<SuperEaStrategyConfig>().Property(item => item.Symbol).HasMaxLength(64);
        modelBuilder.Entity<SuperEaStrategyConfig>().HasIndex(item => new { item.UserName, item.Symbol }).IsUnique();
        modelBuilder.Entity<SuperEaStrategyEntry>().HasKey(item => item.Id);
        modelBuilder.Entity<SuperEaStrategyEntry>().Property(item => item.StrategyName).HasMaxLength(200);
        modelBuilder.Entity<SuperEaStrategyEntry>().HasIndex(item => new { item.ConfigId, item.SortOrder });
        modelBuilder.Entity<SuperEaStrategyEntry>()
            .HasOne(item => item.Config)
            .WithMany(item => item.Entries)
            .HasForeignKey(item => item.ConfigId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TradeOrderRecordStrategy>().HasKey(item => item.Id);
        modelBuilder.Entity<TradeOrderRecordStrategy>().Property(item => item.StrategyName).HasMaxLength(100);
        modelBuilder.Entity<TradeOrderRecordStrategy>().HasIndex(item => item.TradeOrderRecordId);
        modelBuilder.Entity<TradeOrderRecordStrategy>()
            .HasOne(item => item.TradeOrderRecord)
            .WithMany()
            .HasForeignKey(item => item.TradeOrderRecordId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AutoTradeConfig>().HasKey(item => item.Id);
        modelBuilder.Entity<AutoTradeConfig>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<AutoTradeConfig>().Property(item => item.Name).HasMaxLength(100);
        modelBuilder.Entity<AutoTradeConfig>().Property(item => item.Symbol).HasMaxLength(32);
        modelBuilder.Entity<AutoTradeConfig>().Property(item => item.ModelName).HasMaxLength(200);
        modelBuilder.Entity<AutoTradeConfig>().Property(item => item.TimeframesJson).HasMaxLength(128);
        modelBuilder.Entity<AutoTradeConfig>().Property(item => item.Status).HasMaxLength(32);
        modelBuilder.Entity<AutoTradeConfig>().HasIndex(item => new { item.UserName, item.Name }).IsUnique();
        modelBuilder.Entity<AutoTradeRunLog>().HasKey(item => item.Id);
        modelBuilder.Entity<AutoTradeRunLog>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<AutoTradeRunLog>().Property(item => item.Outcome).HasMaxLength(32);
        modelBuilder.Entity<AutoTradeRunLog>().Property(item => item.Action).HasMaxLength(16);
        modelBuilder.Entity<AutoTradeRunLog>().Property(item => item.Reason).HasMaxLength(2000);
        modelBuilder.Entity<AutoTradeRunLog>().HasIndex(item => new { item.ConfigId, item.StartedUtc });
        modelBuilder.Entity<AppUser>().HasKey(item => item.Id);
        modelBuilder.Entity<AppUser>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<AppUser>().Property(item => item.PasswordHash).HasMaxLength(512);
        modelBuilder.Entity<AppUser>().HasIndex(item => item.UserName).IsUnique();
        modelBuilder.Entity<WeixinAccount>().HasKey(item => item.UserName);
        modelBuilder.Entity<WeixinAccount>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<WeixinAccount>().Property(item => item.BotId).HasMaxLength(256);
        modelBuilder.Entity<WeixinAccount>().Property(item => item.AllowedUserId).HasMaxLength(256);
        modelBuilder.Entity<WeixinAccount>().Property(item => item.Model).HasMaxLength(200);
        modelBuilder.Entity<WeixinAccount>().HasIndex(item => item.BotId).IsUnique();
        modelBuilder.Entity<WeixinConversation>().HasIndex(item => new { item.UserName, item.BotId, item.PeerId }).IsUnique();
        modelBuilder.Entity<WeixinConversation>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<WeixinConversation>().Property(item => item.BotId).HasMaxLength(256);
        modelBuilder.Entity<WeixinConversation>().Property(item => item.PeerId).HasMaxLength(256);
        modelBuilder.Entity<WeixinConversation>().Property(item => item.ProtectedContextToken).HasMaxLength(16384);
        modelBuilder.Entity<WeixinInboxMessage>().HasIndex(item => new { item.BotId, item.RemoteMessageId }).IsUnique();
        modelBuilder.Entity<WeixinInboxMessage>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<WeixinInboxMessage>().Property(item => item.BotId).HasMaxLength(256);
        modelBuilder.Entity<WeixinInboxMessage>().Property(item => item.RemoteMessageId).HasMaxLength(256);
        modelBuilder.Entity<WeixinInboxMessage>().Property(item => item.Status).HasMaxLength(32);
        modelBuilder.Entity<AiEmailDelivery>().HasKey(item => item.Id);
        modelBuilder.Entity<AiEmailDelivery>().Property(item => item.UserName).HasMaxLength(256);
        modelBuilder.Entity<AiEmailDelivery>().Property(item => item.DeduplicationKey).HasMaxLength(64);
        modelBuilder.Entity<AiEmailDelivery>().Property(item => item.ToAddress).HasMaxLength(320);
        modelBuilder.Entity<AiEmailDelivery>().Property(item => item.Status).HasMaxLength(32);
        modelBuilder.Entity<AiEmailDelivery>().Property(item => item.Message).HasMaxLength(1000);
        modelBuilder.Entity<AiEmailDelivery>().HasIndex(item => new { item.UserName, item.DeduplicationKey }).IsUnique();
        modelBuilder.Entity<RequestLog>().HasIndex(record => record.CreatedUtc);
        modelBuilder.Entity<RequestLog>().HasIndex(record => record.TraceId);
        modelBuilder.Entity<UserChartSettings>().HasKey(settings => settings.UserName);
        modelBuilder.Entity<UserChartSettings>().Property(settings => settings.UserName).HasMaxLength(256);
        modelBuilder.Entity<AiConfiguration>()
            .HasMany(item => item.ProviderModels)
            .WithOne()
            .HasForeignKey(item => item.AiConfigurationId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AiConfiguration>()
            .HasIndex(item => new { item.UserName, item.Url })
            .HasFilter("\"Kind\" = 'provider'");
        modelBuilder.Entity<AiConfiguration>()
            .HasIndex(item => item.UserName)
            .HasFilter("\"Kind\" = 'provider' AND \"Enabled\" = 1");
        modelBuilder.Entity<AiProviderModel>().Property(item => item.Name).HasMaxLength(200);
        modelBuilder.Entity<AiProviderModel>()
            .HasIndex(item => new { item.AiConfigurationId, item.Name })
            .IsUnique();
        modelBuilder.Entity<AiMessage>()
            .HasMany(item => item.Attachments)
            .WithOne()
            .HasForeignKey(item => item.AiMessageId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AiMessageAttachment>().Property(item => item.FileName).HasMaxLength(200);
        modelBuilder.Entity<AiMessageAttachment>().Property(item => item.ContentType).HasMaxLength(100);
        modelBuilder.Entity<AiMessageAttachment>().Property(item => item.StoragePath).HasMaxLength(500);
        modelBuilder.Entity<AiMessageAttachment>().HasIndex(item => item.AiMessageId);
        modelBuilder.Entity<TradeOrderRecord>().HasIndex(record => new { record.UserName, record.CreatedUtc });
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.UserName).HasMaxLength(256);
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.Operation).HasMaxLength(64);
        modelBuilder.Entity<TradeOrderRecord>().Property(record => record.Symbol).HasMaxLength(64);

        modelBuilder.Entity<AiScheduledTask>().HasKey(task => task.Id);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.UserName).HasMaxLength(256);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.Delivery).HasMaxLength(32);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.WeixinBotId).HasMaxLength(256);
        modelBuilder.Entity<AiScheduledTask>().Property(task => task.WeixinPeerId).HasMaxLength(256);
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

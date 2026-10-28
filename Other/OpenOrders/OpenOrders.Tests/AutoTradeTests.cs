using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.AutoTrade;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证自动交易的纯计算助手：周期换算 Cron、止盈止损价推导与模型决策解析。</summary>
public sealed class AutoTradeMathTests
{
    /// <summary>全部预设档位都能换算为 Cron 表达式，档位外的值返回空。</summary>
    [Fact]
    public void ConvertsCycleMinutesToCron()
    {
        Assert.Equal("*/5 * * * *", AutoTradeMath.ToCronExpression(5));
        Assert.Equal("*/15 * * * *", AutoTradeMath.ToCronExpression(15));
        Assert.Equal("*/30 * * * *", AutoTradeMath.ToCronExpression(30));
        Assert.Equal("0 * * * *", AutoTradeMath.ToCronExpression(60));
        Assert.Equal("0 */2 * * *", AutoTradeMath.ToCronExpression(120));
        Assert.Equal("0 */4 * * *", AutoTradeMath.ToCronExpression(240));
        Assert.Equal("0 */6 * * *", AutoTradeMath.ToCronExpression(360));
        Assert.Equal("0 */12 * * *", AutoTradeMath.ToCronExpression(720));
        Assert.Equal("0 0 * * *", AutoTradeMath.ToCronExpression(1440));
        Assert.Null(AutoTradeMath.ToCronExpression(7));
        Assert.Null(AutoTradeMath.ToCronExpression(0));
    }

    /// <summary>多单按 ask 入场、止损向下、止盈向上；空单镜像；止盈距离为 0 时不设止盈。</summary>
    [Fact]
    public void ComputesPricesForBothSides()
    {
        var buy = AutoTradeMath.ComputePrices(true, 3999.8, 4000.0, 5m, 10m);
        Assert.Equal(4000.0, buy.Entry);
        Assert.Equal(3995.0, buy.StopLoss);
        Assert.Equal(4010.0, buy.TakeProfit);
        var sell = AutoTradeMath.ComputePrices(false, 3999.8, 4000.0, 5m, 10m);
        Assert.Equal(3999.8, sell.Entry);
        Assert.Equal(4004.8, sell.StopLoss);
        Assert.Equal(3989.8, sell.TakeProfit);
        var noTakeProfit = AutoTradeMath.ComputePrices(true, 3999.8, 4000.0, 5m, 0m);
        Assert.Equal(0, noTakeProfit.TakeProfit);
    }

    /// <summary>决策解析接受纯 JSON、代码块围栏与带说明文字的输出，并钳制置信度。</summary>
    [Fact]
    public void ParsesDecisionsFromModelOutput()
    {
        AutoTradeDecision? plain = AutoTradeMath.ParseDecision("{\"action\":\"buy\",\"confidence\":0.8,\"reason\":\"突破阻力\"}");
        Assert.NotNull(plain);
        Assert.Equal("buy", plain.Action);
        Assert.Equal(0.8, plain.Confidence);
        Assert.Equal("突破阻力", plain.Reason);
        AutoTradeDecision? fenced = AutoTradeMath.ParseDecision("```json\n{\"action\":\"hold\",\"confidence\":0.3,\"reason\":\"观望\"}\n```");
        Assert.NotNull(fenced);
        Assert.Equal("hold", fenced.Action);
        AutoTradeDecision? chatty = AutoTradeMath.ParseDecision("我的判断如下：{\"action\":\"SELL\",\"confidence\":1.7,\"reason\":\"跌破支撑\"}，请知悉。");
        Assert.NotNull(chatty);
        Assert.Equal("sell", chatty.Action);
        Assert.Equal(1.0, chatty.Confidence);
    }

    /// <summary>没有合法决策对象时解析返回空：空文本、缺 action、非法动作与坏 JSON。</summary>
    [Fact]
    public void RejectsUnparseableDecisions()
    {
        Assert.Null(AutoTradeMath.ParseDecision(null));
        Assert.Null(AutoTradeMath.ParseDecision(""));
        Assert.Null(AutoTradeMath.ParseDecision("今天建议观望。"));
        Assert.Null(AutoTradeMath.ParseDecision("{\"confidence\":0.5}"));
        Assert.Null(AutoTradeMath.ParseDecision("{\"action\":\"close\",\"confidence\":0.5}"));
        Assert.Null(AutoTradeMath.ParseDecision("{action:buy}"));
    }
}

/// <summary>使用真实 SQLite 验证自动交易配置的校验、调度同步、恢复与运行记录查询。</summary>
public sealed class AutoTradeServiceTests
{
    /// <summary>启用配置会同步写入 Cron 调度记录（六段表达式与函数名正确），列表能解析绑定名称。</summary>
    /// <returns>创建与调度同步验证任务。</returns>
    [Fact]
    public async Task CreatesConfigAndSyncsTicker()
    {
        await using AutoTradeFixture fixture = await AutoTradeFixture.CreateAsync();
        AutoTradeConfig config = await fixture.Service.CreateAsync(
            "alice",
            fixture.ValidInput(enabled: true, cycleMinutes: 15),
            CancellationToken.None);
        Assert.True(config.Id > 0);
        CronTickerEntity ticker = await fixture.Database.Set<CronTickerEntity>().SingleAsync();
        Assert.Equal(config.TickerId, ticker.Id);
        Assert.Equal("AutoTradeJobs", ticker.Function);
        Assert.Equal("0 */15 * * * *", ticker.Expression);
        IReadOnlyList<AutoTradeConfigDto> mine = await fixture.Service.ListAsync("alice", CancellationToken.None);
        Assert.Single(mine);
        Assert.Equal("测试模型商", mine[0].ProviderName);
        Assert.Equal("趋势 Skill", mine[0].SkillName);
        Assert.Equal(["波段策略"], mine[0].StrategyNames);
        Assert.Equal(["H1"], mine[0].Timeframes);
        Assert.Empty(await fixture.Service.ListAsync("bob", CancellationToken.None));
    }

    /// <summary>K 线周期多选会去重并按周期大小规范排序；空列表与未知周期会被拒绝。</summary>
    /// <returns>K 线周期校验验证任务。</returns>
    [Fact]
    public async Task TimeframesAreNormalizedAndValidated()
    {
        await using AutoTradeFixture fixture = await AutoTradeFixture.CreateAsync();
        AutoTradeConfigInputDto multi = fixture.ValidInput();
        multi.Timeframes = ["H4", "m15", "H1", "H1"];
        await fixture.Service.CreateAsync("alice", multi, CancellationToken.None);
        IReadOnlyList<AutoTradeConfigDto> mine = await fixture.Service.ListAsync("alice", CancellationToken.None);
        Assert.Equal(["M15", "H1", "H4"], mine[0].Timeframes);
        AutoTradeConfigInputDto empty = fixture.ValidInput();
        empty.Name = "空周期";
        empty.Timeframes = [];
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", empty, CancellationToken.None));
        AutoTradeConfigInputDto unknown = fixture.ValidInput();
        unknown.Name = "未知周期";
        unknown.Timeframes = ["X9"];
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", unknown, CancellationToken.None));
    }

    /// <summary>未启用的配置不写调度记录；修改为其他周期会重建表达式，改为停用会移除调度记录。</summary>
    /// <returns>调度同步变更验证任务。</returns>
    [Fact]
    public async Task UpdatesTickerWithConfigChanges()
    {
        await using AutoTradeFixture fixture = await AutoTradeFixture.CreateAsync();
        AutoTradeConfig config = await fixture.Service.CreateAsync(
            "alice",
            fixture.ValidInput(enabled: false, cycleMinutes: 60),
            CancellationToken.None);
        Assert.Empty(await fixture.Database.Set<CronTickerEntity>().ToListAsync());
        await fixture.Service.UpdateAsync(
            "alice",
            config.Id,
            fixture.ValidInput(enabled: true, cycleMinutes: 1440),
            CancellationToken.None);
        CronTickerEntity ticker = await fixture.Database.Set<CronTickerEntity>().SingleAsync();
        Assert.Equal("0 0 0 * * *", ticker.Expression);
        await fixture.Service.UpdateAsync(
            "alice",
            config.Id,
            fixture.ValidInput(enabled: false, cycleMinutes: 1440),
            CancellationToken.None);
        Assert.Empty(await fixture.Database.Set<CronTickerEntity>().ToListAsync());
    }

    /// <summary>名称重复、周期不在档位、手数与止损非法、策略为空、绑定他人配置都会被拒绝。</summary>
    /// <returns>参数校验验证任务。</returns>
    [Fact]
    public async Task RejectsInvalidInputs()
    {
        await using AutoTradeFixture fixture = await AutoTradeFixture.CreateAsync();
        await fixture.Service.CreateAsync("alice", fixture.ValidInput(), CancellationToken.None);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", fixture.ValidInput(), CancellationToken.None));
        AutoTradeConfigInputDto badCycle = fixture.ValidInput();
        badCycle.CycleMinutes = 7;
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", badCycle, CancellationToken.None));
        AutoTradeConfigInputDto badLot = fixture.ValidInput();
        badLot.Name = "手数非法";
        badLot.Lot = 0;
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", badLot, CancellationToken.None));
        AutoTradeConfigInputDto badStopLoss = fixture.ValidInput();
        badStopLoss.Name = "止损非法";
        badStopLoss.StopLossDistance = 0;
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", badStopLoss, CancellationToken.None));
        AutoTradeConfigInputDto noStrategy = fixture.ValidInput();
        noStrategy.Name = "无策略";
        noStrategy.StrategyIds = [];
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", noStrategy, CancellationToken.None));
        AutoTradeConfigInputDto foreignProvider = fixture.ValidInput();
        foreignProvider.Name = "他人配置";
        foreignProvider.ProviderId = fixture.BobProviderId;
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(
            "alice", foreignProvider, CancellationToken.None));
    }

    /// <summary>删除配置会同时移除调度记录；恢复会清除自动暂停与连续失败。</summary>
    /// <returns>删除与恢复验证任务。</returns>
    [Fact]
    public async Task DeletesConfigWithTickerAndResumes()
    {
        await using AutoTradeFixture fixture = await AutoTradeFixture.CreateAsync();
        AutoTradeConfig config = await fixture.Service.CreateAsync(
            "alice",
            fixture.ValidInput(enabled: true, cycleMinutes: 30),
            CancellationToken.None);
        config.AutoPaused = true;
        config.ConsecutiveFailures = 3;
        await fixture.Database.SaveChangesAsync();
        Assert.True(await fixture.Service.ResumeAsync("alice", config.Id, CancellationToken.None));
        AutoTradeConfig resumed = await fixture.Database.AutoTradeConfigs.SingleAsync(item => item.Id == config.Id);
        Assert.False(resumed.AutoPaused);
        Assert.Equal(0, resumed.ConsecutiveFailures);
        Assert.True(await fixture.Service.DeleteAsync("alice", config.Id, CancellationToken.None));
        Assert.Empty(await fixture.Database.AutoTradeConfigs.ToListAsync());
        Assert.Empty(await fixture.Database.Set<CronTickerEntity>().ToListAsync());
        Assert.False(await fixture.Service.DeleteAsync("alice", config.Id, CancellationToken.None));
    }

    /// <summary>运行记录按开始时间倒序分页，且只返回本人对应配置的记录。</summary>
    /// <returns>运行记录分页验证任务。</returns>
    [Fact]
    public async Task ListsRunLogsPagedPerConfig()
    {
        await using AutoTradeFixture fixture = await AutoTradeFixture.CreateAsync();
        AutoTradeConfig config = await fixture.Service.CreateAsync(
            "alice",
            fixture.ValidInput(),
            CancellationToken.None);
        var start = new DateTime(2026, 10, 28, 0, 0, 0, DateTimeKind.Utc);
        for (int index = 0; index < 3; index++)
        {
            fixture.Database.AutoTradeRunLogs.Add(new AutoTradeRunLog
            {
                ConfigId = config.Id,
                UserName = "alice",
                StartedUtc = start.AddHours(index),
                Outcome = "hold",
                Reason = $"第 {index} 轮"
            });
        }

        await fixture.Database.SaveChangesAsync();
        AutoTradeRunLogPageDto firstPage = await fixture.Service.ListLogsAsync(
            "alice", config.Id, 1, 2, CancellationToken.None);
        Assert.Equal(3, firstPage.Total);
        Assert.Equal(2, firstPage.Items.Count);
        Assert.Equal("第 2 轮", firstPage.Items[0].Reason);
        AutoTradeRunLogPageDto secondPage = await fixture.Service.ListLogsAsync(
            "alice", config.Id, 2, 2, CancellationToken.None);
        Assert.Single(secondPage.Items);
        Assert.Equal("第 0 轮", secondPage.Items[0].Reason);
        AutoTradeRunLogPageDto foreign = await fixture.Service.ListLogsAsync(
            "bob", config.Id, 1, 10, CancellationToken.None);
        Assert.Equal(0, foreign.Total);
    }
}

/// <summary>自动交易服务测试夹具：内存 SQLite、种子配置与空转的调度器替身。</summary>
internal sealed class AutoTradeFixture : IAsyncDisposable
{
    /// <summary>测试使用的数据库连接，整个夹具生命周期内保持打开。</summary>
    private readonly SqliteConnection connection;

    /// <summary>初始化夹具。</summary>
    /// <param name="connection">已打开的内存数据库连接。</param>
    /// <param name="database">测试数据库上下文。</param>
    /// <param name="service">待验证的自动交易服务。</param>
    private AutoTradeFixture(
        SqliteConnection connection,
        OpenOrdersDbContext database,
        AutoTradeService service)
    {
        this.connection = connection;
        Database = database;
        Service = service;
    }

    /// <summary>测试数据库上下文。</summary>
    public OpenOrdersDbContext Database { get; }

    /// <summary>待验证的自动交易服务。</summary>
    public AutoTradeService Service { get; }

    /// <summary>测试用户的提供商配置编号。</summary>
    public int ProviderId { get; private set; }

    /// <summary>测试用户的 Skill 配置编号。</summary>
    public int SkillId { get; private set; }

    /// <summary>测试用户的交易策略编号。</summary>
    public int StrategyId { get; private set; }

    /// <summary>另一用户的提供商配置编号，用于越权校验。</summary>
    public int BobProviderId { get; private set; }

    /// <summary>创建并初始化测试夹具：建表并写入 alice 与 bob 的种子配置。</summary>
    /// <returns>已初始化的测试夹具。</returns>
    public static async Task<AutoTradeFixture> CreateAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>()
            .UseSqlite(connection)
            .Options;
        var database = new OpenOrdersDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var strategies = new TradingStrategyService(database, TimeProvider.System);
        var service = new AutoTradeService(
            database,
            strategies,
            new TestScheduler(),
            TimeProvider.System,
            NullLogger<AutoTradeService>.Instance);
        var fixture = new AutoTradeFixture(connection, database, service);
        var provider = new AiConfiguration
        {
            UserName = "alice",
            Kind = "provider",
            Name = "测试模型商",
            Model = "test-model",
            Url = "https://fake.example/v1"
        };
        provider.ProviderModels.Add(new AiProviderModel { Name = "test-model" });
        var skill = new AiConfiguration
        {
            UserName = "alice",
            Kind = "skill",
            Name = "趋势 Skill",
            Content = "只做顺势单。",
            Enabled = true
        };
        var bobProvider = new AiConfiguration
        {
            UserName = "bob",
            Kind = "provider",
            Name = "他人模型商",
            Model = "other-model",
            Url = "https://fake.example/v1"
        };
        var strategy = new TradingStrategy
        {
            UserName = "alice",
            Name = "波段策略",
            Description = "",
            Enabled = true,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        database.AddRange(provider, skill, bobProvider, strategy);
        await database.SaveChangesAsync();
        fixture.ProviderId = provider.Id;
        fixture.SkillId = skill.Id;
        fixture.StrategyId = strategy.Id;
        fixture.BobProviderId = bobProvider.Id;
        return fixture;
    }

    /// <summary>生成一份合法的表单输入，可按需覆盖启用状态与周期。</summary>
    /// <param name="enabled">是否启用调度。</param>
    /// <param name="cycleMinutes">运行周期（分钟）。</param>
    /// <returns>合法的自动交易配置输入。</returns>
    public AutoTradeConfigInputDto ValidInput(bool enabled = true, int cycleMinutes = 60)
    {
        return new AutoTradeConfigInputDto
        {
            Name = "黄金自动",
            Enabled = enabled,
            Symbol = "XAUUSD",
            ProviderId = ProviderId,
            ModelName = "",
            SkillId = SkillId,
            CycleMinutes = cycleMinutes,
            Timeframes = ["H1"],
            Lot = 0.01m,
            StopLossDistance = 5m,
            TakeProfitDistance = 10m,
            ConfidenceThreshold = 0.6,
            StrategyIds = [StrategyId]
        };
    }

    /// <summary>释放数据库连接。</summary>
    /// <returns>异步释放任务。</returns>
    public async ValueTask DisposeAsync()
    {
        await Database.DisposeAsync();
        await connection.DisposeAsync();
    }

    /// <summary>空转的 TickerQ 调度器替身：只记录唤醒，不启动真实后台线程。</summary>
    private sealed class TestScheduler : ITickerQHostScheduler
    {
        /// <summary>测试中调度器视为就绪。</summary>
        public bool IsRunning => true;

        /// <summary>模拟启动。</summary>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>已完成任务。</returns>
        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        /// <summary>模拟停止。</summary>
        /// <param name="cancellationToken">测试取消标记。</param>
        /// <returns>已完成任务。</returns>
        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        /// <summary>忽略按时间唤醒请求。</summary>
        /// <param name="dateTime">可选的下一次调度时间。</param>
        public void RestartIfNeeded(DateTime? dateTime)
        {
        }

        /// <summary>忽略调度重扫请求。</summary>
        public void Restart()
        {
        }
    }
}

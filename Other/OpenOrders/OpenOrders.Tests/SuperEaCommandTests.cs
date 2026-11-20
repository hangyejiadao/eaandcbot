using OpenOrders.Application.SuperEa;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 SuperEa 手动命令与画线获取的白名单请求构造：路由文本与 WinForm 经 StringConsts 发送的文本一致，白名单外命令与非法参数被拒绝。</summary>
public sealed class SuperEaCommandTests
{
    /// <summary>验证无参数命令（买入、卖出、三类全部平仓）直接映射为 EA 路由。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public Task PlainCommandsMapToRoutes()
    {
        Assert.True(SuperEaCommands.TryBuildCommandRequest("buy", null, out string buy, out _));
        Assert.Equal("/api/Buy", buy);
        Assert.True(SuperEaCommands.TryBuildCommandRequest("sell", null, out string sell, out _));
        Assert.Equal("/api/Sell", sell);
        Assert.True(SuperEaCommands.TryBuildCommandRequest("closeAllBuy", null, out string closeBuy, out _));
        Assert.Equal("/api/CloseAllBuyOrder", closeBuy);
        Assert.True(SuperEaCommands.TryBuildCommandRequest("closeAllSell", null, out string closeSell, out _));
        Assert.Equal("/api/CloseAllSellOrder", closeSell);
        Assert.True(SuperEaCommands.TryBuildCommandRequest("closeAll", null, out string closeAll, out _));
        Assert.Equal("/api/CloseAllOrder", closeAll);
        return Task.CompletedTask;
    }

    /// <summary>验证带数值参数的命令（挂单买入、挂单卖出、统一止盈）把参数以不变区域性格式拼接到路由之后。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public Task NumericCommandsAppendInvariantArgument()
    {
        Assert.True(SuperEaCommands.TryBuildCommandRequest("guaBuy", "3850.5", out string guaBuy, out _));
        Assert.Equal("/api/GuaBuy?3850.5", guaBuy);
        Assert.True(SuperEaCommands.TryBuildCommandRequest("guaSell", "3800", out string guaSell, out _));
        Assert.Equal("/api/GuaSell?3800", guaSell);
        Assert.True(SuperEaCommands.TryBuildCommandRequest("setAllTp", "1500", out string setAllTp, out _));
        Assert.Equal("/api/SetAllTp?1500", setAllTp);
        return Task.CompletedTask;
    }

    /// <summary>验证数值参数缺失、非数值与白名单外命令都被拒绝且不产生请求文本。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public Task InvalidCommandsAreRejected()
    {
        Assert.False(SuperEaCommands.TryBuildCommandRequest("guaBuy", null, out string missing, out _));
        Assert.Equal("", missing);
        Assert.False(SuperEaCommands.TryBuildCommandRequest("guaBuy", "abc", out string notNumber, out _));
        Assert.Equal("", notNumber);
        Assert.False(SuperEaCommands.TryBuildCommandRequest("setAllTp", "NaN", out string notFinite, out _));
        Assert.Equal("", notFinite);
        Assert.False(SuperEaCommands.TryBuildCommandRequest("/api/Buy", null, out string rawRoute, out _));
        Assert.Equal("", rawRoute);
        Assert.False(SuperEaCommands.TryBuildCommandRequest("", null, out string empty, out _));
        Assert.Equal("", empty);
        return Task.CompletedTask;
    }

    /// <summary>验证画线获取请求为路由加与 WinForm 的 LineDto 同形的 StrategyId JSON。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public Task LineRequestsCarryStrategyIdJson()
    {
        Assert.True(SuperEaCommands.TryBuildLineRequest("upBreak", 123, out string upBreak, out _));
        Assert.Equal("/api/UpBreak?{\"StrategyId\":\"123\"}", upBreak);
        Assert.True(SuperEaCommands.TryBuildLineRequest("downVirtualTrendBuy", 456, out string trendBuy, out _));
        Assert.Equal("/api/DownVirtualBreakTrendLineBuy?{\"StrategyId\":\"456\"}", trendBuy);
        return Task.CompletedTask;
    }

    /// <summary>验证画线获取在类型不支持或策略编号不合法时被拒绝。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public Task InvalidLineRequestsAreRejected()
    {
        Assert.False(SuperEaCommands.TryBuildLineRequest("unknown", 123, out string unknown, out _));
        Assert.Equal("", unknown);
        Assert.False(SuperEaCommands.TryBuildLineRequest("upBreak", 0, out string zeroId, out _));
        Assert.Equal("", zeroId);
        return Task.CompletedTask;
    }

    /// <summary>验证批量止盈止损请求为路由加 JSON 参数：止损与止盈都填写时两项都出现，只填止盈时止损不出现在 JSON 中（EA 保持原值）。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public Task BatchTpSlRequestsCarryJsonPayload()
    {
        Assert.True(SuperEaCommands.TryBuildBatchTpSlRequest("XAUUSD", "buy", 3700.5, 3900, out string both, out _));
        Assert.Equal("/api/SetBatchTpSl?{\"Symbol\":\"XAUUSD\",\"Direction\":\"buy\",\"StopLossPrice\":3700.5,\"TakeProfitPrice\":3900}", both);
        Assert.True(SuperEaCommands.TryBuildBatchTpSlRequest("XAUUSD", "sell", null, 3850.25, out string tpOnly, out _));
        Assert.Equal("/api/SetBatchTpSl?{\"Symbol\":\"XAUUSD\",\"Direction\":\"sell\",\"TakeProfitPrice\":3850.25}", tpOnly);
        return Task.CompletedTask;
    }

    /// <summary>验证批量止盈止损在品种为空或含非法字符、方向不支持、止损与止盈都未填写、价格为零或非有限数值时被拒绝且不产生请求文本。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public Task InvalidBatchTpSlRequestsAreRejected()
    {
        Assert.False(SuperEaCommands.TryBuildBatchTpSlRequest("", "buy", 3700, 3900, out string emptySymbol, out _));
        Assert.Equal("", emptySymbol);
        Assert.False(SuperEaCommands.TryBuildBatchTpSlRequest("XAU USD", "buy", 3700, 3900, out string badSymbol, out _));
        Assert.Equal("", badSymbol);
        Assert.False(SuperEaCommands.TryBuildBatchTpSlRequest("XAUUSD", "long", 3700, 3900, out string badDirection, out _));
        Assert.Equal("", badDirection);
        Assert.False(SuperEaCommands.TryBuildBatchTpSlRequest("XAUUSD", "buy", null, null, out string noPrice, out _));
        Assert.Equal("", noPrice);
        Assert.False(SuperEaCommands.TryBuildBatchTpSlRequest("XAUUSD", "buy", 0, null, out string zeroPrice, out _));
        Assert.Equal("", zeroPrice);
        Assert.False(SuperEaCommands.TryBuildBatchTpSlRequest("XAUUSD", "buy", double.NaN, null, out string nanPrice, out _));
        Assert.Equal("", nanPrice);
        return Task.CompletedTask;
    }
}

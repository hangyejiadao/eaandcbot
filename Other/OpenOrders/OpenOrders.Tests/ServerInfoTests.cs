using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证服务器信息服务的 CPU 使用率换算：空闲占比、边界与非法增量。</summary>
public sealed class ServerInfoTests
{
    /// <summary>空闲增量占总增量四分之一时，使用率应为 75%。</summary>
    [Fact]
    public void ComputeUsagePercent_QuarterIdle_Returns75()
    {
        double? usage = ServerInfoService.ComputeUsagePercent(250, 1000);
        Assert.Equal(75.0, usage);
    }

    /// <summary>全部空闲时使用率应为 0%。</summary>
    [Fact]
    public void ComputeUsagePercent_AllIdle_Returns0()
    {
        double? usage = ServerInfoService.ComputeUsagePercent(1000, 1000);
        Assert.Equal(0.0, usage);
    }

    /// <summary>总增量不为正时应返回空（采样无效）。</summary>
    [Fact]
    public void ComputeUsagePercent_ZeroTotal_ReturnsNull()
    {
        double? usage = ServerInfoService.ComputeUsagePercent(0, 0);
        Assert.Null(usage);
    }
}

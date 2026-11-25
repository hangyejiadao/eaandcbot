using OpenOrders.Logging;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>
/// 验证磁盘监控的使用率计算和告警阈值判断。
/// </summary>
public sealed class DiskMonitorTests
{
    /// <summary>
    /// 验证使用率按已用空间占总容量的比例计算，并保留一位小数。
    /// </summary>
    [Fact]
    public void CalculatesUsagePercentFromTotalAndAvailable()
    {
        double percent = DiskUsageSnapshot.CalculateUsagePercent(1000, 155);

        Assert.Equal(84.5, percent);
    }

    /// <summary>
    /// 验证总容量无效时使用率为 0，不会误触发告警。
    /// </summary>
    [Fact]
    public void ReturnsZeroWhenTotalIsInvalid()
    {
        double percent = DiskUsageSnapshot.CalculateUsagePercent(0, 0);

        Assert.Equal(0, percent);
    }

    /// <summary>
    /// 验证可用空间异常大于总容量时使用率被钳制为 0。
    /// </summary>
    [Fact]
    public void ClampsUsagePercentAtZero()
    {
        double percent = DiskUsageSnapshot.CalculateUsagePercent(1000, 1500);

        Assert.Equal(0, percent);
    }

    /// <summary>
    /// 验证使用率恰好达到阈值时判定为超限，低于阈值时不超限。
    /// </summary>
    [Fact]
    public void ThresholdIsInclusive()
    {
        var atThreshold = new DiskUsageSnapshot
        {
            TotalBytes = 1000,
            AvailableBytes = 150,
            UsagePercent = DiskUsageSnapshot.CalculateUsagePercent(1000, 150)
        };
        var belowThreshold = new DiskUsageSnapshot
        {
            TotalBytes = 1000,
            AvailableBytes = 151,
            UsagePercent = DiskUsageSnapshot.CalculateUsagePercent(1000, 151)
        };

        Assert.True(atThreshold.IsOverThreshold(DiskMonitorService.DefaultThresholdPercent));
        Assert.False(belowThreshold.IsOverThreshold(DiskMonitorService.DefaultThresholdPercent));
    }
}

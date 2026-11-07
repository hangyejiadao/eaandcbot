using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证授权闸门状态的推导：有效期内放行、过期 3 天内为免费期、超过 3 天锁定、无授权记录或无到期缓存视为无授权。</summary>
public sealed class LicenseGateTests
{
    /// <summary>构造一个只关心剩余天数的授权状态视图。</summary>
    /// <param name="hasLicense">是否已有授权记录。</param>
    /// <param name="remainingDays">剩余天数，可为负数或空。</param>
    /// <returns>用于断言闸门状态的状态视图。</returns>
    private static LicenseStatusView BuildView(bool hasLicense, int? remainingDays)
    {
        return new LicenseStatusView(
            hasLicense,
            "测试应用",
            "13",
            new DateTime(2026, 1, 1),
            new DateTime(2027, 1, 1),
            remainingDays,
            remainingDays is < 0,
            DateTime.UtcNow,
            true,
            "授权有效",
            null);
    }

    /// <summary>没有授权记录时闸门为无授权状态。</summary>
    [Fact]
    public void NoRecordIsNoLicense()
    {
        LicenseStatusView view = BuildView(false, null);
        Assert.Equal(LicenseGateState.NoLicense, view.GateState);
        Assert.Null(view.GraceDaysRemaining);
    }

    /// <summary>有授权记录但没有到期缓存时闸门为无授权状态。</summary>
    [Fact]
    public void RecordWithoutExpiryIsNoLicense()
    {
        LicenseStatusView view = BuildView(true, null);
        Assert.Equal(LicenseGateState.NoLicense, view.GateState);
    }

    /// <summary>未过期（含到期当天）时闸门为有效状态。</summary>
    /// <param name="remainingDays">剩余天数。</param>
    [Theory]
    [InlineData(365)]
    [InlineData(1)]
    [InlineData(0)]
    public void UnexpiredIsValid(int remainingDays)
    {
        LicenseStatusView view = BuildView(true, remainingDays);
        Assert.Equal(LicenseGateState.Valid, view.GateState);
        Assert.Null(view.GraceDaysRemaining);
    }

    /// <summary>过期 1 至 3 天时处于免费期，免费期剩余天数含今天（过期第 3 天剩 0 天）。</summary>
    /// <param name="remainingDays">剩余天数（负数）。</param>
    /// <param name="expectedGraceDays">期望的免费期剩余天数。</param>
    [Theory]
    [InlineData(-1, 2)]
    [InlineData(-2, 1)]
    [InlineData(-3, 0)]
    public void ExpiredWithinThreeDaysIsGrace(int remainingDays, int expectedGraceDays)
    {
        LicenseStatusView view = BuildView(true, remainingDays);
        Assert.Equal(LicenseGateState.Grace, view.GateState);
        Assert.Equal(expectedGraceDays, view.GraceDaysRemaining);
    }

    /// <summary>过期超过 3 天时闸门锁定。</summary>
    /// <param name="remainingDays">剩余天数（负数）。</param>
    [Theory]
    [InlineData(-4)]
    [InlineData(-30)]
    public void ExpiredBeyondThreeDaysIsLocked(int remainingDays)
    {
        LicenseStatusView view = BuildView(true, remainingDays);
        Assert.Equal(LicenseGateState.Locked, view.GateState);
        Assert.Null(view.GraceDaysRemaining);
    }
}

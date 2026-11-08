using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证授权闸门状态的推导：有效期内放行、过期立即锁定（不设缓冲期）、无授权记录或无到期缓存视为无授权。</summary>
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
    }

    /// <summary>只要过期（哪怕只过期 1 天）闸门立即锁定，不设缓冲期。</summary>
    /// <param name="remainingDays">剩余天数（负数）。</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(-2)]
    [InlineData(-3)]
    [InlineData(-4)]
    [InlineData(-30)]
    public void ExpiredIsLockedImmediately(int remainingDays)
    {
        LicenseStatusView view = BuildView(true, remainingDays);
        Assert.Equal(LicenseGateState.Locked, view.GateState);
    }
}

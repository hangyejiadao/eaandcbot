using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证价格提醒触发判定的方向语义：高于型在现价达到或越过目标价时触发，低于型相反，未知方向永不触发。</summary>
public sealed class PriceAlertEvaluatorTests
{
    /// <summary>高于型提醒：现价等于或高于目标价触发，低于目标价不触发。</summary>
    [Fact]
    public void AboveTriggersAtOrOverTarget()
    {
        Assert.True(PriceAlertEvaluator.ShouldTrigger("Above", 4100m, 4100m));
        Assert.True(PriceAlertEvaluator.ShouldTrigger("Above", 4100.5m, 4100m));
        Assert.False(PriceAlertEvaluator.ShouldTrigger("Above", 4099.9m, 4100m));
    }

    /// <summary>低于型提醒：现价等于或低于目标价触发，高于目标价不触发。</summary>
    [Fact]
    public void BelowTriggersAtOrUnderTarget()
    {
        Assert.True(PriceAlertEvaluator.ShouldTrigger("Below", 4000m, 4000m));
        Assert.True(PriceAlertEvaluator.ShouldTrigger("Below", 3999.5m, 4000m));
        Assert.False(PriceAlertEvaluator.ShouldTrigger("Below", 4000.1m, 4000m));
    }

    /// <summary>方向不区分大小写；未知方向永不触发，避免脏数据误报。</summary>
    [Fact]
    public void ConditionIsCaseInsensitiveAndUnknownNeverTriggers()
    {
        Assert.True(PriceAlertEvaluator.ShouldTrigger("above", 2m, 1m));
        Assert.True(PriceAlertEvaluator.ShouldTrigger("BELOW", 1m, 2m));
        Assert.False(PriceAlertEvaluator.ShouldTrigger("Sideways", 999m, 1m));
        Assert.False(PriceAlertEvaluator.ShouldTrigger("", 999m, 1m));
    }
}

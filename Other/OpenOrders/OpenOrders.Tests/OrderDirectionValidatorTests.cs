using System.Text.Json.Nodes;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证下单方向校验纯函数与报价解析：止损/止盈落在错误一侧时必须给出中文拒绝原因，方向正确或未设置时放行。</summary>
public sealed class OrderDirectionValidatorTests
{
    /// <summary>卖单止损低于卖价（复刻 XAUAUD 止损 4888、现价 5772.68/5773.20 的失败单）必须被拒绝且原因包含关键数值。</summary>
    [Fact]
    public void SellStopBelowAskIsRejected()
    {
        string? error = OrderDirectionValidator.ValidateMarketOrder(false, "XAUAUD", 4888, 0, 5772.68, 5773.2);
        Assert.NotNull(error);
        Assert.Contains("卖单止损", error);
        Assert.Contains("4888", error);
        Assert.Contains("5773.2", error);
    }

    /// <summary>卖单止损高于卖价时放行。</summary>
    [Fact]
    public void SellStopAboveAskPasses()
    {
        string? error = OrderDirectionValidator.ValidateMarketOrder(false, "XAUAUD", 5850, 0, 5772.68, 5773.2);
        Assert.Null(error);
    }

    /// <summary>买单止损低于买价时放行。</summary>
    [Fact]
    public void BuyStopBelowBidPasses()
    {
        string? error = OrderDirectionValidator.ValidateMarketOrder(true, "XAUUSD", 4000, 0, 4052.34, 4052.87);
        Assert.Null(error);
    }

    /// <summary>买单止损高于买价时必须被拒绝。</summary>
    [Fact]
    public void BuyStopAboveBidIsRejected()
    {
        string? error = OrderDirectionValidator.ValidateMarketOrder(true, "XAUUSD", 4100, 0, 4052.34, 4052.87);
        Assert.NotNull(error);
        Assert.Contains("买单止损", error);
    }

    /// <summary>止损等于边界价格时方向不成立，买卖两侧都必须拒绝。</summary>
    [Fact]
    public void StopExactlyAtBoundaryIsRejected()
    {
        Assert.NotNull(OrderDirectionValidator.ValidateMarketOrder(true, "XAUUSD", 4052.34, 0, 4052.34, 4052.87));
        Assert.NotNull(OrderDirectionValidator.ValidateMarketOrder(false, "XAUUSD", 4052.87, 0, 4052.34, 4052.87));
    }

    /// <summary>止损为 0 表示不设置止损，任意方向都跳过校验放行。</summary>
    [Fact]
    public void ZeroStopSkipsValidation()
    {
        Assert.Null(OrderDirectionValidator.ValidateMarketOrder(true, "XAUUSD", 0, 0, 4052.34, 4052.87));
        Assert.Null(OrderDirectionValidator.ValidateMarketOrder(false, "XAUUSD", 0, 0, 4052.34, 4052.87));
    }

    /// <summary>买单止盈必须高于卖价，卖单止盈必须低于买价，落在错误一侧时拒绝。</summary>
    [Fact]
    public void TakeProfitDirectionIsValidated()
    {
        Assert.Null(OrderDirectionValidator.ValidateMarketOrder(true, "XAUUSD", 0, 4100, 4052.34, 4052.87));
        Assert.NotNull(OrderDirectionValidator.ValidateMarketOrder(true, "XAUUSD", 0, 4000, 4052.34, 4052.87));
        Assert.Null(OrderDirectionValidator.ValidateMarketOrder(false, "XAUUSD", 0, 4000, 4052.34, 4052.87));
        Assert.NotNull(OrderDirectionValidator.ValidateMarketOrder(false, "XAUUSD", 0, 4100, 4052.34, 4052.87));
    }

    /// <summary>止损与止盈同时给出时，任一方向错误都拒绝；两者都正确时放行。</summary>
    [Fact]
    public void CombinedStopAndTakeProfitAreValidated()
    {
        Assert.Null(OrderDirectionValidator.ValidateMarketOrder(false, "XAUUSD", 4100, 4000, 4052.34, 4052.87));
        Assert.NotNull(OrderDirectionValidator.ValidateMarketOrder(false, "XAUUSD", 4100, 4100, 4052.34, 4052.87));
        Assert.NotNull(OrderDirectionValidator.ValidateMarketOrder(true, "XAUUSD", 4100, 4100, 4052.34, 4052.87));
    }

    /// <summary>挂单止损按挂单价校验：买入挂单止损必须低于挂单价，卖出挂单止损必须高于挂单价。</summary>
    [Fact]
    public void PendingStopIsValidatedAgainstPendingPrice()
    {
        Assert.Null(OrderDirectionValidator.ValidatePendingOrder(true, "XAUUSD", 4000, 4050));
        Assert.NotNull(OrderDirectionValidator.ValidatePendingOrder(true, "XAUUSD", 4100, 4050));
        Assert.Null(OrderDirectionValidator.ValidatePendingOrder(false, "XAUUSD", 4100, 4050));
        Assert.NotNull(OrderDirectionValidator.ValidatePendingOrder(false, "XAUUSD", 4000, 4050));
        Assert.Null(OrderDirectionValidator.ValidatePendingOrder(false, "XAUUSD", 0, 4050));
    }

    /// <summary>报价解析能从品种数组中取出目标品种的买卖价，品种名不区分大小写。</summary>
    [Fact]
    public void ParseQuoteReadsBidAndAsk()
    {
        JsonNode payload = JsonNode.Parse("""{"symbols":[{"symbol":"EURUSD","bid":1.085,"ask":1.086},{"symbol":"XAUAUD","bid":5772.68,"ask":5773.2}]}""")!;
        SymbolQuoteDto? quote = Mt5SymbolCatalogService.ParseQuote(payload, "xauaud");
        Assert.NotNull(quote);
        Assert.Equal("XAUAUD", quote.Symbol);
        Assert.Equal(5772.68, quote.Bid);
        Assert.Equal(5773.2, quote.Ask);
    }

    /// <summary>报价解析在品种缺失、买卖价无效或载荷没有品种数组时返回空，调用方据此放行。</summary>
    [Fact]
    public void ParseQuoteReturnsNullWhenUnavailable()
    {
        JsonNode missing = JsonNode.Parse("""{"symbols":[{"symbol":"EURUSD","bid":1.085,"ask":1.086}]}""")!;
        Assert.Null(Mt5SymbolCatalogService.ParseQuote(missing, "XAUAUD"));
        JsonNode invalid = JsonNode.Parse("""{"symbols":[{"symbol":"XAUAUD","bid":0,"ask":0}]}""")!;
        Assert.Null(Mt5SymbolCatalogService.ParseQuote(invalid, "XAUAUD"));
        JsonNode empty = JsonNode.Parse("""{}""")!;
        Assert.Null(Mt5SymbolCatalogService.ParseQuote(empty, "XAUAUD"));
    }
}

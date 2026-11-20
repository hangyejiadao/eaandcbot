using System.Text.Json.Serialization;

namespace cAlgo.Robots.AgentSignalBot;

/// <summary>
/// 智能体返回的交易信号，字段与 OpenAI Structured Output 的 JSON Schema 一一对应。
/// </summary>
public sealed class TradingSignal
{
    /// <summary>
    /// 交易方向，取值 BUY / SELL / NONE；NONE 表示没有交易建议。
    /// </summary>
    [JsonPropertyName("direction")]
    public string Direction { get; set; }

    /// <summary>
    /// 信号置信度，取值范围 0 到 1。
    /// </summary>
    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    /// <summary>
    /// 建议止损价；无建议时可为空值。
    /// </summary>
    [JsonPropertyName("stop_loss")]
    public double? StopLoss { get; set; }

    /// <summary>
    /// 建议止盈价；无建议时可为空值。
    /// </summary>
    [JsonPropertyName("take_profit")]
    public double? TakeProfit { get; set; }

    /// <summary>
    /// 智能体给出的分析理由，仅用于日志与审计。
    /// </summary>
    [JsonPropertyName("reason")]
    public string Reason { get; set; }

    /// <summary>
    /// 判断信号是否为有效方向（BUY 或 SELL）。
    /// </summary>
    /// <returns>方向为 BUY 或 SELL 时返回 true。</returns>
    public bool HasTradableDirection()
    {
        return string.Equals(Direction, "BUY", System.StringComparison.Ordinal)
            || string.Equals(Direction, "SELL", System.StringComparison.Ordinal);
    }
}
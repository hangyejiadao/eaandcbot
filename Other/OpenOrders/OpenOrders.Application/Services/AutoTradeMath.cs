using System.Text.Json;

namespace OpenOrders.Application.Services;

/// <summary>模型给出的一条结构化交易决策：动作、置信度与理由；仓位和止盈止损由配置决定，不由模型给出。</summary>
/// <param name="Action">决策动作，只允许 buy、sell 或 hold。</param>
/// <param name="Confidence">模型自报置信度（0 到 1）。</param>
/// <param name="Reason">决策理由，最多保留 500 个字符。</param>
public sealed record AutoTradeDecision(string Action, double Confidence, string Reason);

/// <summary>自动交易的纯计算助手：运行周期到 Cron 表达式的换算、止盈止损价推导、模型决策 JSON 的解析。</summary>
public static class AutoTradeMath
{
    /// <summary>允许的运行周期档位（分钟）：能整除一小时或整除一天，保证 Cron 表达式节奏均匀。</summary>
    public static readonly IReadOnlyList<int> AllowedCycleMinutes = [5, 15, 30, 60, 120, 240, 360, 720, 1440];

    /// <summary>允许选择的 K 线周期（按时长从小到大），与 MT5 MCP 的 timeframe 参数取值一致。</summary>
    public static readonly IReadOnlyList<string> AllowedTimeframes = ["M1", "M5", "M15", "M30", "H1", "H4", "D1", "W1"];

    /// <summary>把 K 线周期换算为分钟数，用于按周期推算历史拉取窗口。</summary>
    /// <param name="timeframe">K 线周期代码。</param>
    /// <returns>周期分钟数；未知周期返回 60。</returns>
    public static int TimeframeMinutes(string timeframe)
    {
        return timeframe switch
        {
            "M1" => 1,
            "M5" => 5,
            "M15" => 15,
            "M30" => 30,
            "H1" => 60,
            "H4" => 240,
            "D1" => 1440,
            "W1" => 10080,
            _ => 60
        };
    }

    /// <summary>规范化用户选择的 K 线周期：去空白、转大写、去重，并按允许列表的顺序排列。</summary>
    /// <param name="selected">用户选择的周期代码集合。</param>
    /// <returns>规范化后的周期列表；为空或包含不允许的周期时返回空（表示校验不通过）。</returns>
    public static IReadOnlyList<string> NormalizeTimeframes(IEnumerable<string>? selected)
    {
        if (selected == null)
        {
            return [];
        }

        var chosen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string item in selected)
        {
            string code = (item ?? "").Trim().ToUpperInvariant();
            if (!AllowedTimeframes.Contains(code))
            {
                return [];
            }

            chosen.Add(code);
        }

        if (chosen.Count == 0)
        {
            return [];
        }

        return AllowedTimeframes.Where(chosen.Contains).ToArray();
    }

    /// <summary>解析配置中保存的 K 线周期 JSON 数组；内容缺失或损坏时回退为仅 H1。</summary>
    /// <param name="json">K 线周期 JSON 文本。</param>
    /// <returns>周期列表，至少包含 H1。</returns>
    public static IReadOnlyList<string> ParseTimeframes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return ["H1"];
        }

        try
        {
            List<string>? parsed = JsonSerializer.Deserialize<List<string>>(json);
            IReadOnlyList<string> normalized = NormalizeTimeframes(parsed);
            return normalized.Count > 0 ? normalized : ["H1"];
        }
        catch (JsonException)
        {
            return ["H1"];
        }
    }

    /// <summary>把运行周期分钟数换算为五段 Cron 表达式（分 时 日 月 周）。</summary>
    /// <param name="cycleMinutes">运行周期（分钟），必须是预设档位之一。</param>
    /// <returns>Cron 表达式；不在档位内时返回空。</returns>
    public static string? ToCronExpression(int cycleMinutes)
    {
        return cycleMinutes switch
        {
            5 => "*/5 * * * *",
            15 => "*/15 * * * *",
            30 => "*/30 * * * *",
            60 => "0 * * * *",
            120 => "0 */2 * * *",
            240 => "0 */4 * * *",
            360 => "0 */6 * * *",
            720 => "0 */12 * * *",
            1440 => "0 0 * * *",
            _ => null
        };
    }

    /// <summary>按报价与配置的止盈止损距离推导入场参考价和止损、止盈绝对价格。</summary>
    /// <param name="isBuy">true 为做多，false 为做空。</param>
    /// <param name="bid">当前买价（卖方出价）。</param>
    /// <param name="ask">当前卖价（买方出价）。</param>
    /// <param name="stopLossDistance">止损距离（价格单位），必须大于 0。</param>
    /// <param name="takeProfitDistance">止盈距离（价格单位）；0 表示不设置止盈，返回的止盈价为 0。</param>
    /// <returns>入场参考价（多单取 ask、空单取 bid）、止损价与止盈价。</returns>
    public static (double Entry, double StopLoss, double TakeProfit) ComputePrices(
        bool isBuy,
        double bid,
        double ask,
        decimal stopLossDistance,
        decimal takeProfitDistance)
    {
        double entry = isBuy ? ask : bid;
        double stopLoss = isBuy
            ? entry - (double)stopLossDistance
            : entry + (double)stopLossDistance;
        double takeProfit = takeProfitDistance > 0
            ? isBuy
                ? entry + (double)takeProfitDistance
                : entry - (double)takeProfitDistance
            : 0;
        return (entry, stopLoss, takeProfit);
    }

    /// <summary>从模型原始输出中提取决策 JSON 并解析；容忍代码块围栏和 JSON 前后的说明文字。</summary>
    /// <param name="rawOutput">模型返回的原始文本。</param>
    /// <returns>解析出的决策；文本中没有合法决策对象时返回空。</returns>
    public static AutoTradeDecision? ParseDecision(string? rawOutput)
    {
        if (string.IsNullOrWhiteSpace(rawOutput))
        {
            return null;
        }

        int start = rawOutput.IndexOf('{');
        int end = rawOutput.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        string json = rawOutput[start..(end + 1)];
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!root.TryGetProperty("action", out JsonElement actionElement)
                || actionElement.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            string action = (actionElement.GetString() ?? "").Trim().ToLowerInvariant();
            if (action is not ("buy" or "sell" or "hold"))
            {
                return null;
            }

            double confidence = 0;
            if (root.TryGetProperty("confidence", out JsonElement confidenceElement)
                && confidenceElement.ValueKind == JsonValueKind.Number)
            {
                confidence = confidenceElement.GetDouble();
            }

            confidence = Math.Clamp(confidence, 0, 1);
            string reason = "";
            if (root.TryGetProperty("reason", out JsonElement reasonElement)
                && reasonElement.ValueKind == JsonValueKind.String)
            {
                reason = (reasonElement.GetString() ?? "").Trim();
            }

            if (reason.Length > 500)
            {
                reason = reason[..500];
            }

            return new AutoTradeDecision(action, confidence, reason);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

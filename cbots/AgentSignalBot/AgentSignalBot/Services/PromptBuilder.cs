using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace cAlgo.Robots.AgentSignalBot;

/// <summary>
/// 单根 K 线的简略快照，用于组装提示词。
/// </summary>
public sealed class BarSnapshot
{
    /// <summary>
    /// K 线开盘时间（UTC）。
    /// </summary>
    public DateTime OpenTime { get; set; }

    /// <summary>
    /// 开盘价。
    /// </summary>
    public double Open { get; set; }

    /// <summary>
    /// 最高价。
    /// </summary>
    public double High { get; set; }

    /// <summary>
    /// 最低价。
    /// </summary>
    public double Low { get; set; }

    /// <summary>
    /// 收盘价。
    /// </summary>
    public double Close { get; set; }

    /// <summary>
    /// 成交量，部分品种可能为零。
    /// </summary>
    public long Volume { get; set; }
}

/// <summary>
/// 某个周期的 K 线快照集合。
/// </summary>
public sealed class TimeframeSnapshot
{
    /// <summary>
    /// 周期名称，例如 H1 / H4 / D1。
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// 该周期的 K 线列表。
    /// </summary>
    public List<BarSnapshot> Bars { get; set; }
}

/// <summary>
/// 多周期行情快照，供提示词构造使用。
/// </summary>
public sealed class MarketSnapshot
{
    /// <summary>
    /// 品种名称。
    /// </summary>
    public string SymbolName { get; set; }

    /// <summary>
    /// 纳入分析的各周期快照。
    /// </summary>
    public List<TimeframeSnapshot> Timeframes { get; set; }
}

/// <summary>
/// 负责将多周期行情与约束组装成量化提示词。
/// </summary>
public static class PromptBuilder
{
    /// <summary>
    /// 默认策略指令，作为策略提示词参数留空时的回退值。
    /// </summary>
    public const string DefaultStrategy =
        "你是专业的量化交易分析助手。你将收到某交易品种的多周期行情快照（1H、4H、D1）。" +
        "请结合趋势、结构、支撑阻力与形态做技术分析。";

    /// <summary>
    /// 固定的返回格式指令，始终追加在策略之后，不随参数变化，保证返回值可解析。
    /// </summary>
    public const string FormatInstructions =
        "只输出符合指定 JSON Schema 的 JSON，不要输出任何多余文字。" +
        "direction 只能取 BUY、SELL 或 NONE。当没有清晰信号或方向不明时，必须返回 NONE。" +
        "confidence 为 0 到 1 之间的数字，表示对方向判断的把握。" +
        "stop_loss 与 take_profit 必须是该品种的价格数值；如果无法给出合理止损或止盈，请返回 0。" +
        "reason 用一句话说明判断依据。";

    /// <summary>
    /// 生成系统级指令：策略部分 + 固定返回格式部分。
    /// </summary>
    /// <param name="strategyPrompt">用户配置的策略提示词；留空时使用 <see cref="DefaultStrategy"/>。</param>
    /// <returns>系统级指令文本。</returns>
    public static string BuildInstructions(string strategyPrompt)
    {
        var strategy = string.IsNullOrWhiteSpace(strategyPrompt)
            ? DefaultStrategy
            : strategyPrompt.Trim();

        return strategy + Environment.NewLine + Environment.NewLine + FormatInstructions;
    }

    /// <summary>
    /// 生成用户输入，即多周期行情快照文本。
    /// </summary>
    /// <param name="snapshot">多周期行情快照。</param>
    /// <returns>可发送给模型的输入文本。</returns>
    public static string BuildUserInput(MarketSnapshot snapshot)
    {
        if (snapshot is null)
        {
            throw new ArgumentNullException(nameof(snapshot));
        }

        var builder = new StringBuilder();
        builder.AppendLine("请分析以下行情。");
        builder.AppendLine("品种: " + snapshot.SymbolName);
        builder.AppendLine("周期: " + string.Join(" / ", snapshot.Timeframes.ConvertAll(t => t.Name)));

        foreach (var timeframe in snapshot.Timeframes)
        {
            builder.AppendLine();
            builder.AppendLine("==== " + timeframe.Name + " (最近 " + timeframe.Bars.Count + " 根已收盘K线) ====");
            builder.AppendLine("时间(UTC), 开盘, 最高, 最低, 收盘, 成交量");
            foreach (var bar in timeframe.Bars)
            {
                builder.AppendLine(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "{0:yyyy-MM-dd HH:mm}, {1}, {2}, {3}, {4}, {5}",
                        bar.OpenTime,
                        FormatPrice(bar.Open),
                        FormatPrice(bar.High),
                        FormatPrice(bar.Low),
                        FormatPrice(bar.Close),
                        bar.Volume));
            }
        }

        builder.AppendLine();
        builder.AppendLine("请只返回 JSON，格式为：");
        builder.AppendLine("{\"direction\":\"BUY|SELL|NONE\",\"confidence\":0.0,\"stop_loss\":0.0,\"take_profit\":0.0,\"reason\":\"...\"}");
        return builder.ToString();
    }

    /// <summary>
    /// 将价格格式化为统一位数，避免出现过多小数。
    /// </summary>
    /// <param name="price">待格式化价格。</param>
    /// <returns>格式化的价格字符串。</returns>
    private static string FormatPrice(double price)
    {
        return price.ToString("F5", CultureInfo.InvariantCulture);
    }
}
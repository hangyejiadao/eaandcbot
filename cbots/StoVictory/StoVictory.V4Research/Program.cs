using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StoVictory.Core.Backtesting;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;

if (args.Length != 2) throw new ArgumentException("Usage: StoVictory.V4Research <input.csv> <output.json>");

var bars = ReadBarsThrough2024(args[0]);
// 冻结的六个结构变体：2 种延伸模式 x 3 种确认模式。
var definitions = new List<VariantDefinition>();
foreach (var extension in new[] { FinalExtensionMode.CloseBreak, FinalExtensionMode.WickBreak })
{
    definitions.Add(new VariantDefinition(extension, StrategyBaseline.PriceConfirmation, StochasticExtremeMode.PostExtension, "PriceBreak"));
    definitions.Add(new VariantDefinition(extension, StrategyBaseline.StochasticCross, StochasticExtremeMode.PostExtension, "PostExtensionStochasticCross"));
    definitions.Add(new VariantDefinition(extension, StrategyBaseline.StochasticCross, StochasticExtremeMode.Armed, "ArmedStochasticCross"));
}

var results = definitions.Select(definition => Run(definition, bars)).ToArray();
foreach (var result in results)
{
    var neighbors = results.Where(other => IsNeighbor(result, other))
        .Where(other => other.Trades >= 48 && other.ExpectancyR > 0 && other.ProfitFactor >= 1.0)
        .ToArray();
    result.QualifiedNeighborCount = neighbors.Length;
    result.IsStable = result.IsEligible && neighbors.Length >= 1;
}

var output = new V4Output(
    "sto-victory-r5.2-v4-research-v1",
    Sha256Through2024(args[0]),
    results.Length,
    results.Count(result => result.IsEligible),
    results.Count(result => result.IsStable),
    results);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"R5.2 complete. Variants={results.Length}, Eligible={output.EligibleCount}, Stable={output.StableCount}");

// 运行单个结构变体的回测并汇总资格指标。
static V4Result Run(VariantDefinition definition, IReadOnlyList<MarketBar> bars)
{
    var parameters = new StrategyParameters(
        3.0, 0.786, 36, 75, 25, 30, 0.0, 20, 20,
        definition.ExtensionMode, definition.StochasticExtremeMode);
    var result = new RuleBacktestEngine().Run(
        bars,
        new BacktestSettings("EURUSD", "h1", definition.Baseline, Utc(2018, 1, 1), Utc(2025, 1, 1), CostScenario.Baseline, parameters));
    var yearly = Enumerable.Range(2018, 7).Select(year => SummarizePeriod(result.Trades.Where(trade => trade.EntryTimeUtc.Year == year), year)).ToArray();
    var total = SummarizeTrades(result.Trades);
    var recent = SummarizeTrades(result.Trades.Where(trade => trade.EntryTimeUtc.Year >= 2022));
    var positiveYears = yearly.Count(year => year.NetR > 0);
    var positiveSum = yearly.Where(year => year.NetR > 0).Sum(year => year.NetR);
    var maximumContribution = positiveSum > 0 ? yearly.Max(year => Math.Max(0, year.NetR)) / positiveSum : 1;
    var longTrades = result.Trades.Count(trade => trade.Direction == TrendDirection.DowntrendForLong);
    var shortTrades = result.Trades.Count - longTrades;
    var isEligible = result.Trades.Count >= 56
        && Math.Min(longTrades, shortTrades) >= 16
        && yearly.Count(year => year.Trades > 0) >= 6
        && positiveYears >= 5
        && total.ExpectancyR > 0
        && total.ProfitFactor >= 1.10
        && result.MaximumDrawdownPercent <= 15
        && LongestLosses(result.Trades) <= 10
        && yearly.Where(year => year.Year >= 2022).All(year => year.Trades >= 4)
        && recent.ExpectancyR > 0
        && recent.ProfitFactor >= 1.05
        && yearly.Count(year => year.Year >= 2022 && year.NetR > 0) >= 2
        && maximumContribution <= 0.45;
    return new V4Result(
        parameters.BuildV4Id(definition.Baseline),
        definition.ExtensionMode.ToString(),
        definition.ConfirmationMode,
        definition.Baseline.ToString(),
        definition.Baseline == StrategyBaseline.PriceConfirmation ? "NotApplicable" : definition.StochasticExtremeMode.ToString(),
        result.Trades.Count,
        longTrades,
        shortTrades,
        total.ExpectancyR,
        total.ProfitFactor,
        result.TotalR,
        result.FinalBalance,
        result.MaximumDrawdownPercent,
        LongestLosses(result.Trades),
        positiveYears,
        maximumContribution,
        recent.Trades,
        recent.ExpectancyR,
        recent.ProfitFactor,
        recent.NetR,
        yearly,
        result.EventCounts,
        isEligible);
}

// 判断两个结构变体是否仅在一个维度（延伸或确认）上不同。
static bool IsNeighbor(V4Result left, V4Result right)
{
    var dimensions = 0;
    if (!StringComparer.Ordinal.Equals(left.ExtensionMode, right.ExtensionMode)) dimensions++;
    if (!StringComparer.Ordinal.Equals(left.ConfirmationMode, right.ConfirmationMode)) dimensions++;
    return dimensions == 1;
}

// 汇总指定年份的成交表现。
static PeriodSummary SummarizePeriod(IEnumerable<BacktestTrade> trades, int year)
{
    var summary = SummarizeTrades(trades);
    return new PeriodSummary(year, summary.Trades, summary.ExpectancyR, summary.ProfitFactor, summary.NetR);
}

// 汇总一组成交的笔数、期望 R、盈利因子与总 R。
static TradeSummary SummarizeTrades(IEnumerable<BacktestTrade> source)
{
    var trades = source.ToArray();
    var grossProfit = trades.Where(trade => trade.NetProfitUsd > 0).Sum(trade => trade.NetProfitUsd);
    var grossLoss = -trades.Where(trade => trade.NetProfitUsd < 0).Sum(trade => trade.NetProfitUsd);
    var netR = trades.Sum(trade => trade.NetR);
    return new TradeSummary(trades.Length, trades.Length == 0 ? 0 : netR / trades.Length, grossLoss > 0 ? grossProfit / grossLoss : 0, netR);
}

// 计算按顺序排列的成交中最大连续亏损笔数。
static int LongestLosses(IReadOnlyList<BacktestTrade> trades)
{
    var current = 0;
    var maximum = 0;
    foreach (var trade in trades)
    {
        current = trade.NetProfitUsd < 0 ? current + 1 : 0;
        maximum = Math.Max(maximum, current);
    }
    return maximum;
}

// 读取 CSV 行情文件并截断到 2025 年之前（2025 保持封存）。
static List<MarketBar> ReadBarsThrough2024(string path)
{
    var bars = new List<MarketBar>();
    using var reader = new StreamReader(path);
    _ = reader.ReadLine();
    while (reader.ReadLine() is { } line)
    {
        var fields = line.Split(',');
        var time = DateTime.Parse(fields[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        if (time >= Utc(2025, 1, 1)) break;
        bars.Add(new MarketBar(time,
            double.Parse(fields[1], CultureInfo.InvariantCulture),
            double.Parse(fields[2], CultureInfo.InvariantCulture),
            double.Parse(fields[3], CultureInfo.InvariantCulture),
            double.Parse(fields[4], CultureInfo.InvariantCulture),
            long.Parse(fields[5], CultureInfo.InvariantCulture)));
    }
    return bars;
}

// 仅对 2025 年之前的数据行计算 SHA-256，与回测使用范围一致。
static string Sha256Through2024(string path)
{
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    using var reader = new StreamReader(path);
    while (reader.ReadLine() is { } line)
    {
        if (line.Length > 0 && char.IsDigit(line[0]))
        {
            var comma = line.IndexOf(',');
            var time = DateTime.Parse(line[..comma], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
            if (time >= Utc(2025, 1, 1)) break;
        }
        hash.AppendData(Encoding.UTF8.GetBytes(line + "\n"));
    }
    return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
}

// 构建 UTC 时间。
static DateTime Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);

/// <summary>
/// 结构变体定义：最终延伸模式、确认基线、Sto 极值模式与确认模式显示名。
/// </summary>
/// <param name="ExtensionMode">最终延伸突破方式。</param>
/// <param name="Baseline">入场确认基线。</param>
/// <param name="StochasticExtremeMode">Sto 极值判定时机。</param>
/// <param name="ConfirmationMode">确认模式的字符串标识。</param>
sealed record VariantDefinition(FinalExtensionMode ExtensionMode, StrategyBaseline Baseline, StochasticExtremeMode StochasticExtremeMode, string ConfirmationMode);

/// <summary>
/// 一组成交的汇总：笔数、期望 R、盈利因子与总 R。
/// </summary>
/// <param name="Trades">成交笔数。</param>
/// <param name="ExpectancyR">每笔期望 R。</param>
/// <param name="ProfitFactor">盈利因子。</param>
/// <param name="NetR">总 R。</param>
sealed record TradeSummary(int Trades, double ExpectancyR, double ProfitFactor, double NetR);

/// <summary>
/// 单个年度的成交汇总。
/// </summary>
/// <param name="Year">年份。</param>
/// <param name="Trades">该年成交笔数。</param>
/// <param name="ExpectancyR">该年每笔期望 R。</param>
/// <param name="ProfitFactor">该年盈利因子。</param>
/// <param name="NetR">该年总 R。</param>
sealed record PeriodSummary(int Year, int Trades, double ExpectancyR, double ProfitFactor, double NetR);

/// <summary>
/// V4 结构研究输出：数据源校验、变体规模、合格/稳定数量与全部变体结果。
/// </summary>
/// <param name="SchemaVersion">输出模式版本标识。</param>
/// <param name="DataThrough2024Sha256">2024 年底前数据的 SHA-256。</param>
/// <param name="VariantCount">运行的变体数。</param>
/// <param name="EligibleCount">满足资格门槛的变体数。</param>
/// <param name="StableCount">满足稳定门槛的变体数。</param>
/// <param name="Results">全部变体的研究结果。</param>
sealed record V4Output(string SchemaVersion, string DataThrough2024Sha256, int VariantCount, int EligibleCount, int StableCount, IReadOnlyList<V4Result> Results);

/// <summary>
/// 单个 V4 结构变体的研究结果：配置、业绩指标、近年表现、年度分解与资格/稳定性判定。
/// </summary>
sealed class V4Result
{
    /// <summary>
    /// 用一次回测的汇总数据创建 V4 结构变体结果。
    /// </summary>
    /// <param name="configId">配置稳定标识。</param>
    /// <param name="extensionMode">最终延伸模式。</param>
    /// <param name="confirmationMode">确认模式显示名。</param>
    /// <param name="baseline">入场确认基线。</param>
    /// <param name="stochasticExtremeMode">Sto 极值模式显示名。</param>
    /// <param name="trades">实际成交笔数。</param>
    /// <param name="longTrades">多单笔数。</param>
    /// <param name="shortTrades">空单笔数。</param>
    /// <param name="expectancyR">每笔期望 R。</param>
    /// <param name="profitFactor">盈利因子。</param>
    /// <param name="totalR">总 R。</param>
    /// <param name="finalBalance">期末余额。</param>
    /// <param name="maximumDrawdownPercent">最大回撤百分比。</param>
    /// <param name="longestLosingStreak">最长连续亏损笔数。</param>
    /// <param name="positiveYears">正收益年份数。</param>
    /// <param name="maximumPositiveYearContribution">最大正收益年度贡献比例。</param>
    /// <param name="recentTrades">近年（2022 起）成交笔数。</param>
    /// <param name="recentExpectancyR">近年每笔期望 R。</param>
    /// <param name="recentProfitFactor">近年盈利因子。</param>
    /// <param name="recentTotalR">近年总 R。</param>
    /// <param name="yearly">年度分解。</param>
    /// <param name="eventCounts">信号链事件计数。</param>
    /// <param name="isEligible">是否满足资格门槛。</param>
    public V4Result(string configId, string extensionMode, string confirmationMode, string baseline, string stochasticExtremeMode, int trades, int longTrades, int shortTrades, double expectancyR, double profitFactor, double totalR, double finalBalance, double maximumDrawdownPercent, int longestLosingStreak, int positiveYears, double maximumPositiveYearContribution, int recentTrades, double recentExpectancyR, double recentProfitFactor, double recentTotalR, IReadOnlyList<PeriodSummary> yearly, IReadOnlyDictionary<string, int> eventCounts, bool isEligible)
    {
        ConfigId=configId;ExtensionMode=extensionMode;ConfirmationMode=confirmationMode;Baseline=baseline;StochasticExtremeMode=stochasticExtremeMode;Trades=trades;LongTrades=longTrades;ShortTrades=shortTrades;ExpectancyR=expectancyR;ProfitFactor=profitFactor;TotalR=totalR;FinalBalance=finalBalance;MaximumDrawdownPercent=maximumDrawdownPercent;LongestLosingStreak=longestLosingStreak;PositiveYears=positiveYears;MaximumPositiveYearContribution=maximumPositiveYearContribution;RecentTrades=recentTrades;RecentExpectancyR=recentExpectancyR;RecentProfitFactor=recentProfitFactor;RecentTotalR=recentTotalR;Yearly=yearly;EventCounts=eventCounts;IsEligible=isEligible;
    }
    /// <summary>配置稳定标识。</summary>
    public string ConfigId{get;}
    /// <summary>最终延伸模式。</summary>
    public string ExtensionMode{get;}
    /// <summary>确认模式显示名。</summary>
    public string ConfirmationMode{get;}
    /// <summary>入场确认基线。</summary>
    public string Baseline{get;}
    /// <summary>Sto 极值模式显示名。</summary>
    public string StochasticExtremeMode{get;}
    /// <summary>实际成交笔数。</summary>
    public int Trades{get;}
    /// <summary>多单笔数。</summary>
    public int LongTrades{get;}
    /// <summary>空单笔数。</summary>
    public int ShortTrades{get;}
    /// <summary>每笔期望 R。</summary>
    public double ExpectancyR{get;}
    /// <summary>盈利因子。</summary>
    public double ProfitFactor{get;}
    /// <summary>总 R。</summary>
    public double TotalR{get;}
    /// <summary>期末余额。</summary>
    public double FinalBalance{get;}
    /// <summary>最大回撤百分比。</summary>
    public double MaximumDrawdownPercent{get;}
    /// <summary>最长连续亏损笔数。</summary>
    public int LongestLosingStreak{get;}
    /// <summary>正收益年份数。</summary>
    public int PositiveYears{get;}
    /// <summary>最大正收益年度贡献比例。</summary>
    public double MaximumPositiveYearContribution{get;}
    /// <summary>近年（2022 起）成交笔数。</summary>
    public int RecentTrades{get;}
    /// <summary>近年每笔期望 R。</summary>
    public double RecentExpectancyR{get;}
    /// <summary>近年盈利因子。</summary>
    public double RecentProfitFactor{get;}
    /// <summary>近年总 R。</summary>
    public double RecentTotalR{get;}
    /// <summary>年度分解结果。</summary>
    public IReadOnlyList<PeriodSummary> Yearly{get;}
    /// <summary>信号链事件计数。</summary>
    public IReadOnlyDictionary<string,int> EventCounts{get;}
    /// <summary>是否满足资格门槛。</summary>
    public bool IsEligible{get;}
    /// <summary>满足合格门槛的相邻变体数量。</summary>
    public int QualifiedNeighborCount{get;set;}
    /// <summary>是否满足稳定门槛。</summary>
    public bool IsStable{get;set;}
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using StoVictory.Core.Backtesting;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;

if (args.Length != 2) throw new ArgumentException("Usage: StoVictory.V5Research <input.csv> <output.json>");

var bars = ReadBars(args[0]);
// 冻结的 M15 研究参数空间：2 阈值 x 2 延伸有效 x 3 确认有效 x 2 延伸模式 x 2 止损策略。
var thresholds = new[] { (Ob:75.0, Os:25.0), (Ob:70.0, Os:30.0) };
var extensionBars = new[] { 30, 45 };
var confirmationBars = new[] { 20, 30, 40 };
var extensionModes = new[] { FinalExtensionMode.CloseBreak, FinalExtensionMode.WickBreak };
var stopPolicies = new[] { TightStopPolicy.Reject, TightStopPolicy.WidenToCostFloor };
var results = new List<V5Result>();

foreach (var threshold in thresholds)
foreach (var extensionExpiry in extensionBars)
foreach (var confirmationExpiry in confirmationBars)
foreach (var extensionMode in extensionModes)
foreach (var stopPolicy in stopPolicies)
    results.Add(Run(bars, threshold.Ob, threshold.Os, extensionExpiry, confirmationExpiry, extensionMode, stopPolicy));

foreach (var result in results)
{
    var neighbors = results.Where(other => IsNeighbor(result, other, thresholds, extensionBars, confirmationBars, extensionModes, stopPolicies))
        .Where(other => other.Trades >= 120 && other.ExpectancyR > 0 && other.ProfitFactor >= 1.0)
        .ToArray();
    result.QualifiedNeighborCount = neighbors.Length;
    result.IsStable = result.IsEligible && neighbors.Length >= 3;
    if (result.IsStable)
    {
        result.ClusterMedianRecentExpectancyR = Median(neighbors.Select(item => item.RecentExpectancyR).Append(result.RecentExpectancyR));
        result.ClusterMedianExpectancyR = Median(neighbors.Select(item => item.ExpectancyR).Append(result.ExpectancyR));
    }
}

var output = new V5Output(
    "sto-victory-r6.2-m15-v5-research-v1",
    Sha256(args[0]),
    results.Count,
    results.Count(item => item.IsEligible),
    results.Count(item => item.IsStable),
    results);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"R6.2 complete. Combinations={results.Count}, Eligible={output.EligibleCount}, Stable={output.StableCount}");

// 运行单个组合的回测并汇总资格指标。
static V5Result Run(IReadOnlyList<MarketBar> bars, double overbought, double oversold, int extensionExpiry, int confirmationExpiry, FinalExtensionMode extensionMode, TightStopPolicy stopPolicy)
{
    var parameters = new StrategyParameters(3.0, 0.786, 36, overbought, oversold, extensionExpiry, 0.0, confirmationExpiry, 20, extensionMode, StochasticExtremeMode.PostExtension);
    var result = new RuleBacktestEngine().Run(bars, new BacktestSettings("EURUSD", "m15", StrategyBaseline.StochasticCross, Utc(2018,1,1), Utc(2025,1,1), CostScenario.Baseline, parameters, stopPolicy));
    var total = Summarize(result.Trades);
    var recent = Summarize(result.Trades.Where(trade => trade.EntryTimeUtc.Year >= 2022));
    var yearly = Enumerable.Range(2018,7).Select(year => Year(year,result.Trades.Where(trade => trade.EntryTimeUtc.Year == year))).ToArray();
    var positiveYears = yearly.Count(item => item.NetR > 0);
    var positiveSum = yearly.Where(item => item.NetR > 0).Sum(item => item.NetR);
    var contribution = positiveSum > 0 ? yearly.Max(item => Math.Max(0,item.NetR))/positiveSum : 1;
    var longs = result.Trades.Count(trade => trade.Direction == TrendDirection.DowntrendForLong);
    var shorts = result.Trades.Count - longs;
    var eligible = result.Trades.Count >= 140
        && Math.Min(longs,shorts) >= 40
        && yearly.All(item => item.Trades > 0)
        && positiveYears >= 5
        && total.ExpectancyR > 0
        && total.ProfitFactor >= 1.10
        && result.MaximumDrawdownPercent <= 15
        && Longest(result.Trades) <= 10
        && yearly.Where(item => item.Year >= 2022).All(item => item.Trades >= 12)
        && recent.ExpectancyR > 0
        && recent.ProfitFactor >= 1.05
        && yearly.Count(item => item.Year >= 2022 && item.NetR > 0) >= 2
        && contribution <= 0.35;
    int Event(string name) => result.EventCounts.TryGetValue(name,out var value)?value:0;
    return new V5Result(
        string.Format(CultureInfo.InvariantCulture,"STOV5M15|OB={0:F0}|OS={1:F0}|ExtensionBars={2}|ConfirmBars={3}|Extension={4}|StopPolicy={5}",overbought,oversold,extensionExpiry,confirmationExpiry,extensionMode,stopPolicy),
        overbought,oversold,extensionExpiry,confirmationExpiry,extensionMode.ToString(),stopPolicy.ToString(),
        result.Trades.Count,longs,shorts,total.ExpectancyR,total.ProfitFactor,result.TotalR,result.FinalBalance,result.MaximumDrawdownPercent,Longest(result.Trades),positiveYears,contribution,
        recent.Trades,recent.ExpectancyR,recent.ProfitFactor,recent.TotalR,Event("StopWidenedToCostFloor"),yearly,result.EventCounts,eligible);
}

// 判断两个组合是否单维相邻。
static bool IsNeighbor(V5Result left,V5Result right,(double Ob,double Os)[] thresholds,int[] extensionBars,int[] confirmationBars,FinalExtensionMode[] extensionModes,TightStopPolicy[] stopPolicies)
{
    var distance=0;
    distance+=Math.Abs(Array.FindIndex(thresholds,item=>item.Ob==left.Overbought)-Array.FindIndex(thresholds,item=>item.Ob==right.Overbought));
    distance+=Math.Abs(Array.IndexOf(extensionBars,left.FinalExtensionExpiryBars)-Array.IndexOf(extensionBars,right.FinalExtensionExpiryBars));
    distance+=Math.Abs(Array.IndexOf(confirmationBars,left.EntryConfirmationExpiryBars)-Array.IndexOf(confirmationBars,right.EntryConfirmationExpiryBars));
    distance+=Math.Abs(Array.IndexOf(extensionModes,Enum.Parse<FinalExtensionMode>(left.ExtensionMode))-Array.IndexOf(extensionModes,Enum.Parse<FinalExtensionMode>(right.ExtensionMode)));
    distance+=Math.Abs(Array.IndexOf(stopPolicies,Enum.Parse<TightStopPolicy>(left.StopPolicy))-Array.IndexOf(stopPolicies,Enum.Parse<TightStopPolicy>(right.StopPolicy)));
    return distance==1;
}

// 汇总一组成交的笔数、期望 R、盈利因子与总 R。
static Summary Summarize(IEnumerable<BacktestTrade> source)
{
    var trades=source.ToArray();var netR=trades.Sum(item=>item.NetR);var profit=trades.Where(item=>item.NetProfitUsd>0).Sum(item=>item.NetProfitUsd);var loss=-trades.Where(item=>item.NetProfitUsd<0).Sum(item=>item.NetProfitUsd);
    return new Summary(trades.Length,trades.Length==0?0:netR/trades.Length,loss>0?profit/loss:0,netR);
}
// 汇总指定年份的成交表现。
static YearSummary Year(int year,IEnumerable<BacktestTrade> source){var summary=Summarize(source);return new YearSummary(year,summary.Trades,summary.ExpectancyR,summary.ProfitFactor,summary.TotalR);}
// 计算按顺序排列的成交中最大连续亏损笔数。
static int Longest(IReadOnlyList<BacktestTrade> trades){var current=0;var maximum=0;foreach(var trade in trades){current=trade.NetProfitUsd<0?current+1:0;maximum=Math.Max(maximum,current);}return maximum;}
// 计算数值序列的中位数。
static double Median(IEnumerable<double> source){var values=source.OrderBy(value=>value).ToArray();return values.Length%2==1?values[values.Length/2]:(values[values.Length/2-1]+values[values.Length/2])/2;}
// 构建 UTC 时间。
static DateTime Utc(int year,int month,int day)=>new(year,month,day,0,0,0,DateTimeKind.Utc);
// 计算输入 CSV 的 SHA-256 校验值。
static string Sha256(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
// 读取 CSV 行情文件并映射为 Core MarketBar 列表（首行为表头，跳过）。
static List<MarketBar> ReadBars(string path){var result=new List<MarketBar>();using var reader=new StreamReader(path);_=reader.ReadLine();while(reader.ReadLine() is {} line){var fields=line.Split(',');result.Add(new MarketBar(DateTime.Parse(fields[0],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),double.Parse(fields[1],CultureInfo.InvariantCulture),double.Parse(fields[2],CultureInfo.InvariantCulture),double.Parse(fields[3],CultureInfo.InvariantCulture),double.Parse(fields[4],CultureInfo.InvariantCulture),long.Parse(fields[5],CultureInfo.InvariantCulture)));}return result;}

/// <summary>
/// 一组成交的汇总：笔数、期望 R、盈利因子与总 R。
/// </summary>
/// <param name="Trades">成交笔数。</param>
/// <param name="ExpectancyR">每笔期望 R。</param>
/// <param name="ProfitFactor">盈利因子。</param>
/// <param name="TotalR">总 R。</param>
sealed record Summary(int Trades,double ExpectancyR,double ProfitFactor,double TotalR);

/// <summary>
/// 单个年度的成交汇总。
/// </summary>
/// <param name="Year">年份。</param>
/// <param name="Trades">该年成交笔数。</param>
/// <param name="ExpectancyR">该年每笔期望 R。</param>
/// <param name="ProfitFactor">该年盈利因子。</param>
/// <param name="NetR">该年总 R。</param>
sealed record YearSummary(int Year,int Trades,double ExpectancyR,double ProfitFactor,double NetR);

/// <summary>
/// V5（M15）参数研究输出：数据源校验、组合规模、合格/稳定数量与全部组合结果。
/// </summary>
/// <param name="SchemaVersion">输出模式版本标识。</param>
/// <param name="SourceSha256">输入行情文件的 SHA-256。</param>
/// <param name="CombinationCount">运行的组合数。</param>
/// <param name="EligibleCount">满足资格门槛的组合数。</param>
/// <param name="StableCount">满足稳定门槛的组合数。</param>
/// <param name="Results">全部组合的研究结果。</param>
sealed record V5Output(string SchemaVersion,string SourceSha256,int CombinationCount,int EligibleCount,int StableCount,IReadOnlyList<V5Result> Results);

/// <summary>
/// 单个 V5（M15）组合的研究结果：配置、业绩指标、近年表现、年度分解与资格/稳定性判定。
/// </summary>
sealed class V5Result
{
    /// <summary>
    /// 用一次回测的汇总数据创建 V5 研究结果。
    /// </summary>
    /// <param name="configId">配置稳定标识。</param>
    /// <param name="overbought">Sto 超买阈值。</param>
    /// <param name="oversold">Sto 超卖阈值。</param>
    /// <param name="extensionBars">最终延伸有效 K 线数。</param>
    /// <param name="confirmationBars">入场确认有效 K 线数。</param>
    /// <param name="extensionMode">最终延伸模式。</param>
    /// <param name="stopPolicy">紧止损策略。</param>
    /// <param name="trades">实际成交笔数。</param>
    /// <param name="longs">多单笔数。</param>
    /// <param name="shorts">空单笔数。</param>
    /// <param name="expectancy">每笔期望 R。</param>
    /// <param name="pf">盈利因子。</param>
    /// <param name="totalR">总 R。</param>
    /// <param name="balance">期末余额。</param>
    /// <param name="drawdown">最大回撤百分比。</param>
    /// <param name="streak">最长连续亏损笔数。</param>
    /// <param name="positiveYears">正收益年份数。</param>
    /// <param name="contribution">最大正收益年度贡献比例。</param>
    /// <param name="recentTrades">近年（2022 起）成交笔数。</param>
    /// <param name="recentExpectancy">近年每笔期望 R。</param>
    /// <param name="recentPf">近年盈利因子。</param>
    /// <param name="recentTotalR">近年总 R。</param>
    /// <param name="widened">因紧止损策略而外移止损的次数。</param>
    /// <param name="yearly">年度分解。</param>
    /// <param name="events">信号链事件计数。</param>
    /// <param name="eligible">是否满足资格门槛。</param>
    public V5Result(string configId,double overbought,double oversold,int extensionBars,int confirmationBars,string extensionMode,string stopPolicy,int trades,int longs,int shorts,double expectancy,double pf,double totalR,double balance,double drawdown,int streak,int positiveYears,double contribution,int recentTrades,double recentExpectancy,double recentPf,double recentTotalR,int widened,IReadOnlyList<YearSummary> yearly,IReadOnlyDictionary<string,int> events,bool eligible){ConfigId=configId;Overbought=overbought;Oversold=oversold;FinalExtensionExpiryBars=extensionBars;EntryConfirmationExpiryBars=confirmationBars;ExtensionMode=extensionMode;StopPolicy=stopPolicy;Trades=trades;LongTrades=longs;ShortTrades=shorts;ExpectancyR=expectancy;ProfitFactor=pf;TotalR=totalR;FinalBalance=balance;MaximumDrawdownPercent=drawdown;LongestLosingStreak=streak;PositiveYears=positiveYears;MaximumPositiveYearContribution=contribution;RecentTrades=recentTrades;RecentExpectancyR=recentExpectancy;RecentProfitFactor=recentPf;RecentTotalR=recentTotalR;StopsWidened=widened;Yearly=yearly;EventCounts=events;IsEligible=eligible;}
    /// <summary>配置稳定标识。</summary>
    public string ConfigId{get;}
    /// <summary>Sto 超买阈值。</summary>
    public double Overbought{get;}
    /// <summary>Sto 超卖阈值。</summary>
    public double Oversold{get;}
    /// <summary>最终延伸有效 K 线数。</summary>
    public int FinalExtensionExpiryBars{get;}
    /// <summary>入场确认有效 K 线数。</summary>
    public int EntryConfirmationExpiryBars{get;}
    /// <summary>最终延伸模式。</summary>
    public string ExtensionMode{get;}
    /// <summary>紧止损策略。</summary>
    public string StopPolicy{get;}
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
    /// <summary>因紧止损策略而外移止损的次数。</summary>
    public int StopsWidened{get;}
    /// <summary>年度分解结果。</summary>
    public IReadOnlyList<YearSummary> Yearly{get;}
    /// <summary>信号链事件计数。</summary>
    public IReadOnlyDictionary<string,int> EventCounts{get;}
    /// <summary>是否满足资格门槛。</summary>
    public bool IsEligible{get;}
    /// <summary>满足合格门槛的近邻数量。</summary>
    public int QualifiedNeighborCount{get;set;}
    /// <summary>是否满足稳定门槛。</summary>
    public bool IsStable{get;set;}
    /// <summary>稳定簇中位近年期望 R。</summary>
    public double ClusterMedianRecentExpectancyR{get;set;}
    /// <summary>稳定簇中位期望 R。</summary>
    public double ClusterMedianExpectancyR{get;set;}
}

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

if (args.Length != 3)
    throw new ArgumentException("Usage: StoVictory.AuthorizedValidation <input.csv> <candidate.json> <output.json>");

var candidateJson = File.ReadAllText(args[1]);
var freeze = JsonSerializer.Deserialize<CandidateFreeze>(candidateJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    ?? throw new InvalidDataException("Candidate freeze JSON is empty.");
var candidate = freeze.Chosen?.Result ?? throw new InvalidDataException("Candidate freeze does not contain a chosen result.");
if (!StringComparer.Ordinal.Equals(freeze.ChosenConfigId, candidate.ConfigId))
    throw new InvalidDataException("Frozen candidate ID does not match the chosen result.");

var baseline = Enum.Parse<StrategyBaseline>(candidate.Baseline, ignoreCase: false);
var parameters = new StrategyParameters(
    3.0,
    candidate.MaximumPullbackRatio,
    candidate.MaximumPullbackBars,
    candidate.Overbought,
    candidate.Oversold,
    candidate.FinalExtensionExpiryBars,
    candidate.FinalExtensionBufferAtr,
    candidate.EntryConfirmationExpiryBars,
    candidate.ExitEmaPeriod);
var rebuiltId = parameters.BuildV3Id(baseline);
if (!StringComparer.Ordinal.Equals(rebuiltId, freeze.ChosenConfigId))
    throw new InvalidDataException($"Frozen parameters rebuild as '{rebuiltId}', not '{freeze.ChosenConfigId}'.");

var bars = ReadBarsThrough2024(args[0]);
var engine = new RuleBacktestEngine();
var baselineSummary = Summarize(engine.Run(bars, Settings(CostScenario.Baseline)), CostScenario.Baseline);
var baselinePassed = baselineSummary.Trades >= 8
    && baselineSummary.LongTrades >= 2
    && baselineSummary.ShortTrades >= 2
    && baselineSummary.ExpectancyR > 0
    && baselineSummary.ProfitFactor >= 1.05
    && baselineSummary.MaximumDrawdownPercent <= 10
    && baselineSummary.LongestLosingStreak <= 8;

ValidationSummary? stressSummary = null;
if (baselinePassed)
    stressSummary = Summarize(engine.Run(bars, Settings(CostScenario.OnePointFive)), CostScenario.OnePointFive);

var output = new ValidationOutput(
    "sto-victory-r4.2-validation-v1",
    Sha256Through2024(args[0]),
    Sha256(args[1]),
    freeze.SourceSha256,
    freeze.ChosenConfigId,
    Utc(2024, 1, 1),
    Utc(2025, 1, 1),
    baselineSummary,
    baselinePassed,
    stressSummary,
    baselinePassed && stressSummary is not null && stressSummary.TotalR >= 0);

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
File.WriteAllText(args[2], JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"R4.2 complete. BaselinePassed={output.BaselinePassed}, StressExecuted={output.Stress is not null}, GatePassed={output.GatePassed}");

// 构建 2024 一次性验证的回测配置。
BacktestSettings Settings(CostScenario cost) => new("EURUSD", "h1", baseline, Utc(2024, 1, 1), Utc(2025, 1, 1), cost, parameters);

// 汇总一次验证回测的业绩与事件计数。
static ValidationSummary Summarize(BacktestResult result, CostScenario scenario)
{
    var wins = result.Trades.Where(t => t.NetProfitUsd > 0).ToArray();
    var losses = result.Trades.Where(t => t.NetProfitUsd < 0).ToArray();
    var grossProfit = wins.Sum(t => t.NetProfitUsd);
    var grossLoss = -losses.Sum(t => t.NetProfitUsd);
    return new ValidationSummary(
        scenario.ToString(),
        result.Trades.Count,
        result.Trades.Count(t => t.Direction == TrendDirection.DowntrendForLong),
        result.Trades.Count(t => t.Direction == TrendDirection.UptrendForShort),
        result.Trades.Count == 0 ? 0 : result.TotalR / result.Trades.Count,
        grossLoss > 0 ? grossProfit / grossLoss : 0,
        result.TotalR,
        result.FinalBalance,
        result.MaximumDrawdownPercent,
        LongestLosses(result.Trades),
        result.EventCounts);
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
        bars.Add(new MarketBar(
            time,
            double.Parse(fields[1], CultureInfo.InvariantCulture),
            double.Parse(fields[2], CultureInfo.InvariantCulture),
            double.Parse(fields[3], CultureInfo.InvariantCulture),
            double.Parse(fields[4], CultureInfo.InvariantCulture),
            long.Parse(fields[5], CultureInfo.InvariantCulture)));
    }
    return bars;
}

// 构建 UTC 时间。
static DateTime Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);
// 仅对 2025 年之前的数据行计算 SHA-256，与验证使用范围一致。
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
        hash.AppendData(System.Text.Encoding.UTF8.GetBytes(line + "\n"));
    }
    return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
}

// 计算候选冻结 JSON 的 SHA-256 校验值。
static string Sha256(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

/// <summary>
/// 冻结的候选配置文件：开发数据校验值、冻结配置 ID 与所选候选。
/// </summary>
/// <param name="SourceSha256">开发区行情文件的 SHA-256。</param>
/// <param name="ChosenConfigId">冻结的唯一候选配置 ID。</param>
/// <param name="Chosen">所选候选结果；缺失时为 null。</param>
sealed record CandidateFreeze(string SourceSha256, string ChosenConfigId, ChosenCandidate? Chosen);

/// <summary>
/// 候选包装记录，用于从冻结 JSON 中提取候选结果。
/// </summary>
/// <param name="Result">候选结果明细。</param>
sealed record ChosenCandidate(CandidateResult Result);

/// <summary>
/// 候选参数明细：由冻结 JSON 重建策略参数所需的全部维度。
/// </summary>
/// <param name="ConfigId">配置稳定标识。</param>
/// <param name="Baseline">入场确认基线。</param>
/// <param name="MaximumPullbackRatio">最大回撤比例。</param>
/// <param name="MaximumPullbackBars">最大回撤 K 线数。</param>
/// <param name="Overbought">Sto 超买阈值。</param>
/// <param name="Oversold">Sto 超卖阈值。</param>
/// <param name="FinalExtensionBufferAtr">最终延伸 ATR 缓冲。</param>
/// <param name="FinalExtensionExpiryBars">最终延伸有效 K 线数。</param>
/// <param name="EntryConfirmationExpiryBars">入场确认有效 K 线数。</param>
/// <param name="ExitEmaPeriod">退出 EMA 周期。</param>
sealed record CandidateResult(
    string ConfigId,
    string Baseline,
    double MaximumPullbackRatio,
    int MaximumPullbackBars,
    double Overbought,
    double Oversold,
    double FinalExtensionBufferAtr,
    int FinalExtensionExpiryBars,
    int EntryConfirmationExpiryBars,
    int ExitEmaPeriod);

/// <summary>
/// 一次验证回测的汇总：业绩指标、最长连亏与事件计数。
/// </summary>
/// <param name="CostScenario">成本场景名称。</param>
/// <param name="Trades">成交笔数。</param>
/// <param name="LongTrades">多单笔数。</param>
/// <param name="ShortTrades">空单笔数。</param>
/// <param name="ExpectancyR">每笔期望 R。</param>
/// <param name="ProfitFactor">盈利因子。</param>
/// <param name="TotalR">总 R。</param>
/// <param name="FinalBalance">期末余额。</param>
/// <param name="MaximumDrawdownPercent">最大回撤百分比。</param>
/// <param name="LongestLosingStreak">最长连续亏损笔数。</param>
/// <param name="EventCounts">信号链事件计数。</param>
sealed record ValidationSummary(
    string CostScenario,
    int Trades,
    int LongTrades,
    int ShortTrades,
    double ExpectancyR,
    double ProfitFactor,
    double TotalR,
    double FinalBalance,
    double MaximumDrawdownPercent,
    int LongestLosingStreak,
    IReadOnlyDictionary<string, int> EventCounts);

/// <summary>
/// 授权验证输出：数据校验、候选标识、验证区间、基准/压力结果与最终门禁判定。
/// </summary>
/// <param name="SchemaVersion">输出模式版本标识。</param>
/// <param name="DataThrough2024Sha256">2024 年底前数据的 SHA-256。</param>
/// <param name="CandidateSha256">候选冻结 JSON 的 SHA-256。</param>
/// <param name="DevelopmentSourceSha256">开发区行情文件的 SHA-256。</param>
/// <param name="ConfigId">被验证的配置 ID。</param>
/// <param name="FromUtc">验证区间开始时间（UTC，含）。</param>
/// <param name="ToUtcExclusive">验证区间结束时间（UTC，不含）。</param>
/// <param name="Baseline">基准成本场景的汇总。</param>
/// <param name="BaselinePassed">基准场景是否通过冻结门槛。</param>
/// <param name="Stress">1.5 倍成本场景的汇总；基准未通过时为 null。</param>
/// <param name="GatePassed">最终验证门禁是否通过。</param>
sealed record ValidationOutput(
    string SchemaVersion,
    string DataThrough2024Sha256,
    string CandidateSha256,
    string DevelopmentSourceSha256,
    string ConfigId,
    DateTime FromUtc,
    DateTime ToUtcExclusive,
    ValidationSummary Baseline,
    bool BaselinePassed,
    ValidationSummary? Stress,
    bool GatePassed);

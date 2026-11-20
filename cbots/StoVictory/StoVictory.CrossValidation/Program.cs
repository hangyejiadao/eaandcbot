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

if (args.Length != 4)
    throw new ArgumentException("Usage: StoVictory.CrossValidation <input.csv> <candidate.json> <ctrader-report.json> <output.json>");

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
    candidate.ExitEmaPeriod,
    FinalExtensionMode.CloseBreak,
    StochasticExtremeMode.PostExtension);
if (!StringComparer.Ordinal.Equals(parameters.BuildV3Id(baseline), freeze.ChosenConfigId))
    throw new InvalidDataException("Frozen parameters do not rebuild the chosen configuration ID.");

var fromUtc = Utc(2018, 1, 1);
var toUtcExclusive = Utc(2024, 1, 1);
var bars = ReadBars(args[0], toUtcExclusive);
var offline = new RuleBacktestEngine().Run(
    bars,
    new BacktestSettings("EURUSD", "h1", baseline, fromUtc, toUtcExclusive, CostScenario.Baseline, parameters));
var platform = ReadPlatformReport(args[2]);

var platformByKey = platform.Trades
    .GroupBy(trade => Key(trade.Direction, trade.EntryTimeUtc), StringComparer.Ordinal)
    .ToDictionary(group => group.Key, group => new Queue<PlatformTrade>(group.OrderBy(trade => trade.CloseTimeUtc)), StringComparer.Ordinal);
var matchedPlatform = new HashSet<int>();
var matches = new List<TradeMatch>();
var unmatchedOffline = new List<OfflineDifference>();

for (var index = 0; index < offline.Trades.Count; index++)
{
    var trade = offline.Trades[index];
    var direction = DirectionName(trade.Direction);
    if (platformByKey.TryGetValue(Key(direction, trade.EntryTimeUtc), out var queue) && queue.Count > 0)
    {
        var platformTrade = queue.Dequeue();
        matchedPlatform.Add(platformTrade.Index);
        matches.Add(new TradeMatch(
            index + 1,
            direction,
            trade.EntryTimeUtc,
            trade.ExitTimeUtc,
            platformTrade.CloseTimeUtc,
            (platformTrade.CloseTimeUtc - trade.ExitTimeUtc).TotalMinutes,
            trade.EntryPrice,
            platformTrade.EntryPrice,
            (platformTrade.EntryPrice - trade.EntryPrice) / 0.0001,
            trade.NetProfitUsd,
            platformTrade.NetProfit,
            trade.ExitReason.ToString(),
            trade.SignalId));
        continue;
    }

    var nearest = platform.Trades
        .Where(item => item.Direction == direction)
        .OrderBy(item => Math.Abs((item.EntryTimeUtc - trade.EntryTimeUtc).TotalMinutes))
        .FirstOrDefault();
    unmatchedOffline.Add(new OfflineDifference(
        index + 1,
        direction,
        trade.EntryTimeUtc,
        trade.ExitTimeUtc,
        nearest?.EntryTimeUtc,
        nearest is null ? null : (nearest.EntryTimeUtc - trade.EntryTimeUtc).TotalHours,
        trade.SignalId));
}

var unmatchedPlatform = platform.Trades
    .Where(trade => !matchedPlatform.Contains(trade.Index))
    .Select(trade => new PlatformDifference(
        trade.Index + 1,
        trade.Direction,
        trade.EntryTimeUtc,
        trade.CloseTimeUtc,
        trade.NetProfit,
        trade.Volume))
    .ToArray();
var auditSample = SelectAuditSample(offline.Trades, matches, 30);
var yearly = Enumerable.Range(2018, 6)
    .Select(year => new YearComparison(
        year,
        offline.Trades.Count(trade => trade.EntryTimeUtc.Year == year),
        platform.Trades.Count(trade => trade.EntryTimeUtc.Year == year),
        matches.Count(match => match.EntryTimeUtc.Year == year)))
    .ToArray();
var wins = offline.Trades.Where(trade => trade.NetProfitUsd > 0).ToArray();
var losses = offline.Trades.Where(trade => trade.NetProfitUsd < 0).ToArray();
var grossProfit = wins.Sum(trade => trade.NetProfitUsd);
var grossLoss = -losses.Sum(trade => trade.NetProfitUsd);
var exactEntryMatchRatio = offline.Trades.Count == 0 ? 0 : (double)matches.Count / offline.Trades.Count;
var maximumYearlyTradeDifference = yearly.Max(item => Math.Abs(item.PlatformTrades - item.OfflineTrades));
var maximumAbsoluteEntryPriceDeltaPips = matches.Count == 0 ? double.PositiveInfinity : matches.Max(match => Math.Abs(match.EntryPriceDeltaPips));
var maximumAbsoluteExitDeltaMinutes = matches.Count == 0 ? double.PositiveInfinity : matches.Max(match => Math.Abs(match.ExitDeltaMinutes));
var signalGatePassed = exactEntryMatchRatio >= 0.90
    && Math.Abs(platform.Trades.Count - offline.Trades.Count) <= 1
    && maximumYearlyTradeDifference <= 2;
var exitCostGatePassed = auditSample.Count >= 30
    && maximumAbsoluteEntryPriceDeltaPips <= 1.0
    && maximumAbsoluteExitDeltaMinutes <= 24 * 60;
var gatePassed = signalGatePassed && exitCostGatePassed;

var output = new CrossValidationOutput(
    "sto-victory-t6.1-cross-validation-v1",
    Sha256Through(args[0], toUtcExclusive),
    Sha256(args[1]),
    Sha256(args[2]),
    freeze.ChosenConfigId,
    fromUtc,
    toUtcExclusive,
    new OfflineSummary(
        offline.Trades.Count,
        offline.Trades.Count(trade => trade.Direction == TrendDirection.DowntrendForLong),
        offline.Trades.Count(trade => trade.Direction == TrendDirection.UptrendForShort),
        offline.FinalBalance,
        offline.TotalR,
        grossLoss > 0 ? grossProfit / grossLoss : 0),
    platform.Summary,
    yearly,
    matches.Count,
    matches.Count(match => match.OfflineExitTimeUtc == match.PlatformExitTimeUtc),
    exactEntryMatchRatio,
    maximumYearlyTradeDifference,
    maximumAbsoluteEntryPriceDeltaPips,
    maximumAbsoluteExitDeltaMinutes,
    matches,
    unmatchedOffline,
    unmatchedPlatform,
    auditSample,
    signalGatePassed,
    exitCostGatePassed,
    gatePassed,
    gatePassed
        ? "Platform differences are bounded by the frozen T6.1 engineering tolerances and require the documented data-source explanation."
        : "Systematic entry, execution, or audit differences exceed the frozen T6.1 engineering tolerances.");

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[3]))!);
File.WriteAllText(args[3], JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"T6.1 comparison complete. Offline={offline.Trades.Count}, Platform={platform.Trades.Count}, ExactEntries={matches.Count}, GatePassed={output.GatePassed}");

// 解析 cTrader 平台回测 JSON 报告为结构化数据。
static PlatformReport ReadPlatformReport(string path)
{
    using var document = JsonDocument.Parse(File.ReadAllText(path));
    var root = document.RootElement;
    var main = root.GetProperty("main");
    var statistics = root.GetProperty("tradeStatistics");
    var testingPeriod = main.GetProperty("testingPeriod");
    var summary = new PlatformSummary(
        main.GetProperty("cBotName").GetString() ?? string.Empty,
        main.GetProperty("symbol").GetString() ?? string.Empty,
        main.GetProperty("period").GetString() ?? string.Empty,
        DateTimeOffset.FromUnixTimeMilliseconds(testingPeriod.GetProperty("startDate").GetInt64()).UtcDateTime,
        DateTimeOffset.FromUnixTimeMilliseconds(testingPeriod.GetProperty("endDate").GetInt64()).UtcDateTime,
        main.GetProperty("data").GetProperty("type").GetString() ?? string.Empty,
        main.GetProperty("spread").GetProperty("value").GetDouble(),
        main.GetProperty("commissions").GetProperty("type").GetString() ?? string.Empty,
        main.GetProperty("commissions").GetProperty("value").GetDouble(),
        statistics.GetProperty("totalTrades").GetProperty("all").GetInt32(),
        statistics.GetProperty("winningTrades").GetProperty("all").GetInt32(),
        statistics.GetProperty("losingTrades").GetProperty("all").GetInt32(),
        statistics.GetProperty("netProfit").GetProperty("all").GetDouble(),
        statistics.GetProperty("profitFactor").GetProperty("all").GetDouble(),
        main.GetProperty("endingBalance").GetDouble());
    var trades = new List<PlatformTrade>();
    var index = 0;
    foreach (var item in root.GetProperty("history").GetProperty("items").EnumerateArray())
    {
        trades.Add(new PlatformTrade(
            index++,
            StringComparer.OrdinalIgnoreCase.Equals(item.GetProperty("direction").GetString(), "buy") ? "Long" : "Short",
            DateTimeOffset.FromUnixTimeMilliseconds(item.GetProperty("entryTime").GetInt64()).UtcDateTime,
            DateTimeOffset.FromUnixTimeMilliseconds(item.GetProperty("closeTime").GetInt64()).UtcDateTime,
            item.GetProperty("entryPrice").GetDouble(),
            item.GetProperty("closePrice").GetDouble(),
            item.GetProperty("net").GetDouble(),
            item.GetProperty("volume").GetDouble()));
    }
    return new PlatformReport(summary, trades);
}

// 按均匀间隔从离线成交中抽取审计样本，并与平台成交按入场时间匹配。
static IReadOnlyList<AuditTrade> SelectAuditSample(IReadOnlyList<BacktestTrade> offline, IReadOnlyList<TradeMatch> matches, int requested)
{
    if (offline.Count == 0) return Array.Empty<AuditTrade>();
    var count = Math.Min(requested, offline.Count);
    var matchByEntry = matches.ToDictionary(match => Key(match.Direction, match.EntryTimeUtc), StringComparer.Ordinal);
    var selected = new List<AuditTrade>(count);
    var used = new HashSet<int>();
    for (var sample = 0; sample < count; sample++)
    {
        var index = count == 1 ? 0 : (int)Math.Round(sample * (offline.Count - 1.0) / (count - 1.0));
        if (!used.Add(index)) continue;
        var trade = offline[index];
        var direction = DirectionName(trade.Direction);
        matchByEntry.TryGetValue(Key(direction, trade.EntryTimeUtc), out var match);
        selected.Add(new AuditTrade(index + 1, direction, trade.EntryTimeUtc, trade.ExitTimeUtc, match is not null, match?.PlatformExitTimeUtc, trade.SignalId));
    }
    return selected;
}

// 读取 CSV 行情文件并截断到指定时间之前。
static List<MarketBar> ReadBars(string path, DateTime toUtcExclusive)
{
    var bars = new List<MarketBar>();
    using var reader = new StreamReader(path);
    _ = reader.ReadLine();
    while (reader.ReadLine() is { } line)
    {
        var fields = line.Split(',');
        var time = DateTime.Parse(fields[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        if (time >= toUtcExclusive) break;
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

// 构建方向与入场时间组成的匹配键。
static string Key(string direction, DateTime entryTimeUtc) => $"{direction}|{entryTimeUtc:O}";
// 将策略方向映射为平台报告使用的 Long/Short 名称。
static string DirectionName(TrendDirection direction) => direction == TrendDirection.DowntrendForLong ? "Long" : "Short";
// 构建 UTC 时间。
static DateTime Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);
// 仅对指定时间之前的数据行计算 SHA-256，与回测使用范围一致。
static string Sha256Through(string path, DateTime toUtcExclusive)
{
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    using var reader = new StreamReader(path);
    while (reader.ReadLine() is { } line)
    {
        if (line.Length > 0 && char.IsDigit(line[0]))
        {
            var comma = line.IndexOf(',');
            var time = DateTime.Parse(line[..comma], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
            if (time >= toUtcExclusive) break;
        }
        hash.AppendData(System.Text.Encoding.UTF8.GetBytes(line + "\n"));
    }
    return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
}
// 计算候选冻结 JSON 的 SHA-256 校验值。
static string Sha256(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

/// <summary>
/// 冻结的候选配置文件：配置 ID 与所选候选。
/// </summary>
/// <param name="ChosenConfigId">冻结的唯一候选配置 ID。</param>
/// <param name="Chosen">所选候选结果；缺失时为 null。</param>
sealed record CandidateFreeze(string ChosenConfigId, ChosenCandidate? Chosen);

/// <summary>
/// 候选包装记录，用于从冻结 JSON 中提取候选结果。
/// </summary>
/// <param name="Result">候选结果明细。</param>
sealed record ChosenCandidate(CandidateResult Result);

/// <summary>
/// 候选参数明细：重建策略参数所需的全部维度。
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
sealed record CandidateResult(string ConfigId, string Baseline, double MaximumPullbackRatio, int MaximumPullbackBars, double Overbought, double Oversold, double FinalExtensionBufferAtr, int FinalExtensionExpiryBars, int EntryConfirmationExpiryBars, int ExitEmaPeriod);

/// <summary>
/// 平台回测报告：汇总统计与逐笔成交历史。
/// </summary>
/// <param name="Summary">平台回测汇总统计。</param>
/// <param name="Trades">平台成交明细列表。</param>
sealed record PlatformReport(PlatformSummary Summary, IReadOnlyList<PlatformTrade> Trades);

/// <summary>
/// 平台单笔成交明细。
/// </summary>
/// <param name="Index">平台成交序号。</param>
/// <param name="Direction">成交方向（Long/Short）。</param>
/// <param name="EntryTimeUtc">入场时间（UTC）。</param>
/// <param name="CloseTimeUtc">平仓时间（UTC）。</param>
/// <param name="EntryPrice">入场价格。</param>
/// <param name="ClosePrice">平仓价格。</param>
/// <param name="NetProfit">净盈亏。</param>
/// <param name="Volume">交易量。</param>
sealed record PlatformTrade(int Index, string Direction, DateTime EntryTimeUtc, DateTime CloseTimeUtc, double EntryPrice, double ClosePrice, double NetProfit, double Volume);

/// <summary>
/// 离线回测的汇总统计。
/// </summary>
/// <param name="Trades">成交笔数。</param>
/// <param name="LongTrades">多单笔数。</param>
/// <param name="ShortTrades">空单笔数。</param>
/// <param name="FinalBalance">期末余额。</param>
/// <param name="TotalR">总 R。</param>
/// <param name="ProfitFactor">盈利因子。</param>
sealed record OfflineSummary(int Trades, int LongTrades, int ShortTrades, double FinalBalance, double TotalR, double ProfitFactor);

/// <summary>
/// 平台回测的汇总统计。
/// </summary>
/// <param name="CBotName">cBot 名称。</param>
/// <param name="Symbol">交易品种。</param>
/// <param name="Period">回测周期。</param>
/// <param name="StartUtc">回测开始时间（UTC）。</param>
/// <param name="EndUtc">回测结束时间（UTC）。</param>
/// <param name="DataType">数据模式（如 m1BarsFromServer）。</param>
/// <param name="SpreadPips">固定点差（pip）。</param>
/// <param name="CommissionType">佣金计费类型。</param>
/// <param name="CommissionValue">佣金费率。</param>
/// <param name="Trades">成交笔数。</param>
/// <param name="WinningTrades">盈利笔数。</param>
/// <param name="LosingTrades">亏损笔数。</param>
/// <param name="NetProfit">净盈亏。</param>
/// <param name="ProfitFactor">盈利因子。</param>
/// <param name="EndingBalance">期末余额。</param>
sealed record PlatformSummary(string CBotName, string Symbol, string Period, DateTime StartUtc, DateTime EndUtc, string DataType, double SpreadPips, string CommissionType, double CommissionValue, int Trades, int WinningTrades, int LosingTrades, double NetProfit, double ProfitFactor, double EndingBalance);

/// <summary>
/// 单年度离线与平台成交的对比。
/// </summary>
/// <param name="Year">年份。</param>
/// <param name="OfflineTrades">离线成交笔数。</param>
/// <param name="PlatformTrades">平台成交笔数。</param>
/// <param name="ExactEntryMatches">入场精确匹配笔数。</param>
sealed record YearComparison(int Year, int OfflineTrades, int PlatformTrades, int ExactEntryMatches);

/// <summary>
/// 一笔匹配的离线与平台成交对比明细。
/// </summary>
/// <param name="OfflineIndex">离线成交序号。</param>
/// <param name="Direction">成交方向。</param>
/// <param name="EntryTimeUtc">入场时间（UTC）。</param>
/// <param name="OfflineExitTimeUtc">离线平仓时间（UTC）。</param>
/// <param name="PlatformExitTimeUtc">平台平仓时间（UTC）。</param>
/// <param name="ExitDeltaMinutes">平仓时间差（分钟）。</param>
/// <param name="OfflineEntryPrice">离线入场价格。</param>
/// <param name="PlatformEntryPrice">平台入场价格。</param>
/// <param name="EntryPriceDeltaPips">入场价格差（pip）。</param>
/// <param name="OfflineNetProfit">离线净盈亏。</param>
/// <param name="PlatformNetProfit">平台净盈亏。</param>
/// <param name="OfflineExitReason">离线退出原因。</param>
/// <param name="SignalId">信号稳定标识。</param>
sealed record TradeMatch(int OfflineIndex, string Direction, DateTime EntryTimeUtc, DateTime OfflineExitTimeUtc, DateTime PlatformExitTimeUtc, double ExitDeltaMinutes, double OfflineEntryPrice, double PlatformEntryPrice, double EntryPriceDeltaPips, double OfflineNetProfit, double PlatformNetProfit, string OfflineExitReason, string SignalId);

/// <summary>
/// 在平台中未匹配到入场的离线成交差异。
/// </summary>
/// <param name="OfflineIndex">离线成交序号。</param>
/// <param name="Direction">成交方向。</param>
/// <param name="EntryTimeUtc">入场时间（UTC）。</param>
/// <param name="ExitTimeUtc">平仓时间（UTC）。</param>
/// <param name="NearestPlatformEntryTimeUtc">最接近的平台入场时间；无匹配时为 null。</param>
/// <param name="NearestEntryDeltaHours">与最近平台入场的时间差（小时）；无匹配时为 null。</param>
/// <param name="SignalId">信号稳定标识。</param>
sealed record OfflineDifference(int OfflineIndex, string Direction, DateTime EntryTimeUtc, DateTime ExitTimeUtc, DateTime? NearestPlatformEntryTimeUtc, double? NearestEntryDeltaHours, string SignalId);

/// <summary>
/// 在离线结果中未匹配到的平台成交差异。
/// </summary>
/// <param name="PlatformIndex">平台成交序号。</param>
/// <param name="Direction">成交方向。</param>
/// <param name="EntryTimeUtc">入场时间（UTC）。</param>
/// <param name="CloseTimeUtc">平仓时间（UTC）。</param>
/// <param name="NetProfit">净盈亏。</param>
/// <param name="Volume">交易量。</param>
sealed record PlatformDifference(int PlatformIndex, string Direction, DateTime EntryTimeUtc, DateTime CloseTimeUtc, double NetProfit, double Volume);

/// <summary>
/// 人工可核验的审计样本成交。
/// </summary>
/// <param name="OfflineIndex">离线成交序号（从 1 开始）。</param>
/// <param name="Direction">成交方向。</param>
/// <param name="EntryTimeUtc">入场时间（UTC）。</param>
/// <param name="OfflineExitTimeUtc">离线平仓时间（UTC）。</param>
/// <param name="ExactEntryMatched">入场是否与平台精确匹配。</param>
/// <param name="PlatformExitTimeUtc">平台平仓时间；无匹配时为 null。</param>
/// <param name="SignalId">信号稳定标识。</param>
sealed record AuditTrade(int OfflineIndex, string Direction, DateTime EntryTimeUtc, DateTime OfflineExitTimeUtc, bool ExactEntryMatched, DateTime? PlatformExitTimeUtc, string SignalId);

/// <summary>
/// T6.1 交叉验证输出：数据校验、离线/平台汇总、年度与逐笔对比、审计样本与门禁结论。
/// </summary>
/// <param name="SchemaVersion">输出模式版本标识。</param>
/// <param name="DataThrough2023Sha256">2023 年底前数据的 SHA-256。</param>
/// <param name="CandidateSha256">候选冻结 JSON 的 SHA-256。</param>
/// <param name="PlatformReportSha256">平台回测报告的 SHA-256。</param>
/// <param name="ConfigId">被验证的配置 ID。</param>
/// <param name="FromUtc">验证区间开始时间（UTC，含）。</param>
/// <param name="ToUtcExclusive">验证区间结束时间（UTC，不含）。</param>
/// <param name="Offline">离线回测汇总。</param>
/// <param name="Platform">平台回测汇总。</param>
/// <param name="Yearly">年度对比列表。</param>
/// <param name="ExactEntryMatches">入场精确匹配笔数。</param>
/// <param name="ExactExitMatches">退出精确匹配笔数。</param>
/// <param name="ExactEntryMatchRatio">入场精确匹配比例。</param>
/// <param name="MaximumYearlyTradeDifference">年度成交数最大差异。</param>
/// <param name="MaximumAbsoluteEntryPriceDeltaPips">入场价格最大绝对差（pip）。</param>
/// <param name="MaximumAbsoluteExitDeltaMinutes">平仓时间最大绝对差（分钟）。</param>
/// <param name="Matches">匹配成交明细列表。</param>
/// <param name="UnmatchedOffline">未匹配的离线成交列表。</param>
/// <param name="UnmatchedPlatform">未匹配的平台成交列表。</param>
/// <param name="AuditSample">审计样本列表。</param>
/// <param name="SignalGatePassed">信号门禁是否通过。</param>
/// <param name="ExitCostGatePassed">退出与成本门禁是否通过。</param>
/// <param name="GatePassed">整体门禁是否通过。</param>
/// <param name="Conclusion">结论说明。</param>
sealed record CrossValidationOutput(string SchemaVersion, string DataThrough2023Sha256, string CandidateSha256, string PlatformReportSha256, string ConfigId, DateTime FromUtc, DateTime ToUtcExclusive, OfflineSummary Offline, PlatformSummary Platform, IReadOnlyList<YearComparison> Yearly, int ExactEntryMatches, int ExactExitMatches, double ExactEntryMatchRatio, int MaximumYearlyTradeDifference, double MaximumAbsoluteEntryPriceDeltaPips, double MaximumAbsoluteExitDeltaMinutes, IReadOnlyList<TradeMatch> Matches, IReadOnlyList<OfflineDifference> UnmatchedOffline, IReadOnlyList<PlatformDifference> UnmatchedPlatform, IReadOnlyList<AuditTrade> AuditSample, bool SignalGatePassed, bool ExitCostGatePassed, bool GatePassed, string Conclusion);

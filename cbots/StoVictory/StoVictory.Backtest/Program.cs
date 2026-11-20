using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using StoVictory.Core.Backtesting;
using StoVictory.Core.Domain;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;

if (args.Length != 2) throw new ArgumentException("Usage: StoVictory.Backtest <input.csv> <output.json>");
var bars = ReadBars(args[0]);
var runs = new List<object>();
foreach (var baseline in new[] { StrategyBaseline.PriceConfirmation, StrategyBaseline.StochasticCross })
foreach (var period in new[] { (Name:"Development",From:Utc(2018,1,1),To:Utc(2023,1,1)), (Name:"Validation",From:Utc(2023,1,1),To:Utc(2024,1,1)) })
{
    var result = new RuleBacktestEngine().Run(bars,new BacktestSettings("EURUSD","h1",baseline,period.From,period.To));
    var wins=result.Trades.Where(t=>t.NetProfitUsd>0).ToArray();var losses=result.Trades.Where(t=>t.NetProfitUsd<0).ToArray();var grossProfit=wins.Sum(t=>t.NetProfitUsd);var grossLoss=-losses.Sum(t=>t.NetProfitUsd);
    runs.Add(new {
        baseline=baseline.ToString(),period=period.Name,fromUtc=period.From,toUtcExclusive=period.To,
        trades=result.Trades.Count,longTrades=result.Trades.Count(t=>t.Direction==TrendDirection.DowntrendForLong),shortTrades=result.Trades.Count(t=>t.Direction==TrendDirection.UptrendForShort),
        wins=wins.Length,losses=losses.Length,expectancyR=result.Trades.Count==0?0:result.TotalR/result.Trades.Count,profitFactor=grossLoss>0?grossProfit/grossLoss:0,
        totalR=result.TotalR,initialBalance=result.InitialBalance,finalBalance=result.FinalBalance,maximumDrawdownR=result.MaximumDrawdownR,maximumDrawdownPercent=result.MaximumDrawdownPercent,
        longestLosingStreak=LongestLosses(result.Trades),events=result.EventCounts,
        yearly=result.Trades.GroupBy(t=>t.EntryTimeUtc.Year).Select(g=>new{year=g.Key,trades=g.Count(),netUsd=g.Sum(t=>t.NetProfitUsd),netR=g.Sum(t=>t.NetR)}).ToArray(),
        tradeList=result.Trades
    });
}
var output=new{schemaVersion="sto-victory-baseline-report-v1",sourceSha256=Sha256(args[0]),generatedAtUtc=DateTime.UtcNow,runs};
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);File.WriteAllText(args[1],JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"Baseline report written to {Path.GetFullPath(args[1])}.");

// 构建 UTC 时间。
static DateTime Utc(int year,int month,int day)=>new(year,month,day,0,0,0,DateTimeKind.Utc);
// 计算按顺序排列的成交中最大连续亏损笔数。
static int LongestLosses(IReadOnlyList<BacktestTrade> trades){var current=0;var maximum=0;foreach(var t in trades){current=t.NetProfitUsd<0?current+1:0;maximum=Math.Max(maximum,current);}return maximum;}
// 计算输入 CSV 的 SHA-256 校验值。
static string Sha256(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();}
// 读取 CSV 行情文件并映射为 Core MarketBar 列表（首行为表头，跳过）。
static List<MarketBar> ReadBars(string path){var result=new List<MarketBar>();var lines=File.ReadAllLines(path);for(var i=1;i<lines.Length;i++){var p=lines[i].Split(',');result.Add(new MarketBar(DateTime.Parse(p[0],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),double.Parse(p[1],CultureInfo.InvariantCulture),double.Parse(p[2],CultureInfo.InvariantCulture),double.Parse(p[3],CultureInfo.InvariantCulture),double.Parse(p[4],CultureInfo.InvariantCulture),long.Parse(p[5],CultureInfo.InvariantCulture)));}return result;}

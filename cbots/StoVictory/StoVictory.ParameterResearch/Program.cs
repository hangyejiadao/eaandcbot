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

if(args.Length!=2)throw new ArgumentException("Usage: StoVictory.ParameterResearch <input.csv> <output.json>");
// 读取开发区数据并逐组合运行规则回测，产出研究结果列表。
var bars=ReadBars(args[0]);var results=new List<ResearchResult>();var completed=0;
var trendValues=new[]{2.0,2.5,3.0};var ratioValues=new[]{0.382,0.5,0.618};var pullbackBarsValues=new[]{12,18,24};var thresholdValues=new[]{(Ob:80.0,Os:20.0),(Ob:75.0,Os:25.0),(Ob:70.0,Os:30.0)};var expiryValues=new[]{20,30};var baselines=new[]{StrategyBaseline.PriceConfirmation,StrategyBaseline.StochasticCross};
foreach(var trend in trendValues)foreach(var ratio in ratioValues)foreach(var pullbackBars in pullbackBarsValues)foreach(var threshold in thresholdValues)foreach(var expiry in expiryValues)foreach(var baseline in baselines)
{
    var parameters=new StrategyParameters(trend,ratio,pullbackBars,threshold.Ob,threshold.Os,expiry);var result=new RuleBacktestEngine().Run(bars,new BacktestSettings("EURUSD","h1",baseline,Utc(2018,1,1),Utc(2024,1,1),CostScenario.Baseline,parameters));
    results.Add(Summarize(parameters,baseline,result));completed++;if(completed%25==0)Console.WriteLine($"Completed {completed}/324");
}
foreach(var item in results)
{
    var neighbors=results.Where(other=>IsNeighbor(item,other,trendValues,ratioValues,pullbackBarsValues,thresholdValues,expiryValues)).Where(QualifiedNeighbor).ToArray();
    item.QualifiedNeighborCount=neighbors.Length;item.IsStable=item.IsEligible&&neighbors.Length>=3;
    if(item.IsStable){item.ClusterMedianExpectancyR=Median(neighbors.Select(x=>x.ExpectancyR).Append(item.ExpectancyR));item.ClusterMedianProfitFactor=Median(neighbors.Select(x=>x.ProfitFactor).Append(item.ProfitFactor));}
}
var chosen=results.Where(x=>x.IsStable).OrderByDescending(x=>x.ClusterMedianExpectancyR).ThenByDescending(x=>x.ClusterMedianProfitFactor).ThenByDescending(x=>x.PositiveYears).ThenBy(x=>x.MaximumDrawdownPercent).ThenByDescending(x=>x.Trades).ThenByDescending(x=>x.MinimumTrendAtr).ThenBy(x=>x.MaximumPullbackRatio).ThenBy(x=>x.MaximumPullbackBars).ThenByDescending(x=>x.Overbought).ThenBy(x=>x.FinalExtensionExpiryBars).ThenBy(x=>x.ConfigId,StringComparer.Ordinal).FirstOrDefault();
var output=new ResearchOutput("sto-victory-r1-v1",Sha256(args[0]),results.Count,results.Count(x=>x.IsEligible),results.Count(x=>x.IsStable),chosen?.ConfigId,results);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);File.WriteAllText(args[1],JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"R1 complete. Eligible={output.EligibleCount}, Stable={output.StableCount}, Chosen={output.ChosenConfigId??"none"}");

static ResearchResult Summarize(StrategyParameters p,StrategyBaseline baseline,BacktestResult result)
{
    int Event(string name)=>result.EventCounts.TryGetValue(name,out var value)?value:0;
    var wins=result.Trades.Where(t=>t.NetProfitUsd>0).ToArray();var losses=result.Trades.Where(t=>t.NetProfitUsd<0).ToArray();var grossProfit=wins.Sum(t=>t.NetProfitUsd);var grossLoss=-losses.Sum(t=>t.NetProfitUsd);var pf=grossLoss>0?grossProfit/grossLoss:0;var expectancy=result.Trades.Count>0?result.TotalR/result.Trades.Count:0;
    var yearly=Enumerable.Range(2018,6).Select(year=>new YearResult(year,result.Trades.Count(t=>t.EntryTimeUtc.Year==year),result.Trades.Where(t=>t.EntryTimeUtc.Year==year).Sum(t=>t.NetProfitUsd),result.Trades.Where(t=>t.EntryTimeUtc.Year==year).Sum(t=>t.NetR))).ToArray();var positiveYears=yearly.Count(y=>y.NetR>0);var positiveSum=yearly.Where(y=>y.NetR>0).Sum(y=>y.NetR);var maxContribution=positiveSum>0?yearly.Max(y=>Math.Max(0,y.NetR))/positiveSum:1;
    var longTrades=result.Trades.Count(t=>t.Direction==TrendDirection.DowntrendForLong);var shortTrades=result.Trades.Count-longTrades;var eligible=Event("CounterSwingArmed")>=120&&Event("FinalExtensionSeen")>=80&&Event("EntriesConfirmed")>=60&&result.Trades.Count>=50&&Math.Min(longTrades,shortTrades)>=15&&yearly.Count(y=>y.Trades>0)>=5&&expectancy>0&&pf>=1.05&&result.MaximumDrawdownPercent<=20&&LongestLosses(result.Trades)<=12&&positiveYears>=4&&maxContribution<=0.5;
    return new ResearchResult(p.BuildId(baseline),baseline.ToString(),p.MinimumTrendAtr,p.MaximumPullbackRatio,p.MaximumPullbackBars,p.Overbought,p.Oversold,p.FinalExtensionExpiryBars,Event("TrendQualified"),Event("CounterSwingArmed"),Event("FinalExtensionSeen"),Event("EntriesConfirmed"),Event("RiskRejected"),result.Trades.Count,longTrades,shortTrades,expectancy,pf,result.TotalR,result.FinalBalance,result.MaximumDrawdownPercent,LongestLosses(result.Trades),positiveYears,maxContribution,yearly,eligible);
}
// 近邻是否达到合格门槛：交易数与正期望均满足研究基线。
static bool QualifiedNeighbor(ResearchResult x)=>x.Trades>=40&&x.ExpectancyR>0&&x.ProfitFactor>=1.0;
// 判断两个配置是否为单维相邻（仅一个参数维度相差一步且基线相同）。
static bool IsNeighbor(ResearchResult a,ResearchResult b,double[] trends,double[] ratios,int[] pullbackBars,(double Ob,double Os)[] thresholds,int[] expiries)
{
    if(a.Baseline!=b.Baseline)return false;var distance=0;distance+=Math.Abs(Array.IndexOf(trends,a.MinimumTrendAtr)-Array.IndexOf(trends,b.MinimumTrendAtr));distance+=Math.Abs(Array.IndexOf(ratios,a.MaximumPullbackRatio)-Array.IndexOf(ratios,b.MaximumPullbackRatio));distance+=Math.Abs(Array.IndexOf(pullbackBars,a.MaximumPullbackBars)-Array.IndexOf(pullbackBars,b.MaximumPullbackBars));distance+=Math.Abs(Array.FindIndex(thresholds,x=>x.Ob==a.Overbought)-Array.FindIndex(thresholds,x=>x.Ob==b.Overbought));distance+=Math.Abs(Array.IndexOf(expiries,a.FinalExtensionExpiryBars)-Array.IndexOf(expiries,b.FinalExtensionExpiryBars));return distance==1;
}
// 计算数值序列的中位数。
static double Median(IEnumerable<double> values){var x=values.OrderBy(v=>v).ToArray();return x.Length%2==1?x[x.Length/2]:(x[x.Length/2-1]+x[x.Length/2])/2;}
// 计算按顺序排列的成交中最大连续亏损笔数。
static int LongestLosses(IReadOnlyList<BacktestTrade> trades){var c=0;var m=0;foreach(var t in trades){c=t.NetProfitUsd<0?c+1:0;m=Math.Max(m,c);}return m;}
// 构建 UTC 时间。
static DateTime Utc(int y,int m,int d)=>new(y,m,d,0,0,0,DateTimeKind.Utc);
// 计算输入 CSV 的 SHA-256 校验值，用于审计数据源。
static string Sha256(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();}
// 读取 CSV 行情文件并映射为 Core MarketBar 列表（首行为表头，跳过）。
static List<MarketBar> ReadBars(string path){var result=new List<MarketBar>();var lines=File.ReadAllLines(path);for(var i=1;i<lines.Length;i++){var p=lines[i].Split(',');result.Add(new MarketBar(DateTime.Parse(p[0],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),double.Parse(p[1],CultureInfo.InvariantCulture),double.Parse(p[2],CultureInfo.InvariantCulture),double.Parse(p[3],CultureInfo.InvariantCulture),double.Parse(p[4],CultureInfo.InvariantCulture),long.Parse(p[5],CultureInfo.InvariantCulture)));}return result;}

/// <summary>
/// 单个年度的回测分解：成交数、净盈亏与净 R。
/// </summary>
/// <param name="Year">年份。</param>
/// <param name="Trades">该年成交笔数。</param>
/// <param name="NetUsd">该年净盈亏（美元）。</param>
/// <param name="NetR">该年净 R 合计。</param>
sealed record YearResult(int Year,int Trades,double NetUsd,double NetR);

/// <summary>
/// 参数研究输出：记录数据源校验、组合规模、合格/稳定数量与冻结候选。
/// </summary>
/// <param name="SchemaVersion">输出模式版本标识。</param>
/// <param name="SourceSha256">输入行情文件的 SHA-256。</param>
/// <param name="CombinationCount">运行的总组合数。</param>
/// <param name="EligibleCount">满足资格门槛的组合数。</param>
/// <param name="StableCount">满足稳定门槛的组合数。</param>
/// <param name="ChosenConfigId">按冻结排序选出的唯一候选配置 ID；无候选时为 null。</param>
/// <param name="Results">全部组合的研究结果。</param>
sealed record ResearchOutput(string SchemaVersion,string SourceSha256,int CombinationCount,int EligibleCount,int StableCount,string? ChosenConfigId,IReadOnlyList<ResearchResult> Results);

/// <summary>
/// 单个参数组合的研究结果：配置、事件计数、业绩指标、年度分解与资格/稳定性判定。
/// </summary>
sealed class ResearchResult
{
    /// <summary>
    /// 用一次回测的汇总数据创建研究结果。
    /// </summary>
    /// <param name="configId">配置稳定标识。</param>
    /// <param name="baseline">入场确认基线。</param>
    /// <param name="minimumTrendAtr">最小趋势 ATR 倍数。</param>
    /// <param name="maximumPullbackRatio">最大回撤比例。</param>
    /// <param name="maximumPullbackBars">最大回撤 K 线数。</param>
    /// <param name="overbought">Sto 超买阈值。</param>
    /// <param name="oversold">Sto 超卖阈值。</param>
    /// <param name="finalExtensionExpiryBars">最终延伸有效 K 线数。</param>
    /// <param name="trendQualified">趋势合格事件数。</param>
    /// <param name="armed">回撤武装事件数。</param>
    /// <param name="finalExtensions">最终延伸事件数。</param>
    /// <param name="plannedTrades">计划成交数。</param>
    /// <param name="riskRejected">风控拒绝事件数。</param>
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
    /// <param name="yearly">年度分解。</param>
    /// <param name="isEligible">是否满足资格门槛。</param>
    public ResearchResult(string configId,string baseline,double minimumTrendAtr,double maximumPullbackRatio,int maximumPullbackBars,double overbought,double oversold,int finalExtensionExpiryBars,int trendQualified,int armed,int finalExtensions,int plannedTrades,int riskRejected,int trades,int longTrades,int shortTrades,double expectancyR,double profitFactor,double totalR,double finalBalance,double maximumDrawdownPercent,int longestLosingStreak,int positiveYears,double maximumPositiveYearContribution,IReadOnlyList<YearResult> yearly,bool isEligible){ConfigId=configId;Baseline=baseline;MinimumTrendAtr=minimumTrendAtr;MaximumPullbackRatio=maximumPullbackRatio;MaximumPullbackBars=maximumPullbackBars;Overbought=overbought;Oversold=oversold;FinalExtensionExpiryBars=finalExtensionExpiryBars;TrendQualified=trendQualified;Armed=armed;FinalExtensions=finalExtensions;PlannedTrades=plannedTrades;RiskRejected=riskRejected;Trades=trades;LongTrades=longTrades;ShortTrades=shortTrades;ExpectancyR=expectancyR;ProfitFactor=profitFactor;TotalR=totalR;FinalBalance=finalBalance;MaximumDrawdownPercent=maximumDrawdownPercent;LongestLosingStreak=longestLosingStreak;PositiveYears=positiveYears;MaximumPositiveYearContribution=maximumPositiveYearContribution;Yearly=yearly;IsEligible=isEligible;}
    /// <summary>配置稳定标识。</summary>
    public string ConfigId{get;}
    /// <summary>入场确认基线。</summary>
    public string Baseline{get;}
    /// <summary>最小趋势 ATR 倍数。</summary>
    public double MinimumTrendAtr{get;}
    /// <summary>最大回撤比例。</summary>
    public double MaximumPullbackRatio{get;}
    /// <summary>最大回撤 K 线数。</summary>
    public int MaximumPullbackBars{get;}
    /// <summary>Sto 超买阈值。</summary>
    public double Overbought{get;}
    /// <summary>Sto 超卖阈值。</summary>
    public double Oversold{get;}
    /// <summary>最终延伸有效 K 线数。</summary>
    public int FinalExtensionExpiryBars{get;}
    /// <summary>趋势合格事件数。</summary>
    public int TrendQualified{get;}
    /// <summary>回撤武装事件数。</summary>
    public int Armed{get;}
    /// <summary>最终延伸事件数。</summary>
    public int FinalExtensions{get;}
    /// <summary>计划成交数。</summary>
    public int PlannedTrades{get;}
    /// <summary>风控拒绝事件数。</summary>
    public int RiskRejected{get;}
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
    /// <summary>年度分解结果。</summary>
    public IReadOnlyList<YearResult> Yearly{get;}
    /// <summary>是否满足资格门槛。</summary>
    public bool IsEligible{get;}
    /// <summary>满足合格门槛的近邻数量。</summary>
    public int QualifiedNeighborCount{get;set;}
    /// <summary>是否满足稳定门槛。</summary>
    public bool IsStable{get;set;}
    /// <summary>稳定簇中位期望 R。</summary>
    public double ClusterMedianExpectancyR{get;set;}
    /// <summary>稳定簇中位盈利因子。</summary>
    public double ClusterMedianProfitFactor{get;set;}
}

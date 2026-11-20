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

if(args.Length!=2)throw new ArgumentException("Usage: StoVictory.V3Research <input.csv> <output.json>");
// 读取开发区数据并对 256 个冻结组合逐一运行规则回测。
var bars=ReadBars(args[0]);var results=new List<V3Result>();var completed=0;
var ratios=new[]{0.618,0.786};var pullbackBars=new[]{24,36};var thresholds=new[]{(Ob:80.0,Os:20.0),(Ob:75.0,Os:25.0)};var buffers=new[]{0.0,0.05};var extensionBars=new[]{30,40};var confirmBars=new[]{10,20};var exitEmas=new[]{20,50};var baselines=new[]{StrategyBaseline.PriceConfirmation,StrategyBaseline.StochasticCross};
foreach(var ratio in ratios)foreach(var pullback in pullbackBars)foreach(var threshold in thresholds)foreach(var buffer in buffers)foreach(var extension in extensionBars)foreach(var confirm in confirmBars)foreach(var exitEma in exitEmas)foreach(var baseline in baselines)
{
    var p=new StrategyParameters(3,ratio,pullback,threshold.Ob,threshold.Os,extension,buffer,confirm,exitEma);var result=new RuleBacktestEngine().Run(bars,new BacktestSettings("EURUSD","h1",baseline,Utc(2018,1,1),Utc(2024,1,1),CostScenario.Baseline,p));results.Add(Summarize(p,baseline,result));completed++;if(completed%32==0)Console.WriteLine($"Completed {completed}/256");
}
foreach(var item in results){var neighbors=results.Where(x=>IsNeighbor(item,x,ratios,pullbackBars,thresholds,buffers,extensionBars,confirmBars,exitEmas)).Where(x=>x.Trades>=30&&x.ExpectancyR>0&&x.ProfitFactor>=1).ToArray();item.QualifiedNeighborCount=neighbors.Length;item.IsStable=item.IsEligible&&neighbors.Length>=3;if(item.IsStable){item.ClusterMedianExpectancyR=Median(neighbors.Select(x=>x.ExpectancyR).Append(item.ExpectancyR));item.ClusterMedianProfitFactor=Median(neighbors.Select(x=>x.ProfitFactor).Append(item.ProfitFactor));}}
var chosen=results.Where(x=>x.IsStable).OrderByDescending(x=>x.ClusterMedianExpectancyR).ThenByDescending(x=>x.ClusterMedianProfitFactor).ThenByDescending(x=>x.PositiveYears).ThenBy(x=>x.MaximumDrawdownPercent).ThenByDescending(x=>x.Trades).ThenBy(x=>x.MaximumPullbackRatio).ThenBy(x=>x.MaximumPullbackBars).ThenByDescending(x=>x.Overbought).ThenByDescending(x=>x.FinalExtensionBufferAtr).ThenBy(x=>x.FinalExtensionExpiryBars).ThenBy(x=>x.EntryConfirmationExpiryBars).ThenBy(x=>x.ExitEmaPeriod).ThenBy(x=>x.ConfigId,StringComparer.Ordinal).FirstOrDefault();
var output=new V3Output("sto-victory-r3.1-v1",Sha256(args[0]),results.Count,results.Count(x=>x.IsEligible),results.Count(x=>x.IsStable),chosen?.ConfigId,chosen,results);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);File.WriteAllText(args[1],JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"R3.1 complete. Eligible={output.EligibleCount}, Stable={output.StableCount}, Chosen={output.ChosenConfigId??"none"}");

static V3Result Summarize(StrategyParameters p,StrategyBaseline baseline,BacktestResult r){int E(string n)=>r.EventCounts.TryGetValue(n,out var v)?v:0;var wins=r.Trades.Where(t=>t.NetProfitUsd>0).ToArray();var losses=r.Trades.Where(t=>t.NetProfitUsd<0).ToArray();var gp=wins.Sum(t=>t.NetProfitUsd);var gl=-losses.Sum(t=>t.NetProfitUsd);var pf=gl>0?gp/gl:0;var exp=r.Trades.Count>0?r.TotalR/r.Trades.Count:0;var yearly=Enumerable.Range(2018,6).Select(y=>new V3Year(y,r.Trades.Count(t=>t.EntryTimeUtc.Year==y),r.Trades.Where(t=>t.EntryTimeUtc.Year==y).Sum(t=>t.NetR))).ToArray();var positive=yearly.Count(y=>y.NetR>0);var posSum=yearly.Where(y=>y.NetR>0).Sum(y=>y.NetR);var contribution=posSum>0?yearly.Max(y=>Math.Max(0,y.NetR))/posSum:1;var longs=r.Trades.Count(t=>t.Direction==TrendDirection.DowntrendForLong);var shorts=r.Trades.Count-longs;var eligible=E("CounterSwingArmed")>=100&&E("FinalExtensionSeen")>=60&&E("EntriesConfirmed")>=40&&r.Trades.Count>=35&&Math.Min(longs,shorts)>=10&&yearly.Count(y=>y.Trades>0)>=5&&exp>0&&pf>=1.05&&r.MaximumDrawdownPercent<=20&&Longest(r.Trades)<=12&&positive>=4&&contribution<=0.5;return new V3Result(p.BuildV3Id(baseline),baseline.ToString(),p.MaximumPullbackRatio,p.MaximumPullbackBars,p.Overbought,p.Oversold,p.FinalExtensionBufferAtr,p.FinalExtensionExpiryBars,p.EntryConfirmationExpiryBars,p.ExitEmaPeriod,E("TrendQualified"),E("CounterSwingArmed"),E("FinalExtensionSeen"),E("EntriesConfirmed"),r.Trades.Count,longs,shorts,exp,pf,r.TotalR,r.FinalBalance,r.MaximumDrawdownPercent,Longest(r.Trades),positive,contribution,yearly,eligible);}
// 判断两个 V3 配置是否单维相邻且基线相同。
static bool IsNeighbor(V3Result a,V3Result b,double[] ratios,int[] pullbacks,(double Ob,double Os)[] thresholds,double[] buffers,int[] extensions,int[] confirms,int[] emas){if(a.Baseline!=b.Baseline)return false;var d=0;d+=Math.Abs(Array.IndexOf(ratios,a.MaximumPullbackRatio)-Array.IndexOf(ratios,b.MaximumPullbackRatio));d+=Math.Abs(Array.IndexOf(pullbacks,a.MaximumPullbackBars)-Array.IndexOf(pullbacks,b.MaximumPullbackBars));d+=Math.Abs(Array.FindIndex(thresholds,x=>x.Ob==a.Overbought)-Array.FindIndex(thresholds,x=>x.Ob==b.Overbought));d+=Math.Abs(Array.IndexOf(buffers,a.FinalExtensionBufferAtr)-Array.IndexOf(buffers,b.FinalExtensionBufferAtr));d+=Math.Abs(Array.IndexOf(extensions,a.FinalExtensionExpiryBars)-Array.IndexOf(extensions,b.FinalExtensionExpiryBars));d+=Math.Abs(Array.IndexOf(confirms,a.EntryConfirmationExpiryBars)-Array.IndexOf(confirms,b.EntryConfirmationExpiryBars));d+=Math.Abs(Array.IndexOf(emas,a.ExitEmaPeriod)-Array.IndexOf(emas,b.ExitEmaPeriod));return d==1;}
// 计算数值序列的中位数。
static double Median(IEnumerable<double> v){var x=v.OrderBy(y=>y).ToArray();return x.Length%2==1?x[x.Length/2]:(x[x.Length/2-1]+x[x.Length/2])/2;}
// 计算按顺序排列的成交中最大连续亏损笔数。
static int Longest(IReadOnlyList<BacktestTrade> trades){var c=0;var m=0;foreach(var t in trades){c=t.NetProfitUsd<0?c+1:0;m=Math.Max(m,c);}return m;}
// 构建 UTC 时间；计算输入 CSV 的 SHA-256 校验值。
static DateTime Utc(int y,int m,int d)=>new(y,m,d,0,0,0,DateTimeKind.Utc);static string Sha256(string p){using var s=File.OpenRead(p);return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();}
// 读取 CSV 行情文件并映射为 Core MarketBar 列表（首行为表头，跳过）。
static List<MarketBar> ReadBars(string path){var r=new List<MarketBar>();var lines=File.ReadAllLines(path);for(var i=1;i<lines.Length;i++){var p=lines[i].Split(',');r.Add(new MarketBar(DateTime.Parse(p[0],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),double.Parse(p[1],CultureInfo.InvariantCulture),double.Parse(p[2],CultureInfo.InvariantCulture),double.Parse(p[3],CultureInfo.InvariantCulture),double.Parse(p[4],CultureInfo.InvariantCulture),long.Parse(p[5],CultureInfo.InvariantCulture)));}return r;}

/// <summary>
/// 单个年度的 V3 回测分解：成交数与净 R。
/// </summary>
/// <param name="Year">年份。</param>
/// <param name="Trades">该年成交笔数。</param>
/// <param name="NetR">该年净 R 合计。</param>
sealed record V3Year(int Year,int Trades,double NetR);

/// <summary>
/// V3 参数研究输出：数据源校验、组合规模、合格/稳定数量与冻结候选。
/// </summary>
/// <param name="SchemaVersion">输出模式版本标识。</param>
/// <param name="SourceSha256">输入行情文件的 SHA-256。</param>
/// <param name="CombinationCount">运行的总组合数。</param>
/// <param name="EligibleCount">满足资格门槛的组合数。</param>
/// <param name="StableCount">满足稳定门槛的组合数。</param>
/// <param name="ChosenConfigId">冻结候选配置 ID；无候选时为 null。</param>
/// <param name="Chosen">冻结候选的完整结果；无候选时为 null。</param>
/// <param name="Results">全部组合的研究结果。</param>
sealed record V3Output(string SchemaVersion,string SourceSha256,int CombinationCount,int EligibleCount,int StableCount,string? ChosenConfigId,V3Result? Chosen,IReadOnlyList<V3Result> Results);

/// <summary>
/// 单个 V3 参数组合的研究结果：配置、事件计数、业绩指标、年度分解与资格/稳定性判定。
/// </summary>
sealed class V3Result
{
    /// <summary>
    /// 用一次回测的汇总数据创建 V3 研究结果。
    /// </summary>
    /// <param name="id">配置稳定标识。</param>
    /// <param name="baseline">入场确认基线。</param>
    /// <param name="ratio">最大回撤比例。</param>
    /// <param name="pullback">最大回撤 K 线数。</param>
    /// <param name="ob">Sto 超买阈值。</param>
    /// <param name="os">Sto 超卖阈值。</param>
    /// <param name="buffer">最终延伸 ATR 缓冲。</param>
    /// <param name="extension">最终延伸有效 K 线数。</param>
    /// <param name="confirm">入场确认有效 K 线数。</param>
    /// <param name="ema">退出 EMA 周期。</param>
    /// <param name="trends">趋势合格事件数。</param>
    /// <param name="armed">回撤武装事件数。</param>
    /// <param name="finals">最终延伸事件数。</param>
    /// <param name="plans">计划成交数。</param>
    /// <param name="trades">实际成交笔数。</param>
    /// <param name="longs">多单笔数。</param>
    /// <param name="shorts">空单笔数。</param>
    /// <param name="exp">每笔期望 R。</param>
    /// <param name="pf">盈利因子。</param>
    /// <param name="total">总 R。</param>
    /// <param name="balance">期末余额。</param>
    /// <param name="dd">最大回撤百分比。</param>
    /// <param name="streak">最长连续亏损笔数。</param>
    /// <param name="positive">正收益年份数。</param>
    /// <param name="contribution">最大正收益年度贡献比例。</param>
    /// <param name="yearly">年度分解。</param>
    /// <param name="eligible">是否满足资格门槛。</param>
    public V3Result(string id,string baseline,double ratio,int pullback,double ob,double os,double buffer,int extension,int confirm,int ema,int trends,int armed,int finals,int plans,int trades,int longs,int shorts,double exp,double pf,double total,double balance,double dd,int streak,int positive,double contribution,IReadOnlyList<V3Year> yearly,bool eligible){ConfigId=id;Baseline=baseline;MaximumPullbackRatio=ratio;MaximumPullbackBars=pullback;Overbought=ob;Oversold=os;FinalExtensionBufferAtr=buffer;FinalExtensionExpiryBars=extension;EntryConfirmationExpiryBars=confirm;ExitEmaPeriod=ema;TrendQualified=trends;Armed=armed;FinalExtensions=finals;PlannedTrades=plans;Trades=trades;LongTrades=longs;ShortTrades=shorts;ExpectancyR=exp;ProfitFactor=pf;TotalR=total;FinalBalance=balance;MaximumDrawdownPercent=dd;LongestLosingStreak=streak;PositiveYears=positive;MaximumPositiveYearContribution=contribution;Yearly=yearly;IsEligible=eligible;}
    /// <summary>配置稳定标识。</summary>
    public string ConfigId{get;}
    /// <summary>入场确认基线。</summary>
    public string Baseline{get;}
    /// <summary>最大回撤比例。</summary>
    public double MaximumPullbackRatio{get;}
    /// <summary>最大回撤 K 线数。</summary>
    public int MaximumPullbackBars{get;}
    /// <summary>Sto 超买阈值。</summary>
    public double Overbought{get;}
    /// <summary>Sto 超卖阈值。</summary>
    public double Oversold{get;}
    /// <summary>最终延伸 ATR 缓冲。</summary>
    public double FinalExtensionBufferAtr{get;}
    /// <summary>最终延伸有效 K 线数。</summary>
    public int FinalExtensionExpiryBars{get;}
    /// <summary>入场确认有效 K 线数。</summary>
    public int EntryConfirmationExpiryBars{get;}
    /// <summary>退出 EMA 周期。</summary>
    public int ExitEmaPeriod{get;}
    /// <summary>趋势合格事件数。</summary>
    public int TrendQualified{get;}
    /// <summary>回撤武装事件数。</summary>
    public int Armed{get;}
    /// <summary>最终延伸事件数。</summary>
    public int FinalExtensions{get;}
    /// <summary>计划成交数。</summary>
    public int PlannedTrades{get;}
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
    public IReadOnlyList<V3Year> Yearly{get;}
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

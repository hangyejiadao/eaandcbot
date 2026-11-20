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

if(args.Length!=2)throw new ArgumentException("Usage: StoVictory.M5Research <input.csv> <output.json>");
// 读取 M5 开发数据并对 16 个冻结组合逐一运行规则回测。
var bars=ReadBars(args[0]);var thresholds=new[]{(Ob:80.0,Os:20.0),(Ob:75.0,Os:25.0)};var trends=new[]{3.0,4.0};var confirmations=new[]{10,20};var extensions=new[]{FinalExtensionMode.CloseBreak,FinalExtensionMode.WickBreak};var results=new List<M5Result>();
foreach(var threshold in thresholds)foreach(var trend in trends)foreach(var confirmation in confirmations)foreach(var extension in extensions)results.Add(Run(bars,threshold.Ob,threshold.Os,trend,confirmation,extension));
foreach(var item in results){var neighbors=results.Where(other=>Neighbor(item,other,thresholds,trends,confirmations,extensions)).Where(other=>other.Trades>=240&&other.ExpectancyR>0&&other.ProfitFactor>=1).ToArray();item.QualifiedNeighborCount=neighbors.Length;item.IsStable=item.IsEligible&&neighbors.Length>=2;if(item.IsStable){item.ClusterMedianRecentExpectancyR=Median(neighbors.Select(x=>x.RecentExpectancyR).Append(item.RecentExpectancyR));item.ClusterMedianExpectancyR=Median(neighbors.Select(x=>x.ExpectancyR).Append(item.ExpectancyR));}}
var output=new M5Output("sto-victory-r7.2-m5-research-v1",Sha(args[0]),results.Count,results.Count(x=>x.IsEligible),results.Count(x=>x.IsStable),results);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);File.WriteAllText(args[1],JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"R7.2 complete. Combinations={results.Count}, Eligible={output.EligibleCount}, Stable={output.StableCount}");
// 运行单个组合的回测并汇总资格指标。
static M5Result Run(IReadOnlyList<MarketBar> bars,double ob,double os,double trend,int confirmation,FinalExtensionMode extension){var p=new StrategyParameters(trend,0.786,36,ob,os,30,0,confirmation,20,extension,StochasticExtremeMode.PostExtension);var r=new RuleBacktestEngine().Run(bars,new BacktestSettings("EURUSD","m5",StrategyBaseline.StochasticCross,Utc(2018,1,1),Utc(2025,1,1),CostScenario.Baseline,p,TightStopPolicy.Reject));var total=Summary(r.Trades);var recent=Summary(r.Trades.Where(t=>t.EntryTimeUtc.Year>=2022));var yearly=Enumerable.Range(2018,7).Select(y=>Year(y,r.Trades.Where(t=>t.EntryTimeUtc.Year==y))).ToArray();var pos=yearly.Count(y=>y.NetR>0);var posSum=yearly.Where(y=>y.NetR>0).Sum(y=>y.NetR);var contribution=posSum>0?yearly.Max(y=>Math.Max(0,y.NetR))/posSum:1;var longs=r.Trades.Count(t=>t.Direction==TrendDirection.DowntrendForLong);var shorts=r.Trades.Count-longs;var eligible=r.Trades.Count>=280&&Math.Min(longs,shorts)>=80&&yearly.All(y=>y.Trades>0)&&pos>=5&&total.ExpectancyR>0&&total.ProfitFactor>=1.10&&r.MaximumDrawdownPercent<=15&&Longest(r.Trades)<=10&&yearly.Where(y=>y.Year>=2022).All(y=>y.Trades>=30)&&recent.ExpectancyR>0&&recent.ProfitFactor>=1.05&&yearly.Count(y=>y.Year>=2022&&y.NetR>0)>=2&&contribution<=0.30;return new M5Result(string.Format(CultureInfo.InvariantCulture,"STOV5M5|OB={0:F0}|OS={1:F0}|TrendAtr={2:F1}|ConfirmBars={3}|Extension={4}",ob,os,trend,confirmation,extension),ob,os,trend,confirmation,extension.ToString(),r.Trades.Count,longs,shorts,total.ExpectancyR,total.ProfitFactor,r.TotalR,r.FinalBalance,r.MaximumDrawdownPercent,Longest(r.Trades),pos,contribution,recent.Trades,recent.ExpectancyR,recent.ProfitFactor,recent.TotalR,yearly,r.EventCounts,eligible);}
// 判断两个组合是否单维相邻。
static bool Neighbor(M5Result a,M5Result b,(double Ob,double Os)[] thresholds,double[] trends,int[] confirmations,FinalExtensionMode[] extensions){var d=0;d+=Math.Abs(Array.FindIndex(thresholds,x=>x.Ob==a.Overbought)-Array.FindIndex(thresholds,x=>x.Ob==b.Overbought));d+=Math.Abs(Array.IndexOf(trends,a.MinimumTrendAtr)-Array.IndexOf(trends,b.MinimumTrendAtr));d+=Math.Abs(Array.IndexOf(confirmations,a.EntryConfirmationExpiryBars)-Array.IndexOf(confirmations,b.EntryConfirmationExpiryBars));d+=Math.Abs(Array.IndexOf(extensions,Enum.Parse<FinalExtensionMode>(a.ExtensionMode))-Array.IndexOf(extensions,Enum.Parse<FinalExtensionMode>(b.ExtensionMode)));return d==1;}
// 汇总一组成交的笔数、期望 R、盈利因子与总 R。
static TradeSummary Summary(IEnumerable<BacktestTrade> source){var t=source.ToArray();var net=t.Sum(x=>x.NetR);var gp=t.Where(x=>x.NetProfitUsd>0).Sum(x=>x.NetProfitUsd);var gl=-t.Where(x=>x.NetProfitUsd<0).Sum(x=>x.NetProfitUsd);return new(t.Length,t.Length==0?0:net/t.Length,gl>0?gp/gl:0,net);}
// 汇总指定年份的成交表现。
static YearSummary Year(int year,IEnumerable<BacktestTrade> source){var s=Summary(source);return new(year,s.Trades,s.ExpectancyR,s.ProfitFactor,s.TotalR);}
// 计算按顺序排列的成交中最大连续亏损笔数。
static int Longest(IReadOnlyList<BacktestTrade> trades){var c=0;var m=0;foreach(var t in trades){c=t.NetProfitUsd<0?c+1:0;m=Math.Max(m,c);}return m;}
// 计算数值序列的中位数。
static double Median(IEnumerable<double> source){var a=source.OrderBy(x=>x).ToArray();return a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2;}
// 构建 UTC 时间；计算输入 CSV 的 SHA-256 校验值。
static DateTime Utc(int y,int m,int d)=>new(y,m,d,0,0,0,DateTimeKind.Utc);static string Sha(string p)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))).ToLowerInvariant();
// 读取 CSV 行情文件并映射为 Core MarketBar 列表（首行为表头，跳过）。
static List<MarketBar> ReadBars(string path){var r=new List<MarketBar>();using var reader=new StreamReader(path);_=reader.ReadLine();while(reader.ReadLine() is {} line){var p=line.Split(',');r.Add(new MarketBar(DateTime.Parse(p[0],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),double.Parse(p[1],CultureInfo.InvariantCulture),double.Parse(p[2],CultureInfo.InvariantCulture),double.Parse(p[3],CultureInfo.InvariantCulture),double.Parse(p[4],CultureInfo.InvariantCulture),long.Parse(p[5],CultureInfo.InvariantCulture)));}return r;}

/// <summary>
/// 一组成交的汇总：笔数、期望 R、盈利因子与总 R。
/// </summary>
/// <param name="Trades">成交笔数。</param>
/// <param name="ExpectancyR">每笔期望 R。</param>
/// <param name="ProfitFactor">盈利因子。</param>
/// <param name="TotalR">总 R。</param>
sealed record TradeSummary(int Trades,double ExpectancyR,double ProfitFactor,double TotalR);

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
/// M5 参数研究输出：数据源校验、组合规模、合格/稳定数量与全部组合结果。
/// </summary>
/// <param name="SchemaVersion">输出模式版本标识。</param>
/// <param name="SourceSha256">输入行情文件的 SHA-256。</param>
/// <param name="CombinationCount">运行的组合数。</param>
/// <param name="EligibleCount">满足资格门槛的组合数。</param>
/// <param name="StableCount">满足稳定门槛的组合数。</param>
/// <param name="Results">全部组合的研究结果。</param>
sealed record M5Output(string SchemaVersion,string SourceSha256,int CombinationCount,int EligibleCount,int StableCount,IReadOnlyList<M5Result> Results);

/// <summary>
/// 单个 M5 组合的研究结果：配置、业绩指标、近年表现、年度分解与资格/稳定性判定。
/// </summary>
sealed class M5Result
{
    /// <summary>
    /// 用一次回测的汇总数据创建 M5 研究结果。
    /// </summary>
    /// <param name="id">配置稳定标识。</param>
    /// <param name="ob">Sto 超买阈值。</param>
    /// <param name="os">Sto 超卖阈值。</param>
    /// <param name="trend">最小趋势 ATR 倍数。</param>
    /// <param name="confirmation">入场确认有效 K 线数。</param>
    /// <param name="extension">最终延伸模式。</param>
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
    /// <param name="recentTrades">近年（2022 起）成交笔数。</param>
    /// <param name="recentExp">近年每笔期望 R。</param>
    /// <param name="recentPf">近年盈利因子。</param>
    /// <param name="recentTotal">近年总 R。</param>
    /// <param name="yearly">年度分解。</param>
    /// <param name="events">信号链事件计数。</param>
    /// <param name="eligible">是否满足资格门槛。</param>
    public M5Result(string id,double ob,double os,double trend,int confirmation,string extension,int trades,int longs,int shorts,double exp,double pf,double total,double balance,double dd,int streak,int positive,double contribution,int recentTrades,double recentExp,double recentPf,double recentTotal,IReadOnlyList<YearSummary> yearly,IReadOnlyDictionary<string,int> events,bool eligible){ConfigId=id;Overbought=ob;Oversold=os;MinimumTrendAtr=trend;EntryConfirmationExpiryBars=confirmation;ExtensionMode=extension;Trades=trades;LongTrades=longs;ShortTrades=shorts;ExpectancyR=exp;ProfitFactor=pf;TotalR=total;FinalBalance=balance;MaximumDrawdownPercent=dd;LongestLosingStreak=streak;PositiveYears=positive;MaximumPositiveYearContribution=contribution;RecentTrades=recentTrades;RecentExpectancyR=recentExp;RecentProfitFactor=recentPf;RecentTotalR=recentTotal;Yearly=yearly;EventCounts=events;IsEligible=eligible;}
    /// <summary>配置稳定标识。</summary>
    public string ConfigId{get;}
    /// <summary>Sto 超买阈值。</summary>
    public double Overbought{get;}
    /// <summary>Sto 超卖阈值。</summary>
    public double Oversold{get;}
    /// <summary>最小趋势 ATR 倍数。</summary>
    public double MinimumTrendAtr{get;}
    /// <summary>入场确认有效 K 线数。</summary>
    public int EntryConfirmationExpiryBars{get;}
    /// <summary>最终延伸模式。</summary>
    public string ExtensionMode{get;}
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

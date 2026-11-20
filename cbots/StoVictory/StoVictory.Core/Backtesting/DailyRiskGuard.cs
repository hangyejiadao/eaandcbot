using System;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 日内风控守卫：按 UTC 自然日重置，限制每日回撤（0.50%）与最大连续亏损笔数（3）。
/// 触发任意限制后禁止新开仓，直到进入新的 UTC 日。
/// </summary>
public sealed class DailyRiskGuard
{
    private DateTime _dayUtc;
    private double _dayStartEquity;
    private int _consecutiveLosses;

    /// <summary>
    /// 使用初始 UTC 日期和初始权益创建守卫实例。
    /// </summary>
    /// <param name="initialUtc">初始时间，用于确定首个 UTC 交易日。</param>
    /// <param name="initialEquity">初始账户权益，作为当日回撤基准。</param>
    public DailyRiskGuard(DateTime initialUtc,double initialEquity){_dayUtc=initialUtc.Date;_dayStartEquity=initialEquity;}

    /// <summary>
    /// 判断当前时刻是否允许新开仓；不修改任何内部状态。
    /// </summary>
    /// <param name="utc">当前 UTC 时间。</param>
    /// <param name="equity">当前账户权益。</param>
    /// <param name="reason">输出拒绝原因；允许时为 "Allowed"。</param>
    /// <returns>允许开仓返回 true，否则返回 false。</returns>
    public bool CanOpen(DateTime utc,double equity,out string reason){ResetIfNeeded(utc,equity);if(_dayStartEquity-equity>=_dayStartEquity*0.005){reason="DailyLossLocked";return false;}if(_consecutiveLosses>=3){reason="ConsecutiveLossLocked";return false;}reason="Allowed";return true;}

    /// <summary>
    /// 记录一笔已平仓交易，并更新当日连续亏损计数；盈利交易清零、亏损交易递增、零盈亏保持。
    /// </summary>
    /// <param name="utc">平仓时的 UTC 时间。</param>
    /// <param name="equityAfter">平仓后的账户权益。</param>
    /// <param name="netProfit">该笔交易的净盈亏（美元）。</param>
    public void RecordClosedTrade(DateTime utc,double equityAfter,double netProfit){ResetIfNeeded(utc,equityAfter-netProfit);_consecutiveLosses=netProfit<0?_consecutiveLosses+1:netProfit>0?0:_consecutiveLosses;}

    /// <summary>
    /// 跨 UTC 自然日时重置当日起始权益与连续亏损计数。
    /// </summary>
    /// <param name="utc">当前 UTC 时间。</param>
    /// <param name="equity">当前账户权益，跨日时作为新的当日基准。</param>
    private void ResetIfNeeded(DateTime utc,double equity){if(utc.Date==_dayUtc)return;_dayUtc=utc.Date;_dayStartEquity=equity;_consecutiveLosses=0;}
}

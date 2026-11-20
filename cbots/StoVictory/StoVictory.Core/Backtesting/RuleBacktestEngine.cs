using System;
using System.Collections.Generic;
using System.Linq;
using StoVictory.Core.Domain;
using StoVictory.Core.Indicators;
using StoVictory.Core.Patterns;
using StoVictory.Core.Signals;

namespace StoVictory.Core.Backtesting;

/// <summary>
/// 事件驱动的确定性回测引擎：按时间顺序处理指标、形态状态机、入场确认、持仓退出、
/// 成本、风控与仓位模型，严格使用已收盘 K 线和“下一可成交价格”口径。
/// </summary>
public sealed class RuleBacktestEngine
{
    /// <summary>
    /// 在指定数据与配置上运行一次完整回测。
    /// </summary>
    /// <param name="allBars">按时间升序排列的完整历史 K 线列表。</param>
    /// <param name="settings">回测配置；内部会先调用 <see cref="BacktestSettings.Validate"/>。</param>
    /// <returns>包含成交、事件计数与账户统计的回测结果。</returns>
    /// <exception cref="ArgumentNullException">allBars 为 null 时抛出。</exception>
    /// <exception cref="ArgumentException">K 线时间未严格升序时抛出。</exception>
    public BacktestResult Run(IReadOnlyList<MarketBar> allBars, BacktestSettings settings)
    {
        if (allBars is null) throw new ArgumentNullException(nameof(allBars));
        settings.Validate();
        var warmupFrom = settings.FromUtc.AddDays(-100);
        var bars = allBars.Where(b => b.OpenTimeUtc >= warmupFrom && b.OpenTimeUtc < settings.ToUtcExclusive).ToArray();
        if (bars.Length < 100) return new BacktestResult(Array.Empty<BacktestTrade>(), new Dictionary<string,int>{{"InsufficientBars",1}}, 10000, 10000, 0, 0, 0);
        for (var i = 1; i < bars.Length; i++) if (bars[i].OpenTimeUtc <= bars[i-1].OpenTimeUtc) throw new ArgumentException("Bars must be strictly ascending.");
        var parameters=settings.Parameters??StrategyParameters.V1;var atr = WilderAtrCalculator.Calculate(bars); var ema50 = EmaCalculator.Calculate(bars,50); var emaExit = EmaCalculator.Calculate(bars,parameters.ExitEmaPeriod); var stochastic = StochasticCalculator.Calculate(bars); var pivots = PivotDetector.Detect(bars);
        var machine = new SetupStateMachine(settings.Symbol,settings.TimeFrame,settings.Baseline,parameters); var registry = new SignalRegistry();
        var trades = new List<BacktestTrade>(); var counts = new Dictionary<string,int>(StringComparer.Ordinal); Position? position = null; PendingEntry? pendingEntry = null; PendingExit? pendingExit = null;
        var costs = new ExecutionCostModel(CostProfile.For(settings.CostScenario)); var balance=10000.0; var peakBalance=balance; var maxDrawdownPercent=0.0; var riskGuard=new DailyRiskGuard(bars[0].OpenTimeUtc,balance);
        for (var index=0; index<bars.Length; index++)
        {
            var bar=bars[index];
            if(bar.OpenTimeUtc<settings.FromUtc) continue;
            if (position is not null)
            {
                var halfSpread=costs.Profile.SpreadPips/2*ExecutionCostModel.PipSize; var sideOpen=bar.Open+(position.IsLong?-halfSpread:halfSpread);
                var gapStopped = position.IsLong ? sideOpen <= position.StopPrice : sideOpen >= position.StopPrice;
                if (gapStopped) { Close(position,index,costs.StopFill(position.StopPrice,position.IsLong,sideOpen),BacktestExitReason.Stop); position=null; pendingExit=null; machine.EnterCooldown(index,"Stop"); continue; }
                if (pendingExit is not null && pendingExit.ExecutionIndex==index) { Close(position,index,costs.ExitPrice(bar.Open,position.IsLong),pendingExit.Reason); position=null; pendingExit=null; machine.EnterCooldown(index,"RuleExit"); continue; }
                var sideExtreme=position.IsLong?bar.Low-halfSpread:bar.High+halfSpread; var stopped = position.IsLong ? sideExtreme <= position.StopPrice : sideExtreme >= position.StopPrice;
                if (stopped) { Close(position,index,costs.StopFill(position.StopPrice,position.IsLong,sideOpen),BacktestExitReason.Stop); position=null; pendingExit=null; machine.EnterCooldown(index,"Stop"); continue; }
            }
            if (position is null && pendingEntry is not null && pendingEntry.ExecutionIndex==index)
            {
                var entry=costs.EntryPrice(bar.Open,pendingEntry.IsLong); var rawStop=pendingEntry.IsLong ? pendingEntry.Anchor-0.10*pendingEntry.Atr : pendingEntry.Anchor+0.10*pendingEntry.Atr; var stop=StopLossPlanner.Apply(entry,rawStop,pendingEntry.IsLong,costs.Profile.SpreadPips,settings.StopPolicy); if(stop!=rawStop)Increment("StopWidenedToCostFloor"); var sizing=PositionSizer.Calculate(balance,entry,stop,costs.Profile.SpreadPips); var accountAllowed=riskGuard.CanOpen(bar.OpenTimeUtc,balance,out var accountReason);
                var valid=((pendingEntry.IsLong&&entry>stop)||(!pendingEntry.IsLong&&entry<stop)) && sizing.IsAllowed && accountAllowed;
                if (valid) { position=new Position(pendingEntry.SignalId,pendingEntry.Direction,index,entry,stop,sizing.VolumeUnits,balance*0.001); machine.MarkPositionOpen(index); Increment("PositionsOpened"); }
                else { machine.EnterCooldown(index,"RiskRejected"); Increment(!accountAllowed?accountReason:sizing.Reason); }
                pendingEntry=null;
                if (position is not null)
                {
                    var halfSpread=costs.Profile.SpreadPips/2*ExecutionCostModel.PipSize; var sideExtreme=position.IsLong?bar.Low-halfSpread:bar.High+halfSpread;
                    var stopped=position.IsLong ? sideExtreme<=position.StopPrice : sideExtreme>=position.StopPrice;
                    if(stopped){Close(position,index,costs.StopFill(position.StopPrice,position.IsLong,bar.Open+(position.IsLong?-halfSpread:halfSpread)),BacktestExitReason.Stop);position=null;machine.EnterCooldown(index,"EntryBarStop");continue;}
                }
            }
            if (position is not null)
            {
                var exit=ExitRuleEvaluator.Evaluate(position.Direction,bars,emaExit,position.EntryIndex,index);
                if(exit.ShouldExit && exit.PlannedExitIndex is not null) pendingExit=new PendingExit(exit.PlannedExitIndex.Value,Map(exit.Reason));
                continue;
            }
            var trend=TrendQualifier.Evaluate(bars,atr,ema50,pivots,index,parameters); var activeTrend=machine.Snapshot.Trend??trend;
            var pullback=PullbackDetector.Evaluate(bars,stochastic.SlowK,activeTrend,index,parameters); var before=machine.Snapshot.State; var snapshot=machine.Process(index,bar,atr[index],trend,pullback);
            if(snapshot.State!=before) Increment(snapshot.Reason);
            if(before==SetupState.FinalExtensionSeen && snapshot.State==SetupState.FinalExtensionSeen)
            {
                var decision=EntryRuleEvaluator.Evaluate(snapshot,settings.Baseline,parameters,bars,stochastic.SlowK,stochastic.PercentD,index);
                if(decision.IsConfirmed && snapshot.SignalId is not null && registry.TryRegister(snapshot.SignalId))
                {
                    machine.MarkEntryConfirmed(index); pendingEntry=new PendingEntry(snapshot.SignalId,snapshot.Trend!.Direction,decision.PlannedEntryIndex!.Value,decision.ProtectiveAnchor!.Value,atr[index]); Increment("EntriesConfirmed");
                }
            }
        }
        if(position is not null) Close(position,bars.Length-1,costs.ExitPrice(bars[^1].Close,position.IsLong),BacktestExitReason.EndOfData);
        var total=trades.Sum(t=>t.NetR); var equityR=0.0; var peakR=0.0; var maxDdR=0.0; foreach(var trade in trades){equityR+=trade.NetR;peakR=Math.Max(peakR,equityR);maxDdR=Math.Max(maxDdR,peakR-equityR);}
        return new BacktestResult(trades,counts,10000,balance,total,maxDdR,maxDrawdownPercent);

        // 事件计数：累计指定事件键的出现次数。
        void Increment(string key){counts.TryGetValue(key,out var value);counts[key]=value+1;}
        // 平仓结算：计算毛盈亏、佣金、掉期与净 R，更新余额、回撤、风控守卫并记录成交。
        void Close(Position p,int exitIndex,double exitPrice,BacktestExitReason reason){var grossPerUnit=p.IsLong?exitPrice-p.EntryPrice:p.EntryPrice-exitPrice;var gross=grossPerUnit*p.VolumeUnits;var commission=costs.Commission(p.VolumeUnits);var swap=costs.Swap(p.VolumeUnits,bars[p.EntryIndex].OpenTimeUtc,bars[exitIndex].OpenTimeUtc);var net=gross-commission-swap;var netR=net/p.RiskAmount;balance+=net;riskGuard.RecordClosedTrade(bars[exitIndex].OpenTimeUtc,balance,net);peakBalance=Math.Max(peakBalance,balance);var dd=peakBalance-balance;maxDrawdownPercent=Math.Max(maxDrawdownPercent,peakBalance>0?dd/peakBalance*100:0);trades.Add(new BacktestTrade(p.SignalId,p.Direction,bars[p.EntryIndex].OpenTimeUtc,p.EntryPrice,p.StopPrice,p.VolumeUnits,bars[exitIndex].OpenTimeUtc,exitPrice,reason,gross,commission,swap,net,netR,exitIndex-p.EntryIndex));Increment("TradesClosed");}
    }

    /// <summary>
    /// 将信号层退出原因映射为回测成交的退出原因。
    /// </summary>
    /// <param name="reason">信号层退出原因。</param>
    /// <returns>对应的回测退出原因。</returns>
    /// <exception cref="ArgumentOutOfRangeException">遇到未知退出原因时抛出。</exception>
    private static BacktestExitReason Map(ExitReason reason)=>reason switch{ExitReason.EmaCross=>BacktestExitReason.EmaCross,ExitReason.Time=>BacktestExitReason.Time,ExitReason.EmaAndTime=>BacktestExitReason.EmaAndTime,_=>throw new ArgumentOutOfRangeException(nameof(reason))};

    /// <summary>
    /// 已确认但尚未执行的入场请求，等待计划执行索引处的下一可成交价格。
    /// </summary>
    /// <param name="SignalId">触发该入场的信号稳定标识。</param>
    /// <param name="Direction">策略方向。</param>
    /// <param name="ExecutionIndex">计划执行的 K 线索引。</param>
    /// <param name="Anchor">用于计算硬止损的最终延伸锚点价格。</param>
    /// <param name="Atr">入场时的 ATR 值，用于派生原始止损距离。</param>
    private sealed record PendingEntry(string SignalId,TrendDirection Direction,int ExecutionIndex,double Anchor,double Atr)
    {
        /// <summary>是否为多单（下跌趋势形态）。</summary>
        public bool IsLong=>Direction==TrendDirection.DowntrendForLong;
    }

    /// <summary>
    /// 已排定但尚未执行的退出请求。
    /// </summary>
    /// <param name="ExecutionIndex">计划执行的 K 线索引。</param>
    /// <param name="Reason">退出原因。</param>
    private sealed record PendingExit(int ExecutionIndex,BacktestExitReason Reason);

    /// <summary>
    /// 回测期间的活动策略仓位。
    /// </summary>
    /// <param name="SignalId">触发该仓位的信号稳定标识。</param>
    /// <param name="Direction">策略方向。</param>
    /// <param name="EntryIndex">入场 K 线索引。</param>
    /// <param name="EntryPrice">入场成交价格。</param>
    /// <param name="StopPrice">挂设的硬止损价格。</param>
    /// <param name="VolumeUnits">交易量（基础货币单位）。</param>
    /// <param name="RiskAmount">按权益计算的计划风险金额（美元）。</param>
    private sealed record Position(string SignalId,TrendDirection Direction,int EntryIndex,double EntryPrice,double StopPrice,double VolumeUnits,double RiskAmount)
    {
        /// <summary>是否为多单（下跌趋势形态）。</summary>
        public bool IsLong=>Direction==TrendDirection.DowntrendForLong;
    }
}

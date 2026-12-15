using System;
using System.Collections.Generic;

namespace GoldAsianBreakoutBot.Core
{
    /// <summary>
    /// 历史回测单笔模拟成交记录。
    /// </summary>
    /// <param name="EntryTimeUtc">入场 UTC 时间。</param>
    /// <param name="ExitTimeUtc">出场 UTC 时间。</param>
    /// <param name="Direction">交易方向。</param>
    /// <param name="EntryPrice">入场价格。</param>
    /// <param name="StopLossPrice">止损价格。</param>
    /// <param name="TakeProfitPrice">止盈价格。</param>
    /// <param name="NetR">扣除点差与佣金滑点后的净 R 倍数。</param>
    /// <param name="ExitReason">出场原因（SL / TP / EOD / END）。</param>
    public readonly record struct BacktestTradeRecord(
        DateTime EntryTimeUtc,
        DateTime ExitTimeUtc,
        BreakoutDirection Direction,
        double EntryPrice,
        double StopLossPrice,
        double TakeProfitPrice,
        double NetR,
        string ExitReason);

    /// <summary>
    /// 历史回测汇总指标。
    /// </summary>
    /// <param name="TradeCount">总成交笔数。</param>
    /// <param name="WinCount">盈利笔数。</param>
    /// <param name="WinRate">胜率（0 到 1）。</param>
    /// <param name="ProfitFactor">盈亏比（总盈利 / 总亏损）。</param>
    /// <param name="ExpectancyR">单笔平均净期望（R 倍数）。</param>
    /// <param name="TotalR">累计净收益（R 倍数）。</param>
    /// <param name="MaxDrawdownR">最大净值回撤（R 倍数）。</param>
    /// <param name="Trades">完整交易明细列表。</param>
    public sealed record BacktestSummary(
        int TradeCount,
        int WinCount,
        double WinRate,
        double ProfitFactor,
        double ExpectancyR,
        double TotalR,
        double MaxDrawdownR,
        IReadOnlyList<BacktestTradeRecord> Trades);

    /// <summary>
    /// 纯 C# 历史回测与交叉核验模拟器，用于验证 <see cref="GoldAsianBreakoutEngine"/> 与 Python 研究结果的一致性。
    /// </summary>
    public static class HistoricalBacktestRunner
    {
        /// <summary>
        /// 在按时间升序排列的 M15 历史 K 线上运行完整事件回测，严格按已收盘触发、下一根开盘入场、同柱先止损后止盈的保守口径模拟。
        /// </summary>
        /// <param name="bars">M15 历史 K 线数组（UTC 开盘时间）。</param>
        /// <param name="spreadsUsd">与 K 线对应的点差（美元/盎司）。</param>
        /// <param name="settings">策略参数配置。</param>
        /// <param name="commissionAndSlippageBpsRoundTurn">往返佣金与滑点合计（基点 bps，默认 0.95）。</param>
        /// <returns>回测汇总统计 <see cref="BacktestSummary"/>。</returns>
        public static BacktestSummary Run(
            IReadOnlyList<ClosedBarSnapshot> bars,
            IReadOnlyList<double> spreadsUsd,
            GoldAsianBreakoutSettings settings,
            double commissionAndSlippageBpsRoundTurn = 0.95)
        {
            if (bars == null) throw new ArgumentNullException(nameof(bars));
            if (spreadsUsd == null) throw new ArgumentNullException(nameof(spreadsUsd));
            if (bars.Count != spreadsUsd.Count)
                throw new ArgumentException("K 线数量与点差数组长度必须一致。");

            var engine = new GoldAsianBreakoutEngine(settings);
            var h1Bars = new List<ClosedBarSnapshot>();
            var trades = new List<BacktestTradeRecord>();

            long currentH1Bucket = long.MinValue;
            double h1High = 0.0, h1Low = double.MaxValue, h1Open = 0.0, h1Close = 0.0;
            bool hasActiveH1 = false;

            bool hasOpen = false;
            BreakoutDirection openDir = BreakoutDirection.None;
            DateTime openTime = DateTime.MinValue;
            double entryPrice = 0.0;
            double slPrice = 0.0;
            double tpPrice = 0.0;
            double slDist = 0.0;
            double entrySpreadUsd = 0.0;

            bool pendingEntry = false;
            BreakoutDirection pendingDir = BreakoutDirection.None;
            double pendingSlDist = 0.0;
            double pendingTpDist = 0.0;
            bool pendingEodClose = false;

            for (var i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];

                // A. 处理上一根收盘产生的日内强平或开仓请求（在当前 K 线开盘成交）
                if (hasOpen && pendingEodClose)
                {
                    var gross = (bar.Open - entryPrice) * (int)openDir;
                    var cost = Math.Max(entrySpreadUsd, 0.12) + entryPrice * commissionAndSlippageBpsRoundTurn / 10000.0;
                    var netR = (gross - cost) / slDist;
                    trades.Add(new BacktestTradeRecord(openTime, bar.OpenTimeUtc, openDir, entryPrice, slPrice, tpPrice, netR, "EOD"));
                    hasOpen = false;
                    pendingEodClose = false;
                }

                if (pendingEntry && !hasOpen)
                {
                    var spreadPipLimitUsd = settings.MaxSpreadPips * 0.10;
                    if (spreadsUsd[i] <= spreadPipLimitUsd)
                    {
                        openDir = pendingDir;
                        openTime = bar.OpenTimeUtc;
                        entryPrice = bar.Open;
                        slDist = pendingSlDist;
                        slPrice = entryPrice - (int)openDir * pendingSlDist;
                        tpPrice = entryPrice + (int)openDir * pendingTpDist;
                        entrySpreadUsd = spreadsUsd[i];
                        hasOpen = true;
                        engine.RecordTradeOpened();
                    }
                    pendingEntry = false;
                }

                // B. 持仓期间盘内 SL / TP 检查（同柱保守先判 SL）
                if (hasOpen)
                {
                    bool closed = false;
                    double gross = 0.0;
                    string reason = string.Empty;

                    if (openDir == BreakoutDirection.Long)
                    {
                        if (bar.Low <= slPrice)
                        {
                            gross = slPrice - entryPrice;
                            closed = true;
                            reason = "SL";
                        }
                        else if (bar.High >= tpPrice)
                        {
                            gross = tpPrice - entryPrice;
                            closed = true;
                            reason = "TP";
                        }
                    }
                    else
                    {
                        if (bar.High >= slPrice)
                        {
                            gross = entryPrice - slPrice;
                            closed = true;
                            reason = "SL";
                        }
                        else if (bar.Low <= tpPrice)
                        {
                            gross = entryPrice - tpPrice;
                            closed = true;
                            reason = "TP";
                        }
                    }

                    if (closed)
                    {
                        var cost = Math.Max(entrySpreadUsd, 0.12) + entryPrice * commissionAndSlippageBpsRoundTurn / 10000.0;
                        var netR = (gross - cost) / slDist;
                        trades.Add(new BacktestTradeRecord(openTime, bar.OpenTimeUtc, openDir, entryPrice, slPrice, tpPrice, netR, reason));
                        hasOpen = false;
                    }
                }

                // C. 聚合已收盘 H1 K 线（严格在小时切换后将刚收盘的小时柱入队）
                var bucket = (long)(bar.OpenTimeUtc - DateTime.UnixEpoch).TotalHours;
                if (hasActiveH1 && bucket != currentH1Bucket)
                {
                    var closedH1Time = DateTime.UnixEpoch.AddHours(currentH1Bucket);
                    h1Bars.Add(new ClosedBarSnapshot(closedH1Time, h1Open, h1High, h1Low, h1Close));
                    hasActiveH1 = false;
                }

                if (!hasActiveH1)
                {
                    currentH1Bucket = bucket;
                    h1Open = bar.Open;
                    h1High = bar.High;
                    h1Low = bar.Low;
                    h1Close = bar.Close;
                    hasActiveH1 = true;
                }
                else
                {
                    h1High = Math.Max(h1High, bar.High);
                    h1Low = Math.Min(h1Low, bar.Low);
                    h1Close = bar.Close;
                }

                // D. 计算最近已收盘 H1 ATR 并调用核心状态机
                var hasH1Atr = H1AtrCalculator.TryComputeLatestAtrBps(h1Bars, settings.H1AtrPeriod, out var h1AtrBps);
                var decision = engine.EvaluateClosedBar(bar, hasH1Atr, h1AtrBps, hasOpen);

                if (decision.Action == EngineActionType.OpenLong)
                {
                    pendingEntry = true;
                    pendingDir = BreakoutDirection.Long;
                    pendingSlDist = decision.StopLossDistancePrice;
                    pendingTpDist = decision.TakeProfitDistancePrice;
                }
                else if (decision.Action == EngineActionType.OpenShort)
                {
                    pendingEntry = true;
                    pendingDir = BreakoutDirection.Short;
                    pendingSlDist = decision.StopLossDistancePrice;
                    pendingTpDist = decision.TakeProfitDistancePrice;
                }
                else if (decision.Action == EngineActionType.CloseEndOfDay && hasOpen)
                {
                    pendingEodClose = true;
                }
            }

            if (hasOpen && bars.Count > 0)
            {
                var lastBar = bars[bars.Count - 1];
                var gross = (lastBar.Close - entryPrice) * (int)openDir;
                var cost = Math.Max(entrySpreadUsd, 0.12) + entryPrice * commissionAndSlippageBpsRoundTurn / 10000.0;
                trades.Add(new BacktestTradeRecord(openTime, lastBar.OpenTimeUtc, openDir, entryPrice, slPrice, tpPrice, (gross - cost) / slDist, "END"));
            }

            return Summarize(trades);
        }

        /// <summary>
        /// 汇总交易列表为标准绩效指标。
        /// </summary>
        /// <param name="trades">全部模拟交易列表。</param>
        /// <returns>统计指标对象。</returns>
        private static BacktestSummary Summarize(IReadOnlyList<BacktestTradeRecord> trades)
        {
            if (trades.Count == 0)
                return new BacktestSummary(0, 0, 0.0, 0.0, 0.0, 0.0, 0.0, trades);

            double winSum = 0.0, lossSum = 0.0, totalR = 0.0, peak = 0.0, maxDd = 0.0;
            int wins = 0;

            for (var i = 0; i < trades.Count; i++)
            {
                var r = trades[i].NetR;
                totalR += r;
                if (r > 0.0)
                {
                    wins++;
                    winSum += r;
                }
                else if (r < 0.0)
                {
                    lossSum += -r;
                }

                if (totalR > peak)
                    peak = totalR;
                var dd = peak - totalR;
                if (dd > maxDd)
                    maxDd = dd;
            }

            var pf = lossSum > 1e-9 ? winSum / lossSum : (winSum > 0.0 ? 999.0 : 0.0);
            return new BacktestSummary(
                trades.Count,
                wins,
                (double)wins / trades.Count,
                pf,
                totalR / trades.Count,
                totalR,
                maxDd,
                trades);
        }
    }
}

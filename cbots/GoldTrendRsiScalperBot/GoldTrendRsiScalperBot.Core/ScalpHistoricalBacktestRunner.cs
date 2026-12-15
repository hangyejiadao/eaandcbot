using System;
using System.Collections.Generic;

namespace GoldTrendRsiScalperBot.Core
{
    /// <summary>
    /// 剥头皮历史回测单笔记录。
    /// </summary>
    /// <param name="EntryTimeUtc">入场 UTC 时间。</param>
    /// <param name="ExitTimeUtc">出场 UTC 时间。</param>
    /// <param name="Direction">交易方向。</param>
    /// <param name="EntryPrice">入场价格。</param>
    /// <param name="NetR">扣除成本后的净 R 倍数。</param>
    /// <param name="ExitReason">出场原因（SL / TP / TIME / END）。</param>
    public readonly record struct ScalpTradeRecord(
        DateTime EntryTimeUtc,
        DateTime ExitTimeUtc,
        ScalpDirection Direction,
        double EntryPrice,
        double NetR,
        string ExitReason);

    /// <summary>
    /// 剥头皮历史回测汇总指标。
    /// </summary>
    /// <param name="TradeCount">总成交笔数。</param>
    /// <param name="WinCount">盈利笔数。</param>
    /// <param name="WinRate">胜率（0 到 1）。</param>
    /// <param name="ProfitFactor">盈亏比（总盈利 / 总亏损）。</param>
    /// <param name="ExpectancyR">单笔平均净期望（R）。</param>
    /// <param name="TotalR">累计净收益（R）。</param>
    /// <param name="MaxDrawdownR">最大回撤（R）。</param>
    public sealed record ScalpBacktestSummary(
        int TradeCount,
        int WinCount,
        double WinRate,
        double ProfitFactor,
        double ExpectancyR,
        double TotalR,
        double MaxDrawdownR);

    /// <summary>
    /// 纯 C# 剥头皮事件回测器，用于验证 <see cref="GoldTrendRsiScalperEngine"/> 与 Python Round 14 结果的 1:1 一致性。
    /// </summary>
    public static class ScalpHistoricalBacktestRunner
    {
        /// <summary>
        /// 在按时间升序排列的 M5 历史 K 线上运行完整剥头皮事件回测。
        /// </summary>
        /// <param name="bars">M5 历史 K 线集合（UTC 开盘时间）。</param>
        /// <param name="spreadsUsd">对应点差（美元/盎司）。</param>
        /// <param name="settings">剥头皮策略配置。</param>
        /// <param name="commissionAndSlippageBpsRoundTurn">往返佣金与滑点（bps，默认 0.95）。</param>
        /// <returns>回测汇总指标 <see cref="ScalpBacktestSummary"/>。</returns>
        public static ScalpBacktestSummary Run(
            IReadOnlyList<ClosedBarSnapshot> bars,
            IReadOnlyList<double> spreadsUsd,
            GoldTrendRsiScalperSettings settings,
            double commissionAndSlippageBpsRoundTurn = 0.95)
        {
            if (bars == null) throw new ArgumentNullException(nameof(bars));
            if (spreadsUsd == null) throw new ArgumentNullException(nameof(spreadsUsd));
            if (bars.Count != spreadsUsd.Count)
                throw new ArgumentException("K 线数量与点差长度必须一致。");

            var engine = new GoldTrendRsiScalperEngine(settings);
            var h1Bars = new List<ClosedBarSnapshot>();
            var trades = new List<ScalpTradeRecord>();

            // 预计算全序列 M5 递推 RSI(5) 与 ATR(14)（严格只读取到当前 i，避免 O(N^2) 重复循环）
            var rsiArr = PrecomputeRsi(bars, settings.RsiPeriod);
            var atrArr = PrecomputeAtr(bars, settings.M5AtrPeriod);

            long currentH1Bucket = long.MinValue;
            double h1Open = 0.0, h1High = 0.0, h1Low = double.MaxValue, h1Close = 0.0;
            bool hasActiveH1 = false;

            double alphaFast = 2.0 / (settings.H1FastEmaPeriod + 1.0);
            double alphaSlow = 2.0 / (settings.H1SlowEmaPeriod + 1.0);
            double emaFast = 0.0, emaSlow = 0.0, h1Atr = 0.0;
            double h1TrSum = 0.0;
            double prevH1Close = 0.0;
            bool hasH1Regime = false;
            int h1Dir = 0;
            double h1AtrBps = 0.0;

            bool hasOpen = false;
            ScalpDirection openDir = ScalpDirection.None;
            DateTime openTime = DateTime.MinValue;
            double entryPrice = 0.0, slPrice = 0.0, tpPrice = 0.0, slDist = 0.0, entrySpreadUsd = 0.0;

            bool pendingEntry = false;
            ScalpDirection pendingDir = ScalpDirection.None;
            double pendingSlDist = 0.0, pendingTpDist = 0.0;
            bool pendingTimeExit = false;

            for (var i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];

                if (hasOpen && pendingTimeExit)
                {
                    var gross = (bar.Open - entryPrice) * (int)openDir;
                    var cost = Math.Max(entrySpreadUsd, 0.12) + entryPrice * commissionAndSlippageBpsRoundTurn / 10000.0;
                    trades.Add(new ScalpTradeRecord(openTime, bar.OpenTimeUtc, openDir, entryPrice, (gross - cost) / slDist, "TIME"));
                    hasOpen = false;
                    pendingTimeExit = false;
                }

                if (pendingEntry && !hasOpen)
                {
                    var maxSpreadUsd = settings.MaxSpreadPips * 0.10;
                    if (spreadsUsd[i] <= maxSpreadUsd)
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

                if (hasOpen)
                {
                    bool closed = false;
                    double gross = 0.0;
                    string reason = string.Empty;

                    if (openDir == ScalpDirection.Long)
                    {
                        if (bar.Low <= slPrice) { gross = slPrice - entryPrice; closed = true; reason = "SL"; }
                        else if (bar.High >= tpPrice) { gross = tpPrice - entryPrice; closed = true; reason = "TP"; }
                    }
                    else
                    {
                        if (bar.High >= slPrice) { gross = entryPrice - slPrice; closed = true; reason = "SL"; }
                        else if (bar.Low <= tpPrice) { gross = entryPrice - tpPrice; closed = true; reason = "TP"; }
                    }

                    if (closed)
                    {
                        var cost = Math.Max(entrySpreadUsd, 0.12) + entryPrice * commissionAndSlippageBpsRoundTurn / 10000.0;
                        trades.Add(new ScalpTradeRecord(openTime, bar.OpenTimeUtc, openDir, entryPrice, (gross - cost) / slDist, reason));
                        hasOpen = false;
                    }
                }

                // 严格按小时收盘更新 H1 递推 EMA 与 ATR
                var bucket = (long)(bar.OpenTimeUtc - DateTime.UnixEpoch).TotalHours;
                if (hasActiveH1 && bucket != currentH1Bucket)
                {
                    var closedH1 = new ClosedBarSnapshot(DateTime.UnixEpoch.AddHours(currentH1Bucket), h1Open, h1High, h1Low, h1Close);
                    h1Bars.Add(closedH1);
                    var cnt = h1Bars.Count;
                    if (cnt == 1)
                    {
                        emaFast = closedH1.Close;
                        emaSlow = closedH1.Close;
                        h1TrSum = closedH1.High - closedH1.Low;
                    }
                    else
                    {
                        emaFast = alphaFast * closedH1.Close + (1.0 - alphaFast) * emaFast;
                        emaSlow = alphaSlow * closedH1.Close + (1.0 - alphaSlow) * emaSlow;
                        var tr = ScalperIndicators.ComputeTrueRange(closedH1.High, closedH1.Low, prevH1Close);
                        if (cnt <= settings.H1AtrPeriod)
                            h1TrSum += tr;
                        else if (cnt == settings.H1AtrPeriod + 1)
                            h1Atr = (h1Atr * (settings.H1AtrPeriod - 1) + tr) / settings.H1AtrPeriod;
                        else
                            h1Atr = (h1Atr * (settings.H1AtrPeriod - 1) + tr) / settings.H1AtrPeriod;
                    }

                    if (cnt == settings.H1AtrPeriod)
                    {
                        h1Atr = h1TrSum / settings.H1AtrPeriod;
                    }

                    prevH1Close = closedH1.Close;
                    if (cnt >= Math.Max(settings.H1SlowEmaPeriod, settings.H1AtrPeriod))
                    {
                        hasH1Regime = true;
                        h1Dir = emaFast > emaSlow ? 1 : (emaFast < emaSlow ? -1 : 0);
                        h1AtrBps = h1Atr / closedH1.Close * 10000.0;
                    }
                    hasActiveH1 = false;
                }

                if (!hasActiveH1)
                {
                    currentH1Bucket = bucket;
                    h1Open = bar.Open; h1High = bar.High; h1Low = bar.Low; h1Close = bar.Close;
                    hasActiveH1 = true;
                }
                else
                {
                    h1High = Math.Max(h1High, bar.High);
                    h1Low = Math.Min(h1Low, bar.Low);
                    h1Close = bar.Close;
                }

                var hasRsi = !double.IsNaN(rsiArr[i]);
                var hasAtr = !double.IsNaN(atrArr[i]) && atrArr[i] > 0.0;
                var decision = engine.EvaluateClosedBar(
                    bar,
                    hasRsi,
                    rsiArr[i],
                    hasAtr,
                    atrArr[i],
                    hasH1Regime,
                    h1Dir,
                    h1AtrBps,
                    hasOpen);

                if (decision.Action == ScalpActionType.OpenLong)
                {
                    pendingEntry = true;
                    pendingDir = ScalpDirection.Long;
                    pendingSlDist = decision.StopLossDistancePrice;
                    pendingTpDist = decision.TakeProfitDistancePrice;
                }
                else if (decision.Action == ScalpActionType.OpenShort)
                {
                    pendingEntry = true;
                    pendingDir = ScalpDirection.Short;
                    pendingSlDist = decision.StopLossDistancePrice;
                    pendingTpDist = decision.TakeProfitDistancePrice;
                }
                else if (decision.Action == ScalpActionType.CloseTimeExit && hasOpen)
                {
                    pendingTimeExit = true;
                }
            }

            if (hasOpen && bars.Count > 0)
            {
                var lastBar = bars[bars.Count - 1];
                var gross = (lastBar.Close - entryPrice) * (int)openDir;
                var cost = Math.Max(entrySpreadUsd, 0.12) + entryPrice * commissionAndSlippageBpsRoundTurn / 10000.0;
                trades.Add(new ScalpTradeRecord(openTime, lastBar.OpenTimeUtc, openDir, entryPrice, (gross - cost) / slDist, "END"));
            }

            return Summarize(trades);
        }

        /// <summary>
        /// 线性预计算 M5 Wilder RSI 序列。
        /// </summary>
        /// <param name="bars">K 线列表。</param>
        /// <param name="period">RSI 周期。</param>
        /// <returns>与 K 线等长的 RSI 数组。</returns>
        private static double[] PrecomputeRsi(IReadOnlyList<ClosedBarSnapshot> bars, int period)
        {
            var outArr = new double[bars.Count];
            Array.Fill(outArr, double.NaN);
            if (bars.Count <= period) return outArr;

            double gSum = 0.0, lSum = 0.0;
            for (var i = 1; i <= period; i++)
            {
                var d = bars[i].Close - bars[i - 1].Close;
                if (d > 0.0) gSum += d;
                else lSum += -d;
            }
            var ag = gSum / period;
            var al = lSum / period;
            outArr[period] = 100.0 - 100.0 / (1.0 + ag / Math.Max(al, 1e-12));

            for (var i = period + 1; i < bars.Count; i++)
            {
                var d = bars[i].Close - bars[i - 1].Close;
                ag = (ag * (period - 1) + (d > 0.0 ? d : 0.0)) / period;
                al = (al * (period - 1) + (d < 0.0 ? -d : 0.0)) / period;
                outArr[i] = 100.0 - 100.0 / (1.0 + ag / Math.Max(al, 1e-12));
            }
            return outArr;
        }

        /// <summary>
        /// 线性预计算 M5 Wilder ATR 序列。
        /// </summary>
        /// <param name="bars">K 线列表。</param>
        /// <param name="period">ATR 周期。</param>
        /// <returns>与 K 线等长的 ATR 数组。</returns>
        private static double[] PrecomputeAtr(IReadOnlyList<ClosedBarSnapshot> bars, int period)
        {
            var outArr = new double[bars.Count];
            Array.Fill(outArr, double.NaN);
            if (bars.Count < period) return outArr;

            double trSum = bars[0].High - bars[0].Low;
            for (var i = 1; i < period; i++)
                trSum += ScalperIndicators.ComputeTrueRange(bars[i].High, bars[i].Low, bars[i - 1].Close);

            var atr = trSum / period;
            outArr[period - 1] = atr;
            for (var i = period; i < bars.Count; i++)
            {
                var tr = ScalperIndicators.ComputeTrueRange(bars[i].High, bars[i].Low, bars[i - 1].Close);
                atr = (atr * (period - 1) + tr) / period;
                outArr[i] = atr;
            }
            return outArr;
        }

        /// <summary>
        /// 汇总剥头皮回测统计指标。
        /// </summary>
        /// <param name="trades">交易明细列表。</param>
        /// <returns>统计摘要。</returns>
        private static ScalpBacktestSummary Summarize(IReadOnlyList<ScalpTradeRecord> trades)
        {
            if (trades.Count == 0)
                return new ScalpBacktestSummary(0, 0, 0.0, 0.0, 0.0, 0.0, 0.0);

            double winSum = 0.0, lossSum = 0.0, totalR = 0.0, peak = 0.0, maxDd = 0.0;
            int wins = 0;
            for (var i = 0; i < trades.Count; i++)
            {
                var r = trades[i].NetR;
                totalR += r;
                if (r > 0.0) { wins++; winSum += r; }
                else if (r < 0.0) { lossSum += -r; }
                if (totalR > peak) peak = totalR;
                var dd = peak - totalR;
                if (dd > maxDd) maxDd = dd;
            }
            var pf = lossSum > 1e-9 ? winSum / lossSum : (winSum > 0.0 ? 999.0 : 0.0);
            return new ScalpBacktestSummary(trades.Count, wins, (double)wins / trades.Count, pf, totalR / trades.Count, totalR, maxDd);
        }
    }
}

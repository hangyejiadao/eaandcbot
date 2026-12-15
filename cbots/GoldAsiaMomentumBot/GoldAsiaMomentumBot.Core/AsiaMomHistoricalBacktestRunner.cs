using System;
using System.Collections.Generic;

namespace GoldAsiaMomentumBot.Core
{
    /// <summary>
    /// 与 Python 研究环境 Round 15–18 完全对称的 C# 历史回测引擎（用于 1:1 跨语言一致性审计与 CI 回归）。
    /// 支持 M15 输入直接严格重采样为 M30（30 分钟整点边界且双根均齐），并复用真实点差 + 佣金 + 滑点扣费模型。
    /// </summary>
    public static class AsiaMomHistoricalBacktestRunner
    {
        /// <summary>
        /// 将 M15 UTC K 线及点差严格按 30 分钟整点边界重采样为 M30 K 线（要求双根 M15 齐全）。
        /// </summary>
        /// <param name="m15Bars">升序 M15 已收盘 K 线列表。</param>
        /// <param name="m15Spreads">对应的 M15 实时点差列表（美元）。</param>
        /// <returns>M30 K 线列表及对应 M30 最大点差列表。</returns>
        public static (List<ClosedBarSnapshot> M30Bars, List<double> M30Spreads) ResampleM15ToM30(
            IReadOnlyList<ClosedBarSnapshot> m15Bars,
            IReadOnlyList<double> m15Spreads)
        {
            var outBars = new List<ClosedBarSnapshot>();
            var outSpreads = new List<double>();
            if (m15Bars.Count == 0)
                return (outBars, outSpreads);

            long curBucket = ToEpochSeconds(m15Bars[0].OpenTimeUtc) / 1800;
            double bo = m15Bars[0].Open, bh = m15Bars[0].High, bl = m15Bars[0].Low, bc = m15Bars[0].Close;
            double bsp = m15Spreads[0];
            int cnt = 1;

            for (var i = 1; i < m15Bars.Count; i++)
            {
                var bucket = ToEpochSeconds(m15Bars[i].OpenTimeUtc) / 1800;
                if (bucket != curBucket)
                {
                    if (cnt == 2)
                    {
                        outBars.Add(new ClosedBarSnapshot(DateTime.UnixEpoch.AddSeconds(curBucket * 1800), bo, bh, bl, bc));
                        outSpreads.Add(bsp);
                    }
                    curBucket = bucket;
                    bo = m15Bars[i].Open;
                    bh = m15Bars[i].High;
                    bl = m15Bars[i].Low;
                    bc = m15Bars[i].Close;
                    bsp = m15Spreads[i];
                    cnt = 1;
                }
                else
                {
                    bh = Math.Max(bh, m15Bars[i].High);
                    bl = Math.Min(bl, m15Bars[i].Low);
                    bc = m15Bars[i].Close;
                    bsp = Math.Max(bsp, m15Spreads[i]);
                    cnt++;
                }
            }

            return (outBars, outSpreads);
        }

        /// <summary>
        /// 在严格对齐 UTC 的 M30 历史数据上运行状态机全链路回测（含真实点差 + 双边佣金 0.70bps + 滑点 0.25bps）。
        /// </summary>
        /// <param name="m30Bars">升序 M30 已收盘 K 线列表。</param>
        /// <param name="m30Spreads">对应的 M30 点差序列（美元）。</param>
        /// <param name="settings">策略配置。</param>
        /// <param name="commBpsRt">双边佣金成本（基点），默认 0.70。</param>
        /// <param name="slipBpsRt">双边滑点估计（基点），默认 0.25。</param>
        /// <returns>包含胜率、PF、期望 R、总 R、最大回撤 R 与多空单笔均值的统计结果。</returns>
        public static MomentumBacktestSummary Run(
            IReadOnlyList<ClosedBarSnapshot> m30Bars,
            IReadOnlyList<double> m30Spreads,
            GoldAsiaMomentumSettings settings,
            double commBpsRt = 0.70,
            double slipBpsRt = 0.25)
        {
            if (m30Bars.Count < 100 || m30Bars.Count != m30Spreads.Count)
                return new MomentumBacktestSummary(0, 0, 0, 0, 0, 0, 0, 0);

            var m30Atr = MomentumIndicators.ComputeAtrSeries(m30Bars, settings.M30AtrPeriod);

            // 预聚合 H1 已收盘序列（按整小时索引，避免前视偏差）
            var h1Bars = new List<ClosedBarSnapshot>();
            var h1Map = new Dictionary<long, (int Dir, double AtrBps)>();
            BuildClosedH1Map(m30Bars, settings, h1Bars, h1Map);

            var engine = new GoldAsiaMomentumEngine(settings);
            var tradeRs = new List<double>();
            var longRs = new List<double>();
            var shortRs = new List<double>();

            long prevHourBucket = ToEpochSeconds(m30Bars[0].OpenTimeUtc) / 3600;
            bool hasH1 = false;
            int h1Dir = 0;
            double h1AtrBps = 0.0;

            int i = 0;
            while (i < m30Bars.Count - 2)
            {
                var bar = m30Bars[i];
                var curHb = ToEpochSeconds(bar.OpenTimeUtc) / 3600;
                if (curHb != prevHourBucket)
                {
                    if (h1Map.TryGetValue(prevHourBucket, out var reg))
                    {
                        hasH1 = true;
                        h1Dir = reg.Dir;
                        h1AtrBps = reg.AtrBps;
                    }
                    prevHourBucket = curHb;
                }

                var spOk = m30Spreads[i] <= Math.Max(0.65, 0.00025 * bar.Close);
                var atrVal = m30Atr[i];
                var hasAtr = i >= 50 && !double.IsNaN(atrVal) && atrVal > 0.0;

                var dec = engine.EvaluateClosedBar(bar, hasAtr, atrVal, hasH1, h1Dir, h1AtrBps, false);
                if (i >= 50 && spOk && (dec.Action == MomentumActionType.OpenLong || dec.Action == MomentumActionType.OpenShort))
                {
                    engine.RecordTradeOpened();
                    var s = dec.Action == MomentumActionType.OpenLong ? 1 : -1;
                    var entryIdx = i + 1;
                    var entryPrice = m30Bars[entryIdx].Open;
                    var slDist = dec.StopLossDistancePrice;
                    var tpDist = dec.TakeProfitDistancePrice;
                    var slPrice = entryPrice - s * slDist;
                    var tpPrice = entryPrice + s * tpDist;
                    var costUsd = Math.Max(m30Spreads[entryIdx], 0.12) + entryPrice * (commBpsRt + slipBpsRt) / 10000.0;

                    var exitIdx = Math.Min(entryIdx + settings.MaxHoldBars - 1, m30Bars.Count - 1);
                    double gross = 0.0;
                    var closedByBracket = false;
                    for (var j = entryIdx; j < Math.Min(entryIdx + settings.MaxHoldBars, m30Bars.Count); j++)
                    {
                        var b = m30Bars[j];
                        if (s > 0)
                        {
                            if (b.Low <= slPrice) { gross = slPrice - entryPrice; exitIdx = j; closedByBracket = true; break; }
                            if (b.High >= tpPrice) { gross = tpPrice - entryPrice; exitIdx = j; closedByBracket = true; break; }
                        }
                        else
                        {
                            if (b.High >= slPrice) { gross = entryPrice - slPrice; exitIdx = j; closedByBracket = true; break; }
                            if (b.Low <= tpPrice) { gross = entryPrice - tpPrice; exitIdx = j; closedByBracket = true; break; }
                        }

                        if (b.OpenTimeUtc.Hour >= settings.EodExitHourUtc)
                        {
                            gross = (b.Close - entryPrice) * s;
                            exitIdx = j;
                            closedByBracket = true;
                            break;
                        }
                    }

                    if (!closedByBracket)
                        gross = (m30Bars[exitIdx].Close - entryPrice) * s;

                    var netR = (gross - costUsd) / slDist;
                    tradeRs.Add(netR);
                    if (s > 0) longRs.Add(netR);
                    else shortRs.Add(netR);

                    // 推进已跳过中间柱子的状态机小时键（保持与逐棒运行完全相同的日内状态）
                    for (var k = i + 1; k <= exitIdx; k++)
                    {
                        var kb = m30Bars[k];
                        var kh = ToEpochSeconds(kb.OpenTimeUtc) / 3600;
                        if (kh != prevHourBucket)
                        {
                            if (h1Map.TryGetValue(prevHourBucket, out var r2))
                            {
                                hasH1 = true;
                                h1Dir = r2.Dir;
                                h1AtrBps = r2.AtrBps;
                            }
                            prevHourBucket = kh;
                        }
                        engine.WarmupDayBar(kb);
                    }

                    i = exitIdx + 1;
                    continue;
                }

                i++;
            }

            return Summarize(tradeRs, longRs, shortRs);
        }

        /// <summary>
        /// 按整数小时聚合 M30 K 线并计算每个已收盘 H1 K 线的趋势与 ATR 基点字典。
        /// </summary>
        /// <param name="bars">升序 M30 K 线。</param>
        /// <param name="settings">策略配置。</param>
        /// <param name="h1Bars">输出 H1 列表。</param>
        /// <param name="h1Map">输出按小时 epoch 编号索引的趋势/波动率映射表。</param>
        private static void BuildClosedH1Map(
            IReadOnlyList<ClosedBarSnapshot> bars,
            GoldAsiaMomentumSettings settings,
            List<ClosedBarSnapshot> h1Bars,
            Dictionary<long, (int Dir, double AtrBps)> h1Map)
        {
            var curHb = ToEpochSeconds(bars[0].OpenTimeUtc) / 3600;
            double ho = bars[0].Open, hh = bars[0].High, hl = bars[0].Low, hc = bars[0].Close;
            var hbList = new List<long>();

            for (var i = 1; i < bars.Count; i++)
            {
                var hb = ToEpochSeconds(bars[i].OpenTimeUtc) / 3600;
                if (hb != curHb)
                {
                    h1Bars.Add(new ClosedBarSnapshot(DateTime.UnixEpoch.AddSeconds(curHb * 3600), ho, hh, hl, hc));
                    hbList.Add(curHb);
                    curHb = hb;
                    ho = bars[i].Open;
                    hh = bars[i].High;
                    hl = bars[i].Low;
                    hc = bars[i].Close;
                }
                else
                {
                    hh = Math.Max(hh, bars[i].High);
                    hl = Math.Min(hl, bars[i].Low);
                    hc = bars[i].Close;
                }
            }

            if (h1Bars.Count == 0) return;

            var closes = new double[h1Bars.Count];
            for (var i = 0; i < h1Bars.Count; i++)
                closes[i] = h1Bars[i].Close;

            var fast = MomentumIndicators.ComputeEmaSeries(closes, settings.H1FastEmaPeriod);
            var slow = MomentumIndicators.ComputeEmaSeries(closes, settings.H1SlowEmaPeriod);
            var atr = MomentumIndicators.ComputeAtrSeries(h1Bars, settings.H1AtrPeriod);

            for (var i = 0; i < h1Bars.Count; i++)
            {
                if (!double.IsNaN(atr[i]) && closes[i] > 0.0)
                {
                    var dir = fast[i] > slow[i] ? 1 : (fast[i] < slow[i] ? -1 : 0);
                    h1Map[hbList[i]] = (dir, atr[i] / closes[i] * 10000.0);
                }
            }
        }

        /// <summary>
        /// 计算全部交易 R 序列的汇总绩效指标。
        /// </summary>
        /// <param name="tradeRs">全量 R 列表。</param>
        /// <param name="longRs">多头 R 列表。</param>
        /// <param name="shortRs">空头 R 列表。</param>
        /// <returns>汇总绩效指标。</returns>
        private static MomentumBacktestSummary Summarize(List<double> tradeRs, List<double> longRs, List<double> shortRs)
        {
            if (tradeRs.Count == 0)
                return new MomentumBacktestSummary(0, 0, 0, 0, 0, 0, 0, 0);

            int wins = 0;
            double gp = 0.0, gl = 0.0, total = 0.0, peak = 0.0, maxDd = 0.0;
            for (var i = 0; i < tradeRs.Count; i++)
            {
                var r = tradeRs[i];
                if (r > 0.0) { wins++; gp += r; }
                else gl += -r;

                total += r;
                if (total > peak) peak = total;
                var dd = peak - total;
                if (dd > maxDd) maxDd = dd;
            }

            var pf = gl > 1e-12 ? gp / gl : 99.0;
            var le = MeanOrZero(longRs);
            var se = MeanOrZero(shortRs);
            return new MomentumBacktestSummary(tradeRs.Count, (double)wins / tradeRs.Count, pf, total / tradeRs.Count, total, maxDd, le, se);
        }

        /// <summary>
        /// 计算列表均值，空列表返回 0。
        /// </summary>
        /// <param name="values">数值列表。</param>
        /// <returns>均值或 0。</returns>
        private static double MeanOrZero(List<double> values)
        {
            if (values.Count == 0) return 0.0;
            double s = 0.0;
            for (var i = 0; i < values.Count; i++) s += values[i];
            return s / values.Count;
        }

        /// <summary>
        /// 将 UTC DateTime 转换为 Unix 秒时间戳。
        /// </summary>
        /// <param name="dtUtc">UTC 时间。</param>
        /// <returns>Unix 秒数。</returns>
        private static long ToEpochSeconds(DateTime dtUtc)
        {
            return (long)(dtUtc - DateTime.UnixEpoch).TotalSeconds;
        }
    }
}

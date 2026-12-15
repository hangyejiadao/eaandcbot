using System;
using System.Collections.Generic;
using cAlgo.API;
using GoldAsiaMomentumBot.Core;

namespace cAlgo.Robots.GoldAsiaMomentum.MarketData
{
    /// <summary>
    /// 多周期行情与指标适配层，负责加载并预热 M30 与 H1 K 线，
    /// 并严格按收盘时间边界提供已收盘 M30 ATR(14) 与已收盘 H1 ATR/EMA 状态。
    /// </summary>
    internal sealed class MultiTimeFrameAsiaMomFeed
    {
        private readonly Robot _robot;
        private readonly Bars _chartBars;
        private readonly Bars _h1Bars;
        private readonly GoldAsiaMomentumSettings _settings;

        /// <summary>
        /// 使用已预热校验的图表与 H1 K 线序列初始化行情适配层。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="chartBars">图表周期 K 线序列。</param>
        /// <param name="h1Bars">1 小时 K 线序列。</param>
        /// <param name="settings">策略配置。</param>
        private MultiTimeFrameAsiaMomFeed(
            Robot robot,
            Bars chartBars,
            Bars h1Bars,
            GoldAsiaMomentumSettings settings)
        {
            _robot = robot;
            _chartBars = chartBars;
            _h1Bars = h1Bars;
            _settings = settings;
        }

        /// <summary>
        /// 加载并预热图表与 H1 K 线序列，确保 Wilder ATR 与 EMA 平滑收敛。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">策略配置。</param>
        /// <param name="feed">成功时输出行情适配层。</param>
        /// <param name="errorMessage">失败时输出错误说明。</param>
        /// <returns>K 线充足时返回 true。</returns>
        public static bool TryCreate(
            Robot robot,
            GoldAsiaMomentumSettings settings,
            out MultiTimeFrameAsiaMomFeed? feed,
            out string errorMessage)
        {
            if (robot == null) throw new ArgumentNullException(nameof(robot));
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            var chartBars = robot.Bars;
            var h1Bars = robot.TimeFrame == TimeFrame.Hour
                ? robot.Bars
                : robot.MarketData.GetBars(TimeFrame.Hour);

            if (chartBars == null || h1Bars == null)
            {
                feed = null;
                errorMessage = "无法加载图表或 1 小时周期历史 K 线序列。";
                return false;
            }

            var targetM30 = Math.Max(settings.M30AtrPeriod * 6, 80);
            for (var attempt = 0; attempt < 4 && chartBars.Count < targetM30; attempt++)
            {
                if (chartBars.LoadMoreHistory() <= 0) break;
            }

            var targetH1 = Math.Max(settings.H1SlowEmaPeriod, settings.H1AtrPeriod) * 4;
            for (var attempt = 0; attempt < 6 && h1Bars.Count < targetH1; attempt++)
            {
                if (h1Bars.LoadMoreHistory() <= 0) break;
            }

            if (chartBars.Count < settings.M30AtrPeriod + 5)
            {
                feed = null;
                errorMessage = "图表历史 K 线不足以预热 M30 Wilder ATR。";
                return false;
            }

            if (h1Bars.Count < Math.Max(settings.H1SlowEmaPeriod, settings.H1AtrPeriod) + 2)
            {
                feed = null;
                errorMessage = "1 小时历史 K 线不足以预热 H1 波动率与均线趋势。";
                return false;
            }

            feed = new MultiTimeFrameAsiaMomFeed(robot, chartBars, h1Bars, settings);
            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// 在实盘启动或重启时回放当日已收盘 M30 历史 K 线，恢复日初开盘价与亚盘收盘价。
        /// </summary>
        /// <param name="engine">核心状态机。</param>
        /// <param name="todayUtcDate">当前 UTC 日期。</param>
        public void WarmupTodayClosedBars(GoldAsiaMomentumEngine engine, DateTime todayUtcDate)
        {
            if (_chartBars.Count < 2)
                return;

            var lastClosedIdx = _chartBars.Count - 2;
            var firstTodayIdx = -1;
            for (var i = lastClosedIdx; i >= 0; i--)
            {
                var dt = ToUtc(_chartBars.OpenTimes[i]).Date;
                if (dt < todayUtcDate)
                    break;
                if (dt == todayUtcDate)
                    firstTodayIdx = i;
            }

            if (firstTodayIdx < 0)
                return;

            for (var i = firstTodayIdx; i <= lastClosedIdx; i++)
                engine.WarmupDayBar(ReadBarAt(_chartBars, i));
        }

        /// <summary>
        /// 计算自指定开仓时间以来已经完整收盘的图表 K 线数量，用于重启恢复时间止损进度。
        /// </summary>
        /// <param name="entryTimeUtc">持仓开仓 UTC 时间。</param>
        /// <returns>已收盘经历的 K 线根数。</returns>
        public int CountClosedBarsSince(DateTime entryTimeUtc)
        {
            var closedCount = 0;
            for (var i = _chartBars.Count - 2; i >= 0; i--)
            {
                var openUtc = ToUtc(_chartBars.OpenTimes[i]);
                if (openUtc < entryTimeUtc)
                    break;
                closedCount++;
            }
            return closedCount;
        }

        /// <summary>
        /// 读取最新已收盘 M30 K 线及其对应的 M30 ATR 与已收盘 H1 状态快照。
        /// </summary>
        /// <param name="closedChartBar">最新已收盘图表 K 线。</param>
        /// <param name="hasM30Atr">M30 ATR 是否有效就绪。</param>
        /// <param name="m30AtrPrice">M30 ATR 价格差。</param>
        /// <param name="hasH1Regime">H1 波动率与趋势是否就绪。</param>
        /// <param name="h1TrendDirection">H1 EMA 趋势方向。</param>
        /// <param name="h1AtrBps">H1 ATR 基点比例。</param>
        /// <returns>读取成功返回 true。</returns>
        public bool TryGetLatestClosedSnapshot(
            out ClosedBarSnapshot closedChartBar,
            out bool hasM30Atr,
            out double m30AtrPrice,
            out bool hasH1Regime,
            out int h1TrendDirection,
            out double h1AtrBps)
        {
            closedChartBar = default;
            hasM30Atr = false;
            m30AtrPrice = 0.0;
            hasH1Regime = false;
            h1TrendDirection = 0;
            h1AtrBps = 0.0;

            if (_chartBars.Count < 2)
                return false;

            var closedIdx = _chartBars.Count - 2;
            closedChartBar = ReadBarAt(_chartBars, closedIdx);

            var chartWindow = Math.Max(_settings.M30AtrPeriod * 10, 120);
            var startChart = Math.Max(0, closedIdx - chartWindow + 1);
            var closedChartList = new List<ClosedBarSnapshot>(closedIdx - startChart + 1);
            for (var i = startChart; i <= closedIdx; i++)
                closedChartList.Add(ReadBarAt(_chartBars, i));

            hasM30Atr = MomentumIndicators.TryComputeLatestAtr(closedChartList, _settings.M30AtrPeriod, out m30AtrPrice);

            var chartBarCloseUtc = ToUtc(_chartBars.OpenTimes[_chartBars.Count - 1]);
            if (chartBarCloseUtc <= closedChartBar.OpenTimeUtc)
                chartBarCloseUtc = closedChartBar.OpenTimeUtc.AddMinutes(GetTimeFrameMinutes(_robot.TimeFrame));

            var closedH1List = CollectClosedH1BarsUpTo(chartBarCloseUtc);
            hasH1Regime = MomentumIndicators.TryComputeH1Regime(
                closedH1List,
                _settings.H1FastEmaPeriod,
                _settings.H1SlowEmaPeriod,
                _settings.H1AtrPeriod,
                out h1TrendDirection,
                out h1AtrBps);

            return true;
        }

        /// <summary>
        /// 按收盘时间边界收集严格已收盘 H1 K 线，严禁读取未收盘当前小时柱子。
        /// </summary>
        /// <param name="chartBarCloseUtc">当前已收盘图表 K 线的收盘 UTC 时间。</param>
        /// <returns>升序已收盘 H1 列表。</returns>
        private IReadOnlyList<ClosedBarSnapshot> CollectClosedH1BarsUpTo(DateTime chartBarCloseUtc)
        {
            var maxNeeded = Math.Max(Math.Max(_settings.H1SlowEmaPeriod, _settings.H1AtrPeriod) * 5, 250);
            var lastClosedH1Idx = _h1Bars.Count - 1;
            while (lastClosedH1Idx >= 0)
            {
                if (ToUtc(_h1Bars.OpenTimes[lastClosedH1Idx]).AddHours(1) <= chartBarCloseUtc)
                    break;
                lastClosedH1Idx--;
            }

            var list = new List<ClosedBarSnapshot>();
            if (lastClosedH1Idx < 0)
                return list;

            var startIdx = Math.Max(0, lastClosedH1Idx - maxNeeded + 1);
            for (var i = startIdx; i <= lastClosedH1Idx; i++)
                list.Add(ReadBarAt(_h1Bars, i));
            return list;
        }

        /// <summary>
        /// 从 cTrader Bars 集合按索引读取标准化 K 线快照。
        /// </summary>
        /// <param name="bars">Bars 集合。</param>
        /// <param name="index">K 线索引。</param>
        /// <returns>标准化已收盘 K 线快照。</returns>
        private static ClosedBarSnapshot ReadBarAt(Bars bars, int index)
        {
            return new ClosedBarSnapshot(
                ToUtc(bars.OpenTimes[index]),
                bars.OpenPrices[index],
                bars.HighPrices[index],
                bars.LowPrices[index],
                bars.ClosePrices[index]);
        }

        /// <summary>
        /// 解析常见周期的分钟跨度（默认兜底 30 分钟）。
        /// </summary>
        /// <param name="tf">周期对象。</param>
        /// <returns>分钟数。</returns>
        private static int GetTimeFrameMinutes(TimeFrame tf)
        {
            if (tf == TimeFrame.Minute5) return 5;
            if (tf == TimeFrame.Minute15) return 15;
            if (tf == TimeFrame.Minute30) return 30;
            if (tf == TimeFrame.Hour) return 60;
            return 30;
        }

        /// <summary>
        /// 将时间转换为 UTC DateTime。
        /// </summary>
        /// <param name="dt">输入时间。</param>
        /// <returns>UTC DateTime。</returns>
        private static DateTime ToUtc(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }
    }
}

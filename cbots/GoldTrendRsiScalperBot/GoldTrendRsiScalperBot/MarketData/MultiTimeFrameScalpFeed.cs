using System;
using System.Collections.Generic;
using cAlgo.API;
using GoldTrendRsiScalperBot.Core;

namespace cAlgo.Robots.GoldTrendRsiScalper.MarketData
{
    /// <summary>
    /// 多周期行情与指标适配层，负责加载并预热 M5 与 H1 K 线序列，
    /// 并严格按收盘时间边界读取已收盘 M5 RSI(5)/ATR(14) 与已收盘 H1 EMA/ATR 门控值。
    /// </summary>
    internal sealed class MultiTimeFrameScalpFeed
    {
        private readonly Robot _robot;
        private readonly Bars _chartBars;
        private readonly Bars _h1Bars;
        private readonly GoldTrendRsiScalperSettings _settings;

        /// <summary>
        /// 使用已完成预热校验的图表与 H1 K 线序列构建行情适配层。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="chartBars">图表周期 K 线序列。</param>
        /// <param name="h1Bars">1 小时 K 线序列。</param>
        /// <param name="settings">策略配置。</param>
        private MultiTimeFrameScalpFeed(
            Robot robot,
            Bars chartBars,
            Bars h1Bars,
            GoldTrendRsiScalperSettings settings)
        {
            _robot = robot;
            _chartBars = chartBars;
            _h1Bars = h1Bars;
            _settings = settings;
        }

        /// <summary>
        /// 加载并预热图表周期与 H1 周期 K 线，确保指标平滑收敛。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">策略配置。</param>
        /// <param name="feed">成功时输出行情适配层。</param>
        /// <param name="errorMessage">失败时输出错误说明。</param>
        /// <returns>满足最小历史 K 线长度要求时返回 true。</returns>
        public static bool TryCreate(
            Robot robot,
            GoldTrendRsiScalperSettings settings,
            out MultiTimeFrameScalpFeed? feed,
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

            var targetM5 = Math.Max(settings.M5AtrPeriod, settings.RsiPeriod) * 6;
            for (var attempt = 0; attempt < 4 && chartBars.Count < targetM5; attempt++)
            {
                if (chartBars.LoadMoreHistory() <= 0) break;
            }

            var targetH1 = Math.Max(settings.H1SlowEmaPeriod, settings.H1AtrPeriod) * 4;
            for (var attempt = 0; attempt < 6 && h1Bars.Count < targetH1; attempt++)
            {
                if (h1Bars.LoadMoreHistory() <= 0) break;
            }

            if (chartBars.Count < Math.Max(settings.M5AtrPeriod, settings.RsiPeriod) + 5)
            {
                feed = null;
                errorMessage = "图表历史 K 线数量不足以预热 M5 RSI 与 ATR。";
                return false;
            }

            if (h1Bars.Count < Math.Max(settings.H1SlowEmaPeriod, settings.H1AtrPeriod) + 2)
            {
                feed = null;
                errorMessage = "1 小时历史 K 线数量不足以预热 H1 均线趋势与 ATR。";
                return false;
            }

            feed = new MultiTimeFrameScalpFeed(robot, chartBars, h1Bars, settings);
            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// 计算自指定入场时间以来已经完整收盘的图表 K 线数量（用于重启恢复时间止损）。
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
        /// 提取最新已收盘图表 K 线及其对应的 M5 指标与已收盘 H1 趋势/波动率状态。
        /// </summary>
        /// <param name="closedChartBar">最新已收盘图表 K 线。</param>
        /// <param name="hasRsi">RSI 是否就绪。</param>
        /// <param name="rsiValue">RSI 数值。</param>
        /// <param name="hasM5Atr">M5 ATR 是否就绪。</param>
        /// <param name="m5AtrPrice">M5 ATR 价格差。</param>
        /// <param name="hasH1Regime">H1 趋势与波动率是否就绪。</param>
        /// <param name="h1TrendDirection">H1 趋势方向。</param>
        /// <param name="h1AtrBps">H1 ATR 基点比例。</param>
        /// <returns>成功读取到最新已收盘柱时返回 true。</returns>
        public bool TryGetLatestClosedSnapshot(
            out ClosedBarSnapshot closedChartBar,
            out bool hasRsi,
            out double rsiValue,
            out bool hasM5Atr,
            out double m5AtrPrice,
            out bool hasH1Regime,
            out int h1TrendDirection,
            out double h1AtrBps)
        {
            closedChartBar = default;
            hasRsi = false;
            rsiValue = 50.0;
            hasM5Atr = false;
            m5AtrPrice = 0.0;
            hasH1Regime = false;
            h1TrendDirection = 0;
            h1AtrBps = 0.0;

            if (_chartBars.Count < 2)
                return false;

            var closedIdx = _chartBars.Count - 2;
            closedChartBar = ReadBarAt(_chartBars, closedIdx);

            // 预热足够历史柱子以保证 Wilder 平滑与 Python 端一致
            var chartWindow = Math.Max(Math.Max(_settings.RsiPeriod, _settings.M5AtrPeriod) * 10, 120);
            var startChart = Math.Max(0, closedIdx - chartWindow + 1);
            var closedChartList = new List<ClosedBarSnapshot>(closedIdx - startChart + 1);
            for (var i = startChart; i <= closedIdx; i++)
                closedChartList.Add(ReadBarAt(_chartBars, i));

            hasRsi = ScalperIndicators.TryComputeLatestRsi(closedChartList, _settings.RsiPeriod, out rsiValue);
            hasM5Atr = ScalperIndicators.TryComputeLatestAtr(closedChartList, _settings.M5AtrPeriod, out m5AtrPrice);

            var chartBarCloseUtc = ToUtc(_chartBars.OpenTimes[_chartBars.Count - 1]);
            if (chartBarCloseUtc <= closedChartBar.OpenTimeUtc)
                chartBarCloseUtc = closedChartBar.OpenTimeUtc.AddMinutes(GetTimeFrameMinutes(_robot.TimeFrame));

            var closedH1List = CollectClosedH1BarsUpTo(chartBarCloseUtc);
            hasH1Regime = ScalperIndicators.TryComputeH1Regime(
                closedH1List,
                _settings.H1FastEmaPeriod,
                _settings.H1SlowEmaPeriod,
                _settings.H1AtrPeriod,
                out h1TrendDirection,
                out h1AtrBps);

            return true;
        }

        /// <summary>
        /// 按收盘时间边界收集已收盘 H1 K 线，严禁读取未收盘的当前小时柱子。
        /// </summary>
        /// <param name="chartBarCloseUtc">当前图表已收盘 K 线的收盘 UTC 时间。</param>
        /// <returns>按时间升序排列的已收盘 H1 K 线列表。</returns>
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
        /// 读取指定下标的 K 线不可变快照。
        /// </summary>
        /// <param name="bars">K 线序列。</param>
        /// <param name="index">索引。</param>
        /// <returns>K 线快照。</returns>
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
        /// 将平台时间统一标记为 UTC Kind。
        /// </summary>
        /// <param name="dt">输入时间。</param>
        /// <returns>UTC 时间。</returns>
        private static DateTime ToUtc(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }

        /// <summary>
        /// 获取常见图表周期分钟数。
        /// </summary>
        /// <param name="tf">时间周期。</param>
        /// <returns>分钟数。</returns>
        private static int GetTimeFrameMinutes(TimeFrame tf)
        {
            if (tf == TimeFrame.Minute) return 1;
            if (tf == TimeFrame.Minute5) return 5;
            if (tf == TimeFrame.Minute15) return 15;
            if (tf == TimeFrame.Minute30) return 30;
            if (tf == TimeFrame.Hour) return 60;
            return 5;
        }
    }
}

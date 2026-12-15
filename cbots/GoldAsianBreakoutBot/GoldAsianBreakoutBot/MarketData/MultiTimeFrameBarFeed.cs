using System;
using System.Collections.Generic;
using cAlgo.API;
using GoldAsianBreakoutBot.Core;

namespace cAlgo.Robots.GoldAsianBreakout.MarketData
{
    /// <summary>
    /// 多周期行情数据适配层，负责加载当前图表周期与 1 小时周期 K 线、执行历史预热，
    /// 并严格按 UTC 收盘时间边界提取已收盘 K 线快照（绝不混用未收盘柱子与跨周期索引）。
    /// </summary>
    internal sealed class MultiTimeFrameBarFeed
    {
        private readonly Robot _robot;
        private readonly Bars _chartBars;
        private readonly Bars _h1Bars;
        private readonly GoldAsianBreakoutSettings _settings;

        /// <summary>
        /// 使用已预热校验的图表周期与 H1 周期 K 线序列构建行情适配层。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="chartBars">当前图表 K 线序列。</param>
        /// <param name="h1Bars">1 小时 K 线序列。</param>
        /// <param name="settings">策略配置。</param>
        private MultiTimeFrameBarFeed(
            Robot robot,
            Bars chartBars,
            Bars h1Bars,
            GoldAsianBreakoutSettings settings)
        {
            _robot = robot;
            _chartBars = chartBars;
            _h1Bars = h1Bars;
            _settings = settings;
        }

        /// <summary>
        /// 加载图表周期与 H1 周期历史 K 线并检查最小可用长度。
        /// </summary>
        /// <param name="robot">cTrader Robot 实例。</param>
        /// <param name="settings">策略配置。</param>
        /// <param name="feed">成功时输出初始化完成的数据提供器。</param>
        /// <param name="errorMessage">失败时输出错误说明。</param>
        /// <returns>数据加载成功且满足最小预热长度时返回 true。</returns>
        public static bool TryCreate(
            Robot robot,
            GoldAsianBreakoutSettings settings,
            out MultiTimeFrameBarFeed? feed,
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
                errorMessage = "无法获取图表或 1 小时周期历史 K 线序列。";
                return false;
            }

            // 预热足够的 1H K 线（至少 H1AtrPeriod * 4 根）以消除 Wilder ATR 初始收敛偏差
            var targetH1Bars = Math.Max(settings.H1AtrPeriod * 6, 120);
            for (var attempt = 0; attempt < 5 && h1Bars.Count < targetH1Bars; attempt++)
            {
                var loaded = h1Bars.LoadMoreHistory();
                if (loaded <= 0)
                    break;
            }

            if (chartBars.Count < 2)
            {
                feed = null;
                errorMessage = "图表历史 K 线数量不足 2 根，无法读取已收盘 K 线。";
                return false;
            }

            if (settings.EnableH1VolGate && h1Bars.Count < settings.H1AtrPeriod + 2)
            {
                feed = null;
                errorMessage = "1 小时历史 K 线数量不足以计算稳定的 ATR 波动率门控。";
                return false;
            }

            feed = new MultiTimeFrameBarFeed(robot, chartBars, h1Bars, settings);
            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// 在启动时回放当日早先已收盘的图表 K 线以重建亚盘箱体（适用于盘中启动或重启）。
        /// </summary>
        /// <param name="engine">核心状态机实例。</param>
        public void WarmupCurrentUtcDayBox(GoldAsianBreakoutEngine engine)
        {
            if (_chartBars.Count < 2)
                return;

            var latestClosedIdx = _chartBars.Count - 2;
            var latestClosedUtc = ToUtc(_chartBars.OpenTimes[latestClosedIdx]).Date;

            // 倒推找到当日第一根 K 线，避免扫描全历史
            var startIdx = latestClosedIdx;
            while (startIdx > 0 && ToUtc(_chartBars.OpenTimes[startIdx - 1]).Date == latestClosedUtc)
            {
                startIdx--;
            }

            for (var i = startIdx; i <= latestClosedIdx; i++)
            {
                engine.WarmupClosedBar(ReadBarAt(_chartBars, i));
            }
        }

        /// <summary>
        /// 获取当前图表最新一根已收盘 K 线及其对应的最新已收盘 H1 ATR 基点波动率。
        /// </summary>
        /// <param name="closedChartBar">输出最新已收盘图表 K 线快照。</param>
        /// <param name="hasValidH1Atr">输出 H1 ATR 是否计算成功。</param>
        /// <param name="h1AtrBps">输出 H1 ATR 基点值。</param>
        /// <returns>成功读取到最新已收盘图表 K 线时返回 true。</returns>
        public bool TryGetLatestClosedSnapshot(
            out ClosedBarSnapshot closedChartBar,
            out bool hasValidH1Atr,
            out double h1AtrBps)
        {
            closedChartBar = default;
            hasValidH1Atr = false;
            h1AtrBps = 0.0;

            if (_chartBars.Count < 2)
                return false;

            var closedIndex = _chartBars.Count - 2;
            closedChartBar = ReadBarAt(_chartBars, closedIndex);

            // 正在形成中的当前柱子开盘时间即上一根已收盘柱子的收盘时间边界
            var chartBarCloseTimeUtc = ToUtc(_chartBars.OpenTimes[_chartBars.Count - 1]);
            if (chartBarCloseTimeUtc <= closedChartBar.OpenTimeUtc)
            {
                chartBarCloseTimeUtc = closedChartBar.OpenTimeUtc.AddMinutes(GetTimeFrameMinutes(_robot.TimeFrame));
            }

            var closedH1Bars = CollectClosedH1BarsUpTo(chartBarCloseTimeUtc);
            hasValidH1Atr = H1AtrCalculator.TryComputeLatestAtrBps(closedH1Bars, _settings.H1AtrPeriod, out h1AtrBps);
            return true;
        }

        /// <summary>
        /// 收集所有收盘时间不晚于指定 UTC 边界的已收盘 1 小时 K 线（最多取最近 H1AtrPeriod * 6 根）。
        /// 严格依据 OpenTime + 1h &lt;= chartBarCloseTimeUtc 过滤，杜绝跨周期未收盘柱泄漏。
        /// </summary>
        /// <param name="chartBarCloseTimeUtc">当前图表已收盘 K 线的收盘 UTC 边界。</param>
        /// <returns>按开盘时间升序排列的已收盘 H1 K 线列表。</returns>
        private IReadOnlyList<ClosedBarSnapshot> CollectClosedH1BarsUpTo(DateTime chartBarCloseTimeUtc)
        {
            var result = new List<ClosedBarSnapshot>();
            var maxNeeded = Math.Max(_settings.H1AtrPeriod * 6, 120);

            var lastClosedH1Idx = _h1Bars.Count - 1;
            while (lastClosedH1Idx >= 0)
            {
                var openUtc = ToUtc(_h1Bars.OpenTimes[lastClosedH1Idx]);
                if (openUtc.AddHours(1) <= chartBarCloseTimeUtc)
                    break;
                lastClosedH1Idx--;
            }

            if (lastClosedH1Idx < 0)
                return result;

            var startIdx = Math.Max(0, lastClosedH1Idx - maxNeeded + 1);
            for (var i = startIdx; i <= lastClosedH1Idx; i++)
            {
                result.Add(ReadBarAt(_h1Bars, i));
            }

            return result;
        }

        /// <summary>
        /// 从指定 K 线序列下标读取不可变 K 线快照。
        /// </summary>
        /// <param name="bars">cTrader K 线序列。</param>
        /// <param name="index">K 线索引。</param>
        /// <returns>封装后的 <see cref="ClosedBarSnapshot"/>。</returns>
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
        /// 将 cTrader 平台时间转换为 UTC Kind（Robot 已声明 TimeZones.UTC）。
        /// </summary>
        /// <param name="dt">输入时间。</param>
        /// <returns>UTC 时间。</returns>
        private static DateTime ToUtc(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc
                ? dt
                : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }

        /// <summary>
        /// 获取常见图表周期的分钟数，用于推导默认收盘时间兜底。
        /// </summary>
        /// <param name="tf">图表周期。</param>
        /// <returns>对应分钟数。</returns>
        private static int GetTimeFrameMinutes(TimeFrame tf)
        {
            if (tf == TimeFrame.Minute) return 1;
            if (tf == TimeFrame.Minute5) return 5;
            if (tf == TimeFrame.Minute15) return 15;
            if (tf == TimeFrame.Minute30) return 30;
            if (tf == TimeFrame.Hour) return 60;
            return 15;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace PinbarOnnxBot.Core.Data
{
    /// <summary>描述相邻 H1 行情之间需要解释的时间缺口。</summary>
    public sealed class HistoricalBarGap
    {
        /// <summary>初始化不可变缺口记录。</summary>
        /// <param name="previousOpenTimeUtc">缺口前一根 K 线 UTC 开盘时间。</param>
        /// <param name="nextOpenTimeUtc">缺口后一根 K 线 UTC 开盘时间。</param>
        /// <param name="kind">自动识别的缺口类别。</param>
        public HistoricalBarGap(DateTime previousOpenTimeUtc, DateTime nextOpenTimeUtc, HistoricalBarGapKind kind)
        {
            PreviousOpenTimeUtc = previousOpenTimeUtc;
            NextOpenTimeUtc = nextOpenTimeUtc;
            Kind = kind;
        }

        /// <summary>缺口前一根 K 线 UTC 开盘时间。</summary>
        public DateTime PreviousOpenTimeUtc { get; }

        /// <summary>缺口后一根 K 线 UTC 开盘时间。</summary>
        public DateTime NextOpenTimeUtc { get; }

        /// <summary>自动识别的缺口类别。</summary>
        public HistoricalBarGapKind Kind { get; }

        /// <summary>相邻 K 线开盘时间的小时差。</summary>
        public double DurationHours => (NextOpenTimeUtc - PreviousOpenTimeUtc).TotalHours;
    }

    /// <summary>定义 H1 缺口的保守自动分类。</summary>
    public enum HistoricalBarGapKind
    {
        /// <summary>相邻开盘相差两小时，通常对应每日例行休市。</summary>
        ScheduledSessionBreak,

        /// <summary>跨周末或至少 48 小时的市场关闭。</summary>
        WeekendOrExtendedClosure,

        /// <summary>无法仅凭时间戳证明为例行休市，必须人工核对交易日历。</summary>
        RequiresCalendarReview
    }

    /// <summary>汇总历史行情的结构与数值质量审计结果。</summary>
    public sealed class HistoricalBarAuditResult
    {
        /// <summary>初始化不可变审计结果。</summary>
        /// <param name="rowCount">输入总行数。</param>
        /// <param name="uniqueRowCount">按 UTC 开盘时间去重后的行数。</param>
        /// <param name="duplicateCount">重复 UTC 开盘时间数量。</param>
        /// <param name="outOfOrderCount">输入顺序逆序数量。</param>
        /// <param name="nonFiniteCount">包含非有限 OHLC 的行数。</param>
        /// <param name="invalidOhlcCount">违反 OHLC 不变量的行数。</param>
        /// <param name="zeroRangeCount">最高价等于最低价的行数。</param>
        /// <param name="negativeTickVolumeCount">tick volume 小于零的行数。</param>
        /// <param name="gaps">按去重升序数据识别的全部大于一小时缺口。</param>
        public HistoricalBarAuditResult(
            int rowCount,
            int uniqueRowCount,
            int duplicateCount,
            int outOfOrderCount,
            int nonFiniteCount,
            int invalidOhlcCount,
            int zeroRangeCount,
            int negativeTickVolumeCount,
            IReadOnlyList<HistoricalBarGap> gaps)
        {
            RowCount = rowCount;
            UniqueRowCount = uniqueRowCount;
            DuplicateCount = duplicateCount;
            OutOfOrderCount = outOfOrderCount;
            NonFiniteCount = nonFiniteCount;
            InvalidOhlcCount = invalidOhlcCount;
            ZeroRangeCount = zeroRangeCount;
            NegativeTickVolumeCount = negativeTickVolumeCount;
            Gaps = gaps;
        }

        /// <summary>输入总行数。</summary>
        public int RowCount { get; }

        /// <summary>按 UTC 开盘时间去重后的行数。</summary>
        public int UniqueRowCount { get; }

        /// <summary>重复 UTC 开盘时间数量。</summary>
        public int DuplicateCount { get; }

        /// <summary>输入顺序逆序数量。</summary>
        public int OutOfOrderCount { get; }

        /// <summary>包含非有限 OHLC 的行数。</summary>
        public int NonFiniteCount { get; }

        /// <summary>违反 OHLC 不变量的行数。</summary>
        public int InvalidOhlcCount { get; }

        /// <summary>最高价等于最低价的行数。</summary>
        public int ZeroRangeCount { get; }

        /// <summary>tick volume 小于零的行数。</summary>
        public int NegativeTickVolumeCount { get; }

        /// <summary>按去重升序数据识别的全部大于一小时缺口。</summary>
        public IReadOnlyList<HistoricalBarGap> Gaps { get; }
    }

    /// <summary>对 H1 历史行情执行不修改输入的保守质量审计。</summary>
    public static class HistoricalBarAuditor
    {
        /// <summary>检查重复、乱序、非有限值、OHLC 不变量、零波幅、负成交量和时间缺口。</summary>
        /// <param name="bars">保持原始获取顺序的 H1 历史行情。</param>
        /// <returns>不包含价格填充或修复的审计结果。</returns>
        public static HistoricalBarAuditResult Audit(IEnumerable<HistoricalBar> bars)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));

            var input = bars.ToArray();
            if (input.Any(bar => bar == null))
                throw new ArgumentException("Historical bar collection contains null.", nameof(bars));

            var duplicateCount = input.Length - input.Select(bar => bar.OpenTimeUtc).Distinct().Count();
            var outOfOrderCount = CountOutOfOrder(input);
            var nonFiniteCount = input.Count(ContainsNonFiniteOhlc);
            var invalidOhlcCount = input.Count(IsInvalidOhlc);
            var zeroRangeCount = input.Count(bar => bar.High == bar.Low);
            var negativeTickVolumeCount = input.Count(bar => bar.TickVolume < 0);
            var normalized = HistoricalBarNormalizer.Normalize(input);
            var gaps = FindGaps(normalized);

            return new HistoricalBarAuditResult(
                input.Length,
                normalized.Count,
                duplicateCount,
                outOfOrderCount,
                nonFiniteCount,
                invalidOhlcCount,
                zeroRangeCount,
                negativeTickVolumeCount,
                gaps);
        }

        /// <summary>统计输入中时间戳相对前一行倒退的次数。</summary>
        /// <param name="bars">保持原始顺序的历史行情。</param>
        /// <returns>严格逆序的相邻行数量。</returns>
        private static int CountOutOfOrder(IReadOnlyList<HistoricalBar> bars)
        {
            var count = 0;
            for (var index = 1; index < bars.Count; index++)
            {
                if (bars[index].OpenTimeUtc < bars[index - 1].OpenTimeUtc)
                    count++;
            }

            return count;
        }

        /// <summary>检查 OHLC 是否包含 NaN 或无穷值。</summary>
        /// <param name="bar">待检查 K 线。</param>
        /// <returns>任一 OHLC 字段非有限时返回 true。</returns>
        private static bool ContainsNonFiniteOhlc(HistoricalBar bar)
        {
            return !IsFinite(bar.Open) || !IsFinite(bar.High) || !IsFinite(bar.Low) || !IsFinite(bar.Close);
        }

        /// <summary>检查最高价和最低价是否包络开盘价与收盘价。</summary>
        /// <param name="bar">待检查 K 线。</param>
        /// <returns>有限值 K 线违反 OHLC 不变量时返回 true。</returns>
        private static bool IsInvalidOhlc(HistoricalBar bar)
        {
            if (ContainsNonFiniteOhlc(bar))
                return false;

            return bar.High < bar.Low
                || bar.High < bar.Open
                || bar.High < bar.Close
                || bar.Low > bar.Open
                || bar.Low > bar.Close;
        }

        /// <summary>判断双精度值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>识别规范化 H1 行情中所有大于一小时的相邻开盘时间差。</summary>
        /// <param name="bars">按 UTC 去重升序的 H1 行情。</param>
        /// <returns>包含保守自动分类的缺口列表。</returns>
        private static IReadOnlyList<HistoricalBarGap> FindGaps(IReadOnlyList<HistoricalBar> bars)
        {
            var gaps = new List<HistoricalBarGap>();
            for (var index = 1; index < bars.Count; index++)
            {
                var previous = bars[index - 1].OpenTimeUtc;
                var next = bars[index].OpenTimeUtc;
                var duration = next - previous;
                if (duration <= TimeSpan.FromHours(1))
                    continue;

                gaps.Add(new HistoricalBarGap(previous, next, ClassifyGap(previous, next)));
            }

            return gaps;
        }

        /// <summary>仅根据持续时间和星期边界对缺口进行保守初筛。</summary>
        /// <param name="previous">缺口前一根 K 线 UTC 开盘时间。</param>
        /// <param name="next">缺口后一根 K 线 UTC 开盘时间。</param>
        /// <returns>例行休市、周末长休市或需要交易日历复核。</returns>
        private static HistoricalBarGapKind ClassifyGap(DateTime previous, DateTime next)
        {
            var duration = next - previous;
            if (duration == TimeSpan.FromHours(2))
                return HistoricalBarGapKind.ScheduledSessionBreak;

            if (duration >= TimeSpan.FromHours(48)
                || previous.DayOfWeek == DayOfWeek.Friday
                    && (next.DayOfWeek == DayOfWeek.Sunday || next.DayOfWeek == DayOfWeek.Monday))
            {
                return HistoricalBarGapKind.WeekendOrExtendedClosure;
            }

            return HistoricalBarGapKind.RequiresCalendarReview;
        }
    }
}

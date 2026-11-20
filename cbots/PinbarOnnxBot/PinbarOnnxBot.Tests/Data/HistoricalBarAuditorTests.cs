using System;
using System.Linq;
using PinbarOnnxBot.Core.Data;
using Xunit;

namespace PinbarOnnxBot.Tests.Data
{
    /// <summary>验证历史行情审计不会静默修复价格或缺口。</summary>
    public sealed class HistoricalBarAuditorTests
    {
        /// <summary>确认结构、数值和成交量异常被分别统计。</summary>
        [Fact]
        public void Audit_ReportsStructuralAndNumericProblems()
        {
            var first = new DateTime(2023, 1, 2, 0, 0, 0, DateTimeKind.Utc);
            var result = HistoricalBarAuditor.Audit(new[]
            {
                new HistoricalBar(first.AddHours(1), 10, 12, 9, 11, 10),
                new HistoricalBar(first, 10, 9, 8, 11, 10),
                new HistoricalBar(first, double.NaN, 10, 9, 9.5, -1),
                new HistoricalBar(first.AddHours(2), 8, 8, 8, 8, 1)
            });

            Assert.Equal(4, result.RowCount);
            Assert.Equal(3, result.UniqueRowCount);
            Assert.Equal(1, result.DuplicateCount);
            Assert.Equal(1, result.OutOfOrderCount);
            Assert.Equal(1, result.NonFiniteCount);
            Assert.Equal(1, result.InvalidOhlcCount);
            Assert.Equal(1, result.ZeroRangeCount);
            Assert.Equal(1, result.NegativeTickVolumeCount);
        }

        /// <summary>确认例行休市、周末和待日历复核缺口不会被混为真实缺失。</summary>
        [Fact]
        public void Audit_ClassifiesGapsConservatively()
        {
            var friday = new DateTime(2023, 1, 6, 21, 0, 0, DateTimeKind.Utc);
            var bars = new[]
            {
                new HistoricalBar(friday, 1, 2, 0.5, 1.5, 10),
                new HistoricalBar(friday.AddDays(2).AddHours(2), 1, 2, 0.5, 1.5, 10),
                new HistoricalBar(friday.AddDays(2).AddHours(4), 1, 2, 0.5, 1.5, 10),
                new HistoricalBar(friday.AddDays(2).AddHours(10), 1, 2, 0.5, 1.5, 10)
            };

            var result = HistoricalBarAuditor.Audit(bars);

            Assert.Equal(3, result.Gaps.Count);
            Assert.Equal(HistoricalBarGapKind.WeekendOrExtendedClosure, result.Gaps[0].Kind);
            Assert.Equal(HistoricalBarGapKind.ScheduledSessionBreak, result.Gaps[1].Kind);
            Assert.Equal(HistoricalBarGapKind.RequiresCalendarReview, result.Gaps[2].Kind);
            Assert.Equal(6, result.Gaps.Last().DurationHours);
        }
    }
}

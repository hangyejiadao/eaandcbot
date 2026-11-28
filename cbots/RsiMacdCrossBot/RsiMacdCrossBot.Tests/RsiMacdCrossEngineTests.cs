using System;
using RsiMacdCrossBot.Core;
using Xunit;

namespace RsiMacdCrossBot.Tests
{
    public sealed class RsiMacdCrossEngineTests
    {
        private static ClosedRsiBarSnapshot RsiBar(DateTime openUtc, string tf, double rsi)
        {
            return new ClosedRsiBarSnapshot(
                true,
                openUtc,
                TimeFrameDuration.CalculateBarCloseTimeUtc(openUtc, tf),
                rsi);
        }

        private static ClosedMacdBarSnapshot MacdBar(
            DateTime openUtc,
            string tf,
            double mainPrev,
            double signalPrev,
            double mainCurr,
            double signalCurr)
        {
            return new ClosedMacdBarSnapshot(
                true,
                openUtc,
                TimeFrameDuration.CalculateBarCloseTimeUtc(openUtc, tf),
                mainCurr,
                mainPrev,
                signalCurr,
                signalPrev);
        }

        [Fact]
        public void SameTimeFrame_OversoldThenGoldenCross_TriggersBuyAndResetsPending()
        {
            var engine = new RsiMacdCrossEngine(30.0, 70.0);
            var t0 = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
            var t1 = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);

            // 同根 K 线同时超卖+金叉：只登记等待，不在当根直接下单
            var o0 = engine.Evaluate(
                RsiBar(t0, "Hour", 25.0),
                MacdBar(t0, "Hour", -0.1, 0.0, 0.2, 0.0));

            Assert.Equal(EntrySignalType.None, o0.Signal);
            Assert.Equal(PendingSignalDirection.Long, o0.NewlyArmedDirection);
            Assert.Equal(PendingSignalDirection.Long, engine.PendingSignal);

            // 下一根 K 线出现金叉（RSI 仍处于超卖）：触发做多并清空等待状态，且不在当根重新登记
            var o1 = engine.Evaluate(
                RsiBar(t1, "Hour", 28.0),
                MacdBar(t1, "Hour", 0.0, 0.0, 0.15, 0.05));

            Assert.Equal(EntrySignalType.Buy, o1.Signal);
            Assert.Equal(t1, o1.SignalBarOpenTimeUtc);
            Assert.Equal(PendingSignalDirection.None, engine.PendingSignal);

            // 同根已处理 K 线重复 tick 不重复触发
            var o1Repeat = engine.Evaluate(
                RsiBar(t1, "Hour", 28.0),
                MacdBar(t1, "Hour", 0.0, 0.0, 0.15, 0.05));
            Assert.Equal(EntrySignalType.None, o1Repeat.Signal);
        }

        [Fact]
        public void SameTimeFrame_OverboughtThenDeathCross_TriggersSell()
        {
            var engine = new RsiMacdCrossEngine(30.0, 70.0);
            var t0 = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
            var t1 = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);

            var o0 = engine.Evaluate(
                RsiBar(t0, "Hour", 75.0),
                MacdBar(t0, "Hour", 0.3, 0.2, 0.4, 0.2));
            Assert.Equal(PendingSignalDirection.Short, o0.NewlyArmedDirection);

            var o1 = engine.Evaluate(
                RsiBar(t1, "Hour", 62.0),
                MacdBar(t1, "Hour", 0.2, 0.2, 0.1, 0.15));
            Assert.Equal(EntrySignalType.Sell, o1.Signal);
            Assert.Equal(PendingSignalDirection.None, engine.PendingSignal);
        }

        [Fact]
        public void SameTimeFrame_OversoldArmedThenFlipsOverboughtOnGoldenCross_BlocksBuyAndArmsShort()
        {
            var engine = new RsiMacdCrossEngine(30.0, 70.0);
            var t0 = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
            var t1 = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);

            engine.Evaluate(RsiBar(t0, "Hour", 24.0), MacdBar(t0, "Hour", -0.3, -0.1, -0.2, -0.1));
            Assert.Equal(PendingSignalDirection.Long, engine.PendingSignal);

            var o1 = engine.Evaluate(
                RsiBar(t1, "Hour", 72.0),
                MacdBar(t1, "Hour", -0.1, 0.0, 0.2, 0.0));

            Assert.Equal(EntrySignalType.None, o1.Signal);
            Assert.Equal(PendingSignalDirection.Short, o1.NewlyArmedDirection);
            Assert.Equal(PendingSignalDirection.Short, engine.PendingSignal);
        }

        [Fact]
        public void SmallerMacdTimeFrame_ChartH1MacdM15_TriggersOnM15CloseBeforeNextH1Close()
        {
            var engine = new RsiMacdCrossEngine(30.0, 70.0);
            var h1Open = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);     // 收盘 11:00
            var m15Before = new DateTime(2026, 11, 20, 10, 45, 0, DateTimeKind.Utc); // 收盘 11:00
            var m15Next = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);    // 收盘 11:15

            // 11:00 H1 收盘超卖，同时 M15 10:45 收盘无金叉 -> 登记做多等待
            var o0 = engine.Evaluate(
                RsiBar(h1Open, "Hour", 26.0),
                MacdBar(m15Before, "Minute15", -0.2, -0.1, -0.15, -0.1));
            Assert.Equal(PendingSignalDirection.Long, o0.NewlyArmedDirection);

            // 11:15 M15 新收盘出现金叉（H1 尚未收新柱）-> 立即触发做多
            var o1 = engine.Evaluate(
                RsiBar(h1Open, "Hour", 26.0),
                MacdBar(m15Next, "Minute15", -0.15, -0.1, 0.05, -0.05));

            Assert.Equal(EntrySignalType.Buy, o1.Signal);
            Assert.Equal(m15Next, o1.SignalBarOpenTimeUtc);
            Assert.Equal(PendingSignalDirection.None, engine.PendingSignal);
        }

        [Fact]
        public void LargerMacdTimeFrame_ChartM15MacdH1_IgnoresStaleCrossAndTriggersOnNextH1Cross()
        {
            var engine = new RsiMacdCrossEngine(30.0, 70.0);
            var h1Stale = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc); // 收盘 11:00
            var m15Arm = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);  // 收盘 11:15
            var h1Next = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);  // 收盘 12:00
            var m15Later = new DateTime(2026, 11, 20, 11, 45, 0, DateTimeKind.Utc); // 收盘 12:00

            // 11:15 M15 超卖，但此时 H1 10:00（收盘 11:00）的旧金叉发生得更早 -> 不应误触发
            var o0 = engine.Evaluate(
                RsiBar(m15Arm, "Minute15", 22.0),
                MacdBar(h1Stale, "Hour", -0.1, 0.0, 0.2, 0.0));
            Assert.Equal(EntrySignalType.None, o0.Signal);
            Assert.Equal(PendingSignalDirection.Long, engine.PendingSignal);

            // 12:00 H1 11:00 K 线收盘并形成新金叉 -> 晚于 11:15，正常触发做多
            var o1 = engine.Evaluate(
                RsiBar(m15Later, "Minute15", 45.0),
                MacdBar(h1Next, "Hour", -0.05, 0.0, 0.1, 0.0));

            Assert.Equal(EntrySignalType.Buy, o1.Signal);
            Assert.Equal(h1Next, o1.SignalBarOpenTimeUtc);
        }

        [Fact]
        public void TimeFrameDuration_Monthly_HandlesCalendarMonthBoundaries()
        {
            var jan = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var dec = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

            Assert.Equal(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
                TimeFrameDuration.CalculateBarCloseTimeUtc(jan, "Monthly"));
            Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                TimeFrameDuration.CalculateBarCloseTimeUtc(dec, "Monthly"));
        }
    }
}

using System;
using MacdRsiCrossBot.Core;
using Xunit;

namespace MacdRsiCrossBot.Tests
{
    public sealed class MacdRsiCrossEngineTests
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
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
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
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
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
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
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
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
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
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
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
                TimeFrameDuration.CalculateBarCloseTimeUtc(dec, "Month1"));
            Assert.Equal(new DateTime(2026, 1, 1, 1, 0, 0, DateTimeKind.Utc),
                TimeFrameDuration.CalculateBarCloseTimeUtc(jan, "HeikinHour"));
        }

        [Fact]
        public void EvaluateBatch_H1ChartM30Macd_BackfillsEarlierClosedDeathCrossWithoutLookAhead()
        {
            // 模拟 H1 开盘价回测：10:00 H1 超买登记后，11:00 才回调；期间 10:00-10:30 的 M30 柱出现死叉，
            // 且 10:00-11:00 H1 收盘时 RSI 已跌至超卖区 -> 必须先评估 10:30 收盘的 M30 死叉并触发做空，再处理 11:00 H1 超卖登记。
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
            var h1First = new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc);   // 收盘 10:00
            var m30Init = new DateTime(2026, 11, 20, 9, 30, 0, DateTimeKind.Utc);  // 收盘 10:00
            var h1Second = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc); // 收盘 11:00
            var m30Cross = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc); // 收盘 10:30（死叉）
            var m30After = new DateTime(2026, 11, 20, 10, 30, 0, DateTimeKind.Utc);// 收盘 11:00（无交叉）

            var initOutcomes = engine.EvaluateBatch(
                RsiBar(h1First, "Hour", 75.0),
                new[] { MacdBar(m30Init, "Minute30", 0.3, 0.2, 0.4, 0.25) });

            Assert.Single(initOutcomes);
            Assert.Equal(PendingSignalDirection.Short, engine.PendingSignal);

            var batchOutcomes = engine.EvaluateBatch(
                RsiBar(h1Second, "Hour", 25.0),
                new[]
                {
                    MacdBar(m30Cross, "Minute30", 0.4, 0.25, 0.1, 0.20),
                    MacdBar(m30After, "Minute30", 0.1, 0.20, 0.05, 0.15)
                });

            Assert.Equal(2, batchOutcomes.Count);
            Assert.Equal(EntrySignalType.Sell, batchOutcomes[0].Signal);
            Assert.Equal(m30Cross, batchOutcomes[0].SignalBarOpenTimeUtc);
            Assert.Equal(MacdCrossDirection.DeathCross, batchOutcomes[0].ObservedMacdCross);
            Assert.Equal(MacdCrossSkipReason.None, batchOutcomes[0].CrossSkipReason);

            Assert.Equal(EntrySignalType.None, batchOutcomes[1].Signal);
            Assert.Equal(PendingSignalDirection.Long, batchOutcomes[1].NewlyArmedDirection);
            Assert.Equal(PendingSignalDirection.Long, engine.PendingSignal);
            Assert.Equal(m30After, engine.LastProcessedMacdBarUtc);
        }

        [Fact]
        public void EvaluateBatch_H1ChartM30Macd_BackfillsEarlierClosedGoldenCrossForBuy()
        {
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
            var h1First = new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc);   // 收盘 10:00
            var m30Init = new DateTime(2026, 11, 20, 9, 30, 0, DateTimeKind.Utc);  // 收盘 10:00
            var h1Second = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc); // 收盘 11:00
            var m30Cross = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc); // 收盘 10:30（金叉）
            var m30After = new DateTime(2026, 11, 20, 10, 30, 0, DateTimeKind.Utc);// 收盘 11:00（无交叉）

            engine.EvaluateBatch(
                RsiBar(h1First, "Hour", 24.0),
                new[] { MacdBar(m30Init, "Minute30", -0.3, -0.2, -0.4, -0.25) });
            Assert.Equal(PendingSignalDirection.Long, engine.PendingSignal);

            var batchOutcomes = engine.EvaluateBatch(
                RsiBar(h1Second, "Hour", 48.0),
                new[]
                {
                    MacdBar(m30Cross, "Minute30", -0.4, -0.25, -0.1, -0.20),
                    MacdBar(m30After, "Minute30", -0.1, -0.20, 0.05, -0.10)
                });

            Assert.Equal(2, batchOutcomes.Count);
            Assert.Equal(EntrySignalType.Buy, batchOutcomes[0].Signal);
            Assert.Equal(m30Cross, batchOutcomes[0].SignalBarOpenTimeUtc);
            Assert.Equal(PendingSignalDirection.None, engine.PendingSignal);
            Assert.Equal(RsiZone.Neutral, engine.CurrentRsiZone);
        }

        [Fact]
        public void Evaluate_ReportsCrossSkipReasonsForDiagnostics()
        {
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
            var t0 = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
            var t1 = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);
            var t2 = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

            // 1. 无等待状态出现金叉 -> NoPendingSignal
            var noPending = engine.Evaluate(
                RsiBar(t0, "Hour", 50.0),
                MacdBar(t0, "Hour", -0.1, 0.0, 0.1, 0.0));
            Assert.Equal(MacdCrossDirection.GoldenCross, noPending.ObservedMacdCross);
            Assert.Equal(MacdCrossSkipReason.NoPendingSignal, noPending.CrossSkipReason);

            // 2. 登记超卖等待做多，随后出现反向死叉 -> PendingDirectionMismatch
            engine.Evaluate(RsiBar(t1, "Hour", 25.0), MacdBar(t1, "Hour", 0.1, 0.0, 0.2, 0.05));
            var mismatch = engine.Evaluate(
                RsiBar(t2, "Hour", 45.0),
                MacdBar(t2, "Hour", 0.2, 0.05, -0.1, 0.0));
            Assert.Equal(MacdCrossDirection.DeathCross, mismatch.ObservedMacdCross);
            Assert.Equal(MacdCrossSkipReason.PendingDirectionMismatch, mismatch.CrossSkipReason);

            // 3. 登记超卖等待做多，下一根金叉时 RSI 反转至超买 -> OppositeRsiZone
            var t3 = new DateTime(2026, 11, 20, 13, 0, 0, DateTimeKind.Utc);
            var oppositeZone = engine.Evaluate(
                RsiBar(t3, "Hour", 75.0),
                MacdBar(t3, "Hour", -0.1, 0.0, 0.2, 0.0));
            Assert.Equal(MacdCrossDirection.GoldenCross, oppositeZone.ObservedMacdCross);
            Assert.Equal(MacdCrossSkipReason.OppositeRsiZone, oppositeZone.CrossSkipReason);
        }

        [Fact]
        public void Evaluate_ReportsMacdCrossAndContinuationStates()
        {
            var engine = new MacdRsiCrossEngine(30.0, 70.0);
            var t0 = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
            var t1 = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);
            var t2 = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
            var t3 = new DateTime(2026, 11, 20, 13, 0, 0, DateTimeKind.Utc);

            var golden = engine.Evaluate(RsiBar(t0, "Hour", 50.0), MacdBar(t0, "Hour", -0.1, 0.0, 0.2, 0.0));
            Assert.True(golden.HasMacdBarUpdate);
            Assert.Equal(MacdRelationState.GoldenCross, golden.MacdState);

            var bullish = engine.Evaluate(RsiBar(t1, "Hour", 55.0), MacdBar(t1, "Hour", 0.2, 0.0, 0.3, 0.1));
            Assert.True(bullish.HasMacdBarUpdate);
            Assert.Equal(MacdRelationState.BullishContinuation, bullish.MacdState);

            var death = engine.Evaluate(RsiBar(t2, "Hour", 55.0), MacdBar(t2, "Hour", 0.3, 0.1, -0.05, 0.05));
            Assert.True(death.HasMacdBarUpdate);
            Assert.Equal(MacdRelationState.DeathCross, death.MacdState);

            var bearish = engine.Evaluate(RsiBar(t3, "Hour", 45.0), MacdBar(t3, "Hour", -0.05, 0.05, -0.2, 0.0));
            Assert.True(bearish.HasMacdBarUpdate);
            Assert.Equal(MacdRelationState.BearishContinuation, bearish.MacdState);
        }
    }
}

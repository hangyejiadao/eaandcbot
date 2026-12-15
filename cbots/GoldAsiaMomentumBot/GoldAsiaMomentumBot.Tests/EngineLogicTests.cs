using System;
using GoldAsiaMomentumBot.Core;
using Xunit;

namespace GoldAsiaMomentumBot.Tests
{
    public sealed class EngineLogicTests
    {
        [Fact]
        public void PositiveAsiaReturnWithHighH1Vol_TriggersLongAt0700Bar()
        {
            var settings = new GoldAsiaMomentumSettings();
            var engine = new GoldAsiaMomentumEngine(settings);
            var day = new DateTime(2026, 9, 10, 0, 0, 0, DateTimeKind.Utc);

            // Day open at 00:00 = 2500.0, Asia closes at 06:30 = 2508.0 (+32 bps)
            Assert.Equal(MomentumActionType.None, engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day, 2500.0, 2503.0, 2499.0, 2502.0), true, 6.0, true, 1, 32.0, false).Action);

            Assert.Equal(MomentumActionType.None, engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(6).AddMinutes(30), 2505.0, 2509.0, 2504.0, 2508.0), true, 6.0, true, 1, 32.0, false).Action);

            var dec = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(7), 2508.0, 2510.0, 2507.0, 2509.0), true, 6.0, true, -1, 32.0, false);

            Assert.Equal(MomentumActionType.OpenLong, dec.Action);
            Assert.Equal(12.0, dec.StopLossDistancePrice, 6);
            Assert.Equal(15.0, dec.TakeProfitDistancePrice, 6);
            Assert.True(dec.AsiaReturnBps > 30.0);
        }

        [Fact]
        public void LowH1Volatility_BlocksEntryEvenWhenAsiaMoveIsLarge()
        {
            var settings = new GoldAsiaMomentumSettings { MinH1AtrBps = 28.0 };
            var engine = new GoldAsiaMomentumEngine(settings);
            var day = new DateTime(2026, 9, 11, 0, 0, 0, DateTimeKind.Utc);

            engine.EvaluateClosedBar(new ClosedBarSnapshot(day, 2500.0, 2501.0, 2499.0, 2500.0), true, 5.0, true, 0, 20.0, false);
            engine.EvaluateClosedBar(new ClosedBarSnapshot(day.AddHours(6).AddMinutes(30), 2492.0, 2493.0, 2490.0, 2491.0), true, 5.0, true, 0, 20.0, false);

            var dec = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(7), 2491.0, 2492.0, 2490.0, 2491.5), true, 5.0, true, -1, 22.0, false);

            Assert.Equal(MomentumActionType.None, dec.Action);
        }

        [Fact]
        public void EodHour_TriggersCloseSessionExit()
        {
            var settings = new GoldAsiaMomentumSettings { EodExitHourUtc = 16 };
            var engine = new GoldAsiaMomentumEngine(settings);
            var day = new DateTime(2026, 9, 12, 0, 0, 0, DateTimeKind.Utc);

            engine.EvaluateClosedBar(new ClosedBarSnapshot(day, 2500.0, 2502.0, 2499.0, 2501.0), true, 6.0, true, 1, 30.0, false);
            engine.RecordTradeOpened();

            var holdDec = engine.EvaluateClosedBar(new ClosedBarSnapshot(day.AddHours(15).AddMinutes(30), 2504.0, 2505.0, 2502.0, 2504.5), true, 6.0, true, 1, 30.0, true);
            Assert.Equal(MomentumActionType.None, holdDec.Action);

            var eodDec = engine.EvaluateClosedBar(new ClosedBarSnapshot(day.AddHours(16), 2504.5, 2506.0, 2503.0, 2505.0), true, 6.0, true, 1, 30.0, true);
            Assert.Equal(MomentumActionType.CloseSessionOrTimeExit, eodDec.Action);
        }

        [Fact]
        public void RestartWarmupAndSync_RestoresBaselineAndPreventsDuplicateSameDayEntry()
        {
            var settings = new GoldAsiaMomentumSettings();
            var engine = new GoldAsiaMomentumEngine(settings);
            var day = new DateTime(2026, 9, 14, 0, 0, 0, DateTimeKind.Utc);

            engine.WarmupDayBar(new ClosedBarSnapshot(day, 2500.0, 2502.0, 2499.0, 2501.0));
            engine.WarmupDayBar(new ClosedBarSnapshot(day.AddHours(6).AddMinutes(30), 2491.0, 2492.0, 2489.0, 2490.0));
            engine.SyncRestoredDayState(true, 0);

            Assert.Equal(2500.0, engine.CurrentDayOpenPrice);
            Assert.Equal(2490.0, engine.CurrentAsiaClosePrice);
            Assert.True(engine.HasTradedToday);

            var dec = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(7), 2490.0, 2491.0, 2489.0, 2490.5), true, 6.0, true, -1, 35.0, false);
            Assert.Equal(MomentumActionType.None, dec.Action);
        }
    }
}

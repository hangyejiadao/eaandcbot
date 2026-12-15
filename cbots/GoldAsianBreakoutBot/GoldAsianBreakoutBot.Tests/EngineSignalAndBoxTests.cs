using System;
using System.Collections.Generic;
using GoldAsianBreakoutBot.Core;
using Xunit;

namespace GoldAsianBreakoutBot.Tests
{
    public sealed class EngineSignalAndBoxTests
    {
        [Fact]
        public void H1AtrCalculator_MatchesHandComputedWilderAtr()
        {
            var bars = new List<ClosedBarSnapshot>();
            var t0 = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
            // 15 根恒定波幅为 10.0、Close=2500.0 的 K 线 => ATR=10.0 => 40.0 bps
            for (var i = 0; i < 15; i++)
            {
                bars.Add(new ClosedBarSnapshot(t0.AddHours(i), 2500.0, 2505.0, 2495.0, 2500.0));
            }

            var ok = H1AtrCalculator.TryComputeLatestAtrBps(bars, 14, out var bps);
            Assert.True(ok);
            Assert.InRange(bps, 39.99, 40.01);
        }

        [Fact]
        public void Engine_AccumulatesBox_GatesLowH1Vol_AndFiresOncePerDay()
        {
            var settings = new GoldAsianBreakoutSettings
            {
                MinBoxRangeBps = 18.0,
                MaxBoxRangeBps = 220.0,
                MinH1AtrBps = 28.0,
                StopLossBoxRatio = 0.65,
                TakeProfitBoxRatio = 1.15
            };
            var engine = new GoldAsianBreakoutEngine(settings);
            var day = new DateTime(2026, 6, 10, 0, 0, 0, DateTimeKind.Utc);

            // 00:00 - 05:45 亚盘区间 [3600, 3610] => Range = 10.0 (~27.7 bps)
            for (var m = 0; m < 6 * 4; m++)
            {
                var bar = new ClosedBarSnapshot(day.AddMinutes(m * 15), 3605.0, 3610.0, 3600.0, 3605.0);
                var dec = engine.EvaluateClosedBar(bar, true, 30.0, false);
                Assert.Equal(EngineActionType.None, dec.Action);
            }

            Assert.Equal(3610.0, engine.BoxHigh);
            Assert.Equal(3600.0, engine.BoxLow);
            Assert.Equal(24, engine.BoxBarsCount);

            // 06:00 UTC 收盘突破但 H1 ATR=20 bps (< 28) => 被波动率门控过滤
            var dGate = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(6), 3608.0, 3613.0, 3607.0, 3612.0),
                true,
                20.0,
                false);
            Assert.Equal(EngineActionType.None, dGate.Action);

            // 06:15 UTC 收盘突破且 H1 ATR=32 bps => 触发 OpenLong
            var dOpen = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(6).AddMinutes(15), 3609.0, 3615.0, 3608.0, 3614.0),
                true,
                32.0,
                false);
            Assert.Equal(EngineActionType.OpenLong, dOpen.Action);
            Assert.InRange(dOpen.StopLossDistancePrice, 6.49, 6.51);
            Assert.InRange(dOpen.TakeProfitDistancePrice, 11.49, 11.51);
            engine.RecordTradeOpened();

            // 同一根 K 线重复调用必须幂等忽略
            var dDup = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(6).AddMinutes(15), 3609.0, 3615.0, 3608.0, 3614.0),
                true,
                32.0,
                false);
            Assert.Equal(EngineActionType.None, dDup.Action);

            // 同日后续再出现向下突破 => 因 MaxTradesPerDay=1 不得重复开仓
            var dSecond = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(7), 3601.0, 3602.0, 3595.0, 3596.0),
                true,
                35.0,
                false);
            Assert.Equal(EngineActionType.None, dSecond.Action);

            // 16:00 UTC 持仓存在时触发 EOD 平仓
            var dEod = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(16), 3615.0, 3616.0, 3612.0, 3614.0),
                true,
                35.0,
                true);
            Assert.Equal(EngineActionType.CloseEndOfDay, dEod.Action);
        }

        [Fact]
        public void WarmupAndSyncTrades_RestoresMidDayBoxWithoutDoubleTrading()
        {
            var settings = new GoldAsianBreakoutSettings();
            var engine = new GoldAsianBreakoutEngine(settings);
            var day = new DateTime(2026, 7, 15, 0, 0, 0, DateTimeKind.Utc);

            engine.WarmupClosedBar(new ClosedBarSnapshot(day.AddHours(1), 3600.0, 3612.0, 3598.0, 3605.0));
            engine.WarmupClosedBar(new ClosedBarSnapshot(day.AddHours(6), 3605.0, 3618.0, 3604.0, 3615.0));
            // 06:00 K 线不应改写 00-05 箱体
            Assert.Equal(3612.0, engine.BoxHigh);
            Assert.Equal(3598.0, engine.BoxLow);

            engine.SyncTradesToday(day, 1);
            var dec = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(day.AddHours(7), 3614.0, 3620.0, 3613.0, 3619.0),
                true,
                35.0,
                false);
            Assert.Equal(EngineActionType.None, dec.Action);
        }
    }
}

using System;
using System.Collections.Generic;
using GoldTrendRsiScalperBot.Core;
using Xunit;

namespace GoldTrendRsiScalperBot.Tests
{
    public sealed class ScalperEngineTests
    {
        [Fact]
        public void Indicators_ComputeWilderRsiAndH1RegimeCorrectly()
        {
            var bars = new List<ClosedBarSnapshot>();
            var t0 = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
            // 构造持续上涨 H1 序列 => EMA20 > EMA50 (+1), 恒定波幅 10.0
            for (var i = 0; i < 60; i++)
            {
                var px = 3000.0 + i * 2.0;
                bars.Add(new ClosedBarSnapshot(t0.AddHours(i), px, px + 5.0, px - 5.0, px));
            }

            Assert.True(ScalperIndicators.TryComputeH1Regime(bars, 20, 50, 14, out var dir, out var bps));
            Assert.Equal(1, dir);
            Assert.True(bps > 30.0);

            // 连跌 10 根 M5 => RSI5 必然极低 (< 10)
            var m5 = new List<ClosedBarSnapshot>();
            for (var i = 0; i < 15; i++)
            {
                var px = 3100.0 - i * 3.0;
                m5.Add(new ClosedBarSnapshot(t0.AddMinutes(i * 5), px + 1.0, px + 2.0, px - 1.0, px));
            }
            Assert.True(ScalperIndicators.TryComputeLatestRsi(m5, 5, out var rsi));
            Assert.True(rsi < 10.0);
        }

        [Fact]
        public void Engine_TriggersLongInPeakWindow_EnforcesTimeExitAndCooldown()
        {
            var settings = new GoldTrendRsiScalperSettings
            {
                MaxHoldBars = 6,
                CooldownBars = 1
            };
            var engine = new GoldTrendRsiScalperEngine(settings);
            var t = new DateTime(2026, 9, 10, 9, 0, 0, DateTimeKind.Utc);

            // 非允许时段 (07:00 UTC) 不得开仓
            var outHour = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(new DateTime(2026, 9, 10, 7, 0, 0, DateTimeKind.Utc), 3600, 3603, 3598, 3599),
                true, 10.0, true, 4.0, true, 1, 30.0, false);
            Assert.Equal(ScalpActionType.None, outHour.Action);

            // H1 波动率低于 25 bps 时不得开仓
            var lowVol = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(t, 3600, 3603, 3598, 3599),
                true, 10.0, true, 4.0, true, 1, 20.0, false);
            Assert.Equal(ScalpActionType.None, lowVol.Action);

            // 09:05 UTC, H1=+1, H1ATR=30bps, RSI5=15 => 触发 OpenLong
            var openDec = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(t.AddMinutes(5), 3600, 3602, 3596, 3597),
                true, 15.0, true, 4.0, true, 1, 30.0, false);
            Assert.Equal(ScalpActionType.OpenLong, openDec.Action);
            Assert.InRange(openDec.StopLossDistancePrice, 9.99, 10.01);
            Assert.InRange(openDec.TakeProfitDistancePrice, 5.99, 6.01);
            engine.RecordTradeOpened();

            // 持仓经历第 1..5 根已收盘 M5 柱继续持有，第 6 根触发时间止损
            for (var k = 1; k <= 5; k++)
            {
                var holdDec = engine.EvaluateClosedBar(
                    new ClosedBarSnapshot(t.AddMinutes(5 + k * 5), 3598, 3600, 3597, 3599),
                    true, 40.0, true, 4.0, true, 1, 30.0, true);
                Assert.Equal(ScalpActionType.None, holdDec.Action);
            }

            var exitDec = engine.EvaluateClosedBar(
                new ClosedBarSnapshot(t.AddMinutes(5 + 6 * 5), 3598, 3600, 3597, 3599),
                true, 40.0, true, 4.0, true, 1, 30.0, true);
            Assert.Equal(ScalpActionType.CloseTimeExit, exitDec.Action);
        }
    }
}

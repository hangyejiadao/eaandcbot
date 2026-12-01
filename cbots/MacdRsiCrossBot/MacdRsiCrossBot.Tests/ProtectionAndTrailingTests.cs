using MacdRsiCrossBot.Core;
using Xunit;

namespace MacdRsiCrossBot.Tests
{
    public sealed class ProtectionAndTrailingTests
    {
        [Fact]
        public void SettingsValidation_DefaultConfigIsValid()
        {
            var settings = new MacdRsiCrossSettings();
            Assert.True(settings.Validate(out var error));
            Assert.Equal(string.Empty, error);
        }

        [Fact]
        public void SettingsValidation_RejectsLiveTradingWithoutStopLoss()
        {
            var settings = new MacdRsiCrossSettings
            {
                EnableTrading = true,
                UseAtrStopLoss = false
            };

            Assert.False(settings.Validate(out var error));
            Assert.Contains("止损", error);
        }

        [Fact]
        public void SettingsValidation_RejectsInvalidMacdOrTrailingParameters()
        {
            var badMacd = new MacdRsiCrossSettings { MacdFastPeriod = 26, MacdSlowPeriod = 12 };
            Assert.False(badMacd.Validate(out _));

            var badTrail = new MacdRsiCrossSettings
            {
                UseTrailingStop = true,
                TrailTrigger1 = 100,
                TrailLock1 = 100,
                TrailTrigger2 = 150,
                TrailLock2 = 50,
                TrailTrigger3 = 200,
                TrailLock3 = 60
            };
            Assert.False(badTrail.Validate(out _));
        }

        [Fact]
        public void CalculateAtrProtectionPips_ComputesExpectedDistances()
        {
            // XAUUSD 示例：ATR=10.0 美元，Spread=0.30，TickSize=0.01，PipSize=0.10
            var result = ProtectionAndTrailingCalculator.CalculateAtrProtectionPips(
                useAtrStopLoss: true,
                atrStopMultiplier: 1.5,
                useAtrTakeProfit: true,
                atrTakeProfitMultiplier: 3.0,
                atrValue: 10.0,
                spreadPrice: 0.30,
                tickSize: 0.01,
                pipSize: 0.10);

            Assert.True(result.IsValid);
            Assert.Equal(150.0, result.StopLossPips);
            Assert.Equal(300.0, result.TakeProfitPips);
        }

        [Fact]
        public void TieredTrailingStop_BuyXauUsd_AdvancesMonotonicallyAcrossTiers()
        {
            // XAUUSD：1 手 = 100 盎司，TickSize = 0.01，1 手每 tick 价值 = 1.0 USD
            // 开仓价 2600.00，上涨 $1.00 => 1 手浮盈 $100（命中第 1 档，锁利 $10 => 2600.10）
            var tier1 = ProtectionAndTrailingCalculator.EvaluateTieredTrailingStop(
                isBuy: true,
                entryPrice: 2600.00,
                currentStopLoss: 2585.00,
                bid: 2601.00,
                ask: 2601.20,
                tickSize: 0.01,
                tickValuePerOneLot: 1.0,
                digits: 2,
                trigger1: 100.0, lock1: 10.0,
                trigger2: 150.0, lock2: 50.0,
                trigger3: 200.0, lock3: 60.0);

            Assert.True(tier1.ShouldModify);
            Assert.Equal(1, tier1.ReachedTier);
            Assert.Equal(2600.10, tier1.TargetStopLossPrice);

            // 同档位已设置后不重复修改
            var repeat = ProtectionAndTrailingCalculator.EvaluateTieredTrailingStop(
                isBuy: true,
                entryPrice: 2600.00,
                currentStopLoss: 2600.10,
                bid: 2601.20,
                ask: 2601.40,
                tickSize: 0.01,
                tickValuePerOneLot: 1.0,
                digits: 2,
                trigger1: 100.0, lock1: 10.0,
                trigger2: 150.0, lock2: 50.0,
                trigger3: 200.0, lock3: 60.0);
            Assert.False(repeat.ShouldModify);

            // 上涨 $2.10 => 1 手浮盈 $210（命中第 3 档，锁利 $60 => 2600.60）
            var tier3 = ProtectionAndTrailingCalculator.EvaluateTieredTrailingStop(
                isBuy: true,
                entryPrice: 2600.00,
                currentStopLoss: 2600.10,
                bid: 2602.10,
                ask: 2602.30,
                tickSize: 0.01,
                tickValuePerOneLot: 1.0,
                digits: 2,
                trigger1: 100.0, lock1: 10.0,
                trigger2: 150.0, lock2: 50.0,
                trigger3: 200.0, lock3: 60.0);

            Assert.True(tier3.ShouldModify);
            Assert.Equal(3, tier3.ReachedTier);
            Assert.Equal(2600.60, tier3.TargetStopLossPrice);

            // 若当前止损已高于目标止损，绝不回退
            var noRetreat = ProtectionAndTrailingCalculator.EvaluateTieredTrailingStop(
                isBuy: true,
                entryPrice: 2600.00,
                currentStopLoss: 2600.80,
                bid: 2602.10,
                ask: 2602.30,
                tickSize: 0.01,
                tickValuePerOneLot: 1.0,
                digits: 2,
                trigger1: 100.0, lock1: 10.0,
                trigger2: 150.0, lock2: 50.0,
                trigger3: 200.0, lock3: 60.0);
            Assert.False(noRetreat.ShouldModify);
        }

        [Fact]
        public void TieredTrailingStop_SellXauUsd_MovesStopDownward()
        {
            // 空单开仓 2600.00，ask 跌到 2598.50 => 1 手浮盈 $150（命中第 2 档，锁利 $50 => 2599.50）
            var tier2 = ProtectionAndTrailingCalculator.EvaluateTieredTrailingStop(
                isBuy: false,
                entryPrice: 2600.00,
                currentStopLoss: 2615.00,
                bid: 2598.30,
                ask: 2598.50,
                tickSize: 0.01,
                tickValuePerOneLot: 1.0,
                digits: 2,
                trigger1: 100.0, lock1: 10.0,
                trigger2: 150.0, lock2: 50.0,
                trigger3: 200.0, lock3: 60.0);

            Assert.True(tier2.ShouldModify);
            Assert.Equal(2, tier2.ReachedTier);
            Assert.Equal(2599.50, tier2.TargetStopLossPrice);
        }
    }
}

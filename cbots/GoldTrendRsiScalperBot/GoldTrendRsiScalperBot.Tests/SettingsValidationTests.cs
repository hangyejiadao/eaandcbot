using GoldTrendRsiScalperBot.Core;
using Xunit;

namespace GoldTrendRsiScalperBot.Tests
{
    public sealed class SettingsValidationTests
    {
        [Fact]
        public void DefaultSettings_PassValidation()
        {
            var settings = new GoldTrendRsiScalperSettings();
            Assert.True(settings.Validate(out var err), err);
        }

        [Fact]
        public void InvalidRsiThresholds_FailValidation()
        {
            var s1 = new GoldTrendRsiScalperSettings { OversoldLevel = 55.0 };
            Assert.False(s1.Validate(out _));
            var s2 = new GoldTrendRsiScalperSettings { OverboughtLevel = 45.0 };
            Assert.False(s2.Validate(out _));
        }

        [Fact]
        public void InvalidH1EmaOrder_FailsValidation()
        {
            var s = new GoldTrendRsiScalperSettings { H1FastEmaPeriod = 50, H1SlowEmaPeriod = 20 };
            Assert.False(s.Validate(out _));
        }

        [Fact]
        public void RiskAboveLimit_FailsValidation()
        {
            var s = new GoldTrendRsiScalperSettings { RiskPerTradePercent = 3.0 };
            Assert.False(s.Validate(out _));
        }
    }
}

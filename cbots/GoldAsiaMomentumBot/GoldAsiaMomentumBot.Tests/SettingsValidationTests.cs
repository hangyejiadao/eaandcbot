using GoldAsiaMomentumBot.Core;
using Xunit;

namespace GoldAsiaMomentumBot.Tests
{
    public sealed class SettingsValidationTests
    {
        [Fact]
        public void DefaultSettings_AreValid()
        {
            var settings = new GoldAsiaMomentumSettings();
            var ok = settings.Validate(out var err);
            Assert.True(ok, err);
            Assert.Equal(string.Empty, err);
        }

        [Fact]
        public void EntryHourBeforeOrEqualAsiaEnd_FailsValidation()
        {
            var settings = new GoldAsiaMomentumSettings
            {
                AsiaEndHourUtc = 7,
                EntrySignalHourUtc = 7
            };
            Assert.False(settings.Validate(out _));
        }

        [Fact]
        public void EodBeforeOrEqualEntryHour_FailsValidation()
        {
            var settings = new GoldAsiaMomentumSettings
            {
                EntrySignalHourUtc = 16,
                EodExitHourUtc = 16
            };
            Assert.False(settings.Validate(out _));
        }

        [Fact]
        public void ExcessiveRiskPerTrade_FailsValidation()
        {
            var settings = new GoldAsiaMomentumSettings { RiskPerTradePercent = 6.0 };
            Assert.False(settings.Validate(out _));
        }

        [Fact]
        public void EmptyLabel_FailsValidation()
        {
            var settings = new GoldAsiaMomentumSettings { Label = "   " };
            Assert.False(settings.Validate(out _));
        }
    }
}

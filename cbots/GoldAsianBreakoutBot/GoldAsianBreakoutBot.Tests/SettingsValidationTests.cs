using GoldAsianBreakoutBot.Core;
using Xunit;

namespace GoldAsianBreakoutBot.Tests
{
    public sealed class SettingsValidationTests
    {
        [Fact]
        public void DefaultSettings_PassValidation()
        {
            var settings = new GoldAsianBreakoutSettings();
            var ok = settings.Validate(out var error);
            Assert.True(ok, error);
            Assert.Equal(string.Empty, error);
        }

        [Fact]
        public void EntryOverlapWithBox_FailsValidation()
        {
            var settings = new GoldAsianBreakoutSettings
            {
                BoxEndHourUtc = 6,
                EntryStartHourUtc = 6
            };
            Assert.False(settings.Validate(out _));
        }

        [Fact]
        public void EodBeforeOrEqualEntryEnd_FailsWhenEnabled()
        {
            var settings = new GoldAsianBreakoutSettings
            {
                EntryEndHourUtc = 16,
                EodCloseHourUtc = 16,
                EnableEodClose = true
            };
            Assert.False(settings.Validate(out _));
        }

        [Fact]
        public void RiskAboveTwoPercent_FailsValidation()
        {
            var settings = new GoldAsianBreakoutSettings { RiskPerTradePercent = 2.5 };
            Assert.False(settings.Validate(out _));
        }

        [Fact]
        public void EmptyLabel_FailsValidation()
        {
            var settings = new GoldAsianBreakoutSettings { Label = "   " };
            Assert.False(settings.Validate(out _));
        }
    }
}

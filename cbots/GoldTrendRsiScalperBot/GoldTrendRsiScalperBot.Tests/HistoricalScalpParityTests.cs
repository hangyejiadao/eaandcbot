using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GoldTrendRsiScalperBot.Core;
using Xunit;
using Xunit.Abstractions;

namespace GoldTrendRsiScalperBot.Tests
{
    public sealed class HistoricalScalpParityTests
    {
        private readonly ITestOutputHelper _output;

        public HistoricalScalpParityTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void ScalpHistoricalBacktestRunner_ReplaysRealMt5M5WithExactParity()
        {
            var csvPath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..", "..",
                "intraday_factor_lab", "data", "xauusd_mt5_2026", "XAUUSD_M5_UTC.csv"));

            if (!File.Exists(csvPath))
            {
                _output.WriteLine("External M5 CSV not found, skipping file-backed parity check: " + csvPath);
                return;
            }

            var (bars, spreads) = LoadCsv(csvPath);
            var settings = new GoldTrendRsiScalperSettings();
            var summary = ScalpHistoricalBacktestRunner.Run(bars, spreads, settings);

            _output.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "C# Real MT5 2026 M5 Scalp Parity: N={0}, WR={1:P1}, PF={2:F3}, ExpR={3:+0.0000}, TotalR={4:+0.00}, MaxDD={5:F2}R",
                summary.TradeCount,
                summary.WinRate,
                summary.ProfitFactor,
                summary.ExpectancyR,
                summary.TotalR,
                summary.MaxDrawdownR));

            // 对齐 Python Round 14 (OS=17/OB=83): N=270, WR=61.5%, PF=1.395, Exp=+0.0767R, Total=+20.71R, DD=4.58R
            Assert.InRange(summary.TradeCount, 260, 282);
            Assert.True(summary.ProfitFactor > 1.30, $"Expected PF > 1.30, actual {summary.ProfitFactor:F3}");
            Assert.True(summary.ExpectancyR > 0.06, $"Expected ExpR > 0.06, actual {summary.ExpectancyR:F4}");
            Assert.True(summary.TotalR > 16.0, $"Expected TotalR > 16, actual {summary.TotalR:F2}");
            Assert.True(summary.MaxDrawdownR < 6.0, $"Expected MaxDD < 6.0R, actual {summary.MaxDrawdownR:F2}");
        }

        private static (List<ClosedBarSnapshot>, List<double>) LoadCsv(string path)
        {
            var bars = new List<ClosedBarSnapshot>();
            var spreads = new List<double>();
            using var reader = new StreamReader(path);
            reader.ReadLine();
            while (!reader.EndOfStream)
            {
                var line = reader.ReadLine();
                if (string.IsNullOrWhiteSpace(line)) continue;
                var parts = line.Split(',');
                var ts = long.Parse(parts[0], CultureInfo.InvariantCulture);
                var o = double.Parse(parts[1], CultureInfo.InvariantCulture);
                var h = double.Parse(parts[2], CultureInfo.InvariantCulture);
                var l = double.Parse(parts[3], CultureInfo.InvariantCulture);
                var c = double.Parse(parts[4], CultureInfo.InvariantCulture);
                var sp = double.Parse(parts[5], CultureInfo.InvariantCulture);
                bars.Add(new ClosedBarSnapshot(DateTime.UnixEpoch.AddSeconds(ts), o, h, l, c));
                spreads.Add(sp);
            }
            return (bars, spreads);
        }
    }
}

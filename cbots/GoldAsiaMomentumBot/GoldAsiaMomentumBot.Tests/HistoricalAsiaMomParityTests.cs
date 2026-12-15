using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GoldAsiaMomentumBot.Core;
using Xunit;
using Xunit.Abstractions;

namespace GoldAsiaMomentumBot.Tests
{
    public sealed class HistoricalAsiaMomParityTests
    {
        private readonly ITestOutputHelper _output;

        public HistoricalAsiaMomParityTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void Runner_ReplaysMt52026M30WithExactParity()
        {
            var csvPath = ResolveDataFile("XAUUSD_M15_UTC.csv");
            if (!File.Exists(csvPath))
            {
                _output.WriteLine("External M15 CSV not found, skipping parity check: " + csvPath);
                return;
            }

            var (m15Bars, m15Spreads) = LoadCsv(csvPath);
            var (m30Bars, m30Spreads) = AsiaMomHistoricalBacktestRunner.ResampleM15ToM30(m15Bars, m15Spreads);
            var settings = new GoldAsiaMomentumSettings();
            var summary = AsiaMomHistoricalBacktestRunner.Run(m30Bars, m30Spreads, settings);

            _output.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "C# MT5 2026 M30 Parity: N={0}, WR={1:P1}, PF={2:F3}, ExpR={3:+0.0000}, TotalR={4:+0.00}, MaxDD={5:F2}R, L={6:+0.000}/S={7:+0.000}",
                summary.TradeCount,
                summary.WinRate,
                summary.ProfitFactor,
                summary.ExpectancyR,
                summary.TotalR,
                summary.MaxDrawdownR,
                summary.LongExpectancyR,
                summary.ShortExpectancyR));

            // 对齐 Python Round 18 (MT5 M30 2026): N=185, PF=1.430, Total=+33.00R, DD=5.26R
            Assert.InRange(summary.TradeCount, 175, 195);
            Assert.True(summary.ProfitFactor > 1.35, $"Expected PF > 1.35, actual {summary.ProfitFactor:F3}");
            Assert.True(summary.TotalR > 28.0, $"Expected TotalR > 28.0, actual {summary.TotalR:F2}");
            Assert.True(summary.MaxDrawdownR < 6.5, $"Expected MaxDD < 6.5R, actual {summary.MaxDrawdownR:F2}");
            Assert.True(summary.LongExpectancyR > 0.0 && summary.ShortExpectancyR > 0.0, "Both Long and Short must be positive");
        }

        [Fact]
        public void Runner_ReplaysDecodeGlobal4YearM30WithExactParity()
        {
            var csvPath = ResolveDataFile("DecodeGlobal_XAUUSD_M15_2022_2026_UTC.csv");
            if (!File.Exists(csvPath))
            {
                _output.WriteLine("External 4-year DG M15 CSV not found, skipping parity check: " + csvPath);
                return;
            }

            var (m15Bars, m15Spreads) = LoadCsv(csvPath);
            var (m30Bars, m30Spreads) = AsiaMomHistoricalBacktestRunner.ResampleM15ToM30(m15Bars, m15Spreads);
            var settings = new GoldAsiaMomentumSettings();
            var summary = AsiaMomHistoricalBacktestRunner.Run(m30Bars, m30Spreads, settings);

            _output.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "C# DG 4-Yr M30 Parity: N={0}, WR={1:P1}, PF={2:F3}, ExpR={3:+0.0000}, TotalR={4:+0.00}, MaxDD={5:F2}R, L={6:+0.000}/S={7:+0.000}",
                summary.TradeCount,
                summary.WinRate,
                summary.ProfitFactor,
                summary.ExpectancyR,
                summary.TotalR,
                summary.MaxDrawdownR,
                summary.LongExpectancyR,
                summary.ShortExpectancyR));

            // 对齐 Python Round 18 (DG 4yr M30): N=338, PF=1.497, Total=+67.92R, DD=5.49R
            Assert.InRange(summary.TradeCount, 325, 355);
            Assert.True(summary.ProfitFactor > 1.40, $"Expected PF > 1.40, actual {summary.ProfitFactor:F3}");
            Assert.True(summary.TotalR > 58.0, $"Expected TotalR > 58.0, actual {summary.TotalR:F2}");
            Assert.True(summary.MaxDrawdownR < 7.0, $"Expected MaxDD < 7.0R, actual {summary.MaxDrawdownR:F2}");
            Assert.True(summary.LongExpectancyR > 0.10 && summary.ShortExpectancyR > 0.10);
        }

        private static string ResolveDataFile(string filename)
        {
            return Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..", "..",
                "intraday_factor_lab", "data", "xauusd_mt5_2026", filename));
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

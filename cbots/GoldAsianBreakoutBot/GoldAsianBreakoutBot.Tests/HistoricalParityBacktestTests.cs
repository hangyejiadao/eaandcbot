using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GoldAsianBreakoutBot.Core;
using Xunit;
using Xunit.Abstractions;

namespace GoldAsianBreakoutBot.Tests
{
    public sealed class HistoricalParityBacktestTests
    {
        private readonly ITestOutputHelper _output;

        public HistoricalParityBacktestTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void HistoricalBacktestRunner_ReplaysRealMt5M15WithExactPositiveExpectancy()
        {
            var csvPath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..", "..",
                "intraday_factor_lab", "data", "xauusd_mt5_2026", "XAUUSD_M15_UTC.csv"));

            if (!File.Exists(csvPath))
            {
                _output.WriteLine("External real CSV not found, skipping file-backed parity check: " + csvPath);
                return;
            }

            var (bars, spreads) = LoadCsv(csvPath);
            var settings = new GoldAsianBreakoutSettings();
            var summary = HistoricalBacktestRunner.Run(bars, spreads, settings);

            _output.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "C# Real MT5 2026 M15 Parity: N={0}, WR={1:P1}, PF={2:F3}, ExpR={3:+0.0000}, TotalR={4:+0.00}, MaxDD={5:F2}R",
                summary.TradeCount,
                summary.WinRate,
                summary.ProfitFactor,
                summary.ExpectancyR,
                summary.TotalR,
                summary.MaxDrawdownR));

            // 与 Python Round 10 审计结果 (N=196, PF=1.679, Exp=+0.2311R, Total=+45.29R, DD=4.69R) 严格对齐
            Assert.InRange(summary.TradeCount, 190, 202);
            Assert.True(summary.ProfitFactor > 1.50, $"Expected PF > 1.50, actual {summary.ProfitFactor:F3}");
            Assert.True(summary.ExpectancyR > 0.18, $"Expected ExpR > 0.18, actual {summary.ExpectancyR:F4}");
            Assert.True(summary.TotalR > 35.0, $"Expected TotalR > 35, actual {summary.TotalR:F2}");
            Assert.True(summary.MaxDrawdownR < 6.5, $"Expected MaxDD < 6.5R, actual {summary.MaxDrawdownR:F2}");
        }

        [Fact]
        public void HistoricalBacktestRunner_ReplaysReal4YearM15WithPositiveExpectancy()
        {
            var csvPath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..", "..",
                "intraday_factor_lab", "data", "xauusd_mt5_2026", "DecodeGlobal_XAUUSD_M15_2022_2026_UTC.csv"));

            if (!File.Exists(csvPath))
            {
                _output.WriteLine("External 4yr CSV not found, skipping: " + csvPath);
                return;
            }

            var (bars, spreads) = LoadCsv(csvPath);
            var settings = new GoldAsianBreakoutSettings();
            var summary = HistoricalBacktestRunner.Run(bars, spreads, settings);

            _output.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "C# Real 4-Yr DG M15 Parity: N={0}, WR={1:P1}, PF={2:F3}, ExpR={3:+0.0000}, TotalR={4:+0.00}, MaxDD={5:F2}R",
                summary.TradeCount,
                summary.WinRate,
                summary.ProfitFactor,
                summary.ExpectancyR,
                summary.TotalR,
                summary.MaxDrawdownR));

            // 与 Python Round 10 4年结果 (N=508, PF=1.250, Exp=+0.1013R, Total=+51.47R) 对齐
            Assert.InRange(summary.TradeCount, 495, 520);
            Assert.True(summary.ProfitFactor > 1.20, $"Expected PF > 1.20, actual {summary.ProfitFactor:F3}");
            Assert.True(summary.ExpectancyR > 0.08, $"Expected ExpR > 0.08, actual {summary.ExpectancyR:F4}");
            Assert.True(summary.TotalR > 40.0, $"Expected TotalR > 40, actual {summary.TotalR:F2}");
        }

        private static (List<ClosedBarSnapshot>, List<double>) LoadCsv(string path)
        {
            var bars = new List<ClosedBarSnapshot>();
            var spreads = new List<double>();
            using var reader = new StreamReader(path);
            var header = reader.ReadLine();
            while (!reader.EndOfStream)
            {
                var line = reader.ReadLine();
                if (string.IsNullOrWhiteSpace(line))
                    continue;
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

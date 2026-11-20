using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace InsideBarMachineLearning.DataPrep
{
    /// <summary>将 HistData EURUSD M1 Bid 数据聚合为 UTC H1 回测 CSV。</summary>
    internal static class Program
    {
        /// <summary>验证参数、读取年度文件、聚合 H1 并写出标准 CSV。</summary>
        /// <param name="args">依次为原始数据目录、输出 CSV 和固定点差 pip。</param>
        /// <returns>成功时返回 0，输入或转换失败时返回非 0。</returns>
        private static int Main(string[] args)
        {
            if (args.Length != 3)
            {
                Console.Error.WriteLine("Usage: InsideBarMachineLearning.DataPrep <raw-directory> <output.csv> <spread-pips>");
                return 2;
            }

            try
            {
                var rawDirectory = Path.GetFullPath(args[0]);
                var outputPath = Path.GetFullPath(args[1]);
                var spreadPips = double.Parse(args[2], CultureInfo.InvariantCulture);
                if (spreadPips < 0 || double.IsNaN(spreadPips) || double.IsInfinity(spreadPips))
                    throw new ArgumentOutOfRangeException(nameof(spreadPips));

                var files = Directory.GetFiles(rawDirectory, "DAT_ASCII_EURUSD_M1_*.csv", SearchOption.AllDirectories)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (files.Length == 0)
                    throw new FileNotFoundException("No HistData EURUSD M1 CSV files were found.");

                var hours = new SortedDictionary<DateTime, HourAccumulator>();
                var inputRows = 0L;
                foreach (var file in files)
                    inputRows += ReadFile(file, hours);

                WriteOutput(outputPath, hours, spreadPips);
                Console.WriteLine("Data preparation completed. Files={0}, M1Rows={1}, H1Bars={2}", files.Length, inputRows, hours.Count);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        /// <summary>读取一个 HistData 分号分隔 M1 文件并合并到 UTC 小时桶。</summary>
        /// <param name="path">HistData CSV 文件路径。</param>
        /// <param name="hours">按 UTC 小时索引的聚合容器。</param>
        /// <returns>成功读取的 M1 行数。</returns>
        private static long ReadFile(string path, IDictionary<DateTime, HourAccumulator> hours)
        {
            var rows = 0L;
            var lineNumber = 0;
            foreach (var line in File.ReadLines(path))
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var fields = line.Split(';');
                if (fields.Length < 5)
                    throw new InvalidDataException($"Invalid field count at {path}:{lineNumber}");

                var estTime = DateTime.ParseExact(
                    fields[0],
                    "yyyyMMdd HHmmss",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None);
                var utcTime = DateTime.SpecifyKind(estTime.AddHours(5), DateTimeKind.Utc);
                var hourUtc = new DateTime(utcTime.Year, utcTime.Month, utcTime.Day, utcTime.Hour, 0, 0, DateTimeKind.Utc);
                var open = ParsePrice(fields[1], path, lineNumber);
                var high = ParsePrice(fields[2], path, lineNumber);
                var low = ParsePrice(fields[3], path, lineNumber);
                var close = ParsePrice(fields[4], path, lineNumber);

                if (!hours.TryGetValue(hourUtc, out var accumulator))
                {
                    hours.Add(hourUtc, new HourAccumulator(open, high, low, close));
                }
                else
                {
                    accumulator.Add(high, low, close);
                }

                rows++;
            }

            return rows;
        }

        /// <summary>解析并验证一个有限正数价格。</summary>
        /// <param name="value">输入价格文本。</param>
        /// <param name="path">错误报告使用的文件路径。</param>
        /// <param name="lineNumber">错误报告使用的行号。</param>
        /// <returns>解析后的价格。</returns>
        private static double ParsePrice(string value, string path, int lineNumber)
        {
            var price = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (price <= 0 || double.IsNaN(price) || double.IsInfinity(price))
                throw new InvalidDataException($"Invalid price at {path}:{lineNumber}");

            return price;
        }

        /// <summary>把聚合后的 H1 Bars 写成回测工具需要的标准 CSV。</summary>
        /// <param name="path">输出 CSV 路径。</param>
        /// <param name="hours">按 UTC 时间排序的小时桶。</param>
        /// <param name="spreadPips">每根 K 线使用的固定保守点差。</param>
        private static void WriteOutput(string path, IEnumerable<KeyValuePair<DateTime, HourAccumulator>> hours, double spreadPips)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            using var writer = new StreamWriter(path, false);
            writer.WriteLine("TimeUtc,Open,High,Low,Close,SpreadPips");
            foreach (var entry in hours)
            {
                writer.WriteLine(string.Join(
                    ",",
                    entry.Key.ToString("O", CultureInfo.InvariantCulture),
                    entry.Value.Open.ToString("R", CultureInfo.InvariantCulture),
                    entry.Value.High.ToString("R", CultureInfo.InvariantCulture),
                    entry.Value.Low.ToString("R", CultureInfo.InvariantCulture),
                    entry.Value.Close.ToString("R", CultureInfo.InvariantCulture),
                    spreadPips.ToString("R", CultureInfo.InvariantCulture)));
            }
        }

        /// <summary>保存一个 UTC 小时内按时间顺序聚合的 OHLC。</summary>
        private sealed class HourAccumulator
        {
            /// <summary>用该小时第一根 M1 Bar 初始化聚合器。</summary>
            /// <param name="open">小时开盘价。</param>
            /// <param name="high">初始最高价。</param>
            /// <param name="low">初始最低价。</param>
            /// <param name="close">初始收盘价。</param>
            public HourAccumulator(double open, double high, double low, double close)
            {
                Open = open;
                High = high;
                Low = low;
                Close = close;
            }

            /// <summary>小时开盘价。</summary>
            public double Open { get; }

            /// <summary>小时最高价。</summary>
            public double High { get; private set; }

            /// <summary>小时最低价。</summary>
            public double Low { get; private set; }

            /// <summary>小时收盘价。</summary>
            public double Close { get; private set; }

            /// <summary>按时间顺序加入后续 M1 Bar。</summary>
            /// <param name="high">M1 最高价。</param>
            /// <param name="low">M1 最低价。</param>
            /// <param name="close">M1 收盘价。</param>
            public void Add(double high, double low, double close)
            {
                High = Math.Max(High, high);
                Low = Math.Min(Low, low);
                Close = close;
            }
        }
    }
}

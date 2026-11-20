using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BreakoutOnnxBot;

namespace ParityCheck
{
    /// <summary>
    /// 双端一致性验证（设计文档 §9 训练端/C# 端黄金样本门禁的 C# 半边）：
    /// 用训练管线导出的 ohlc.csv 重放已收盘K线，把 BreakoutEngine 的事件与
    /// 22 维特征逐值比对 dataset.csv（Python 训练端输出）。
    /// 用法：ParityCheck <ohlc.csv> <dataset.csv>
    /// </summary>
    public static class Program
    {
        /// <summary>程序入口：加载数据、重放引擎、逐特征比对并打印结果。</summary>
        /// <param name="args">[0]=ohlc.csv 路径；[1]=dataset.csv 路径。</param>
        /// <returns>全部一致返回 0，存在不一致返回 1。</returns>
        public static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("用法：ParityCheck <ohlc.csv> <dataset.csv>");
                return 2;
            }

            // 1. 读取训练管线导出的 OHLC（TimeUtc,Open,High,Low,Close,...）
            var ohlc = new List<BarRow>();
            foreach (var line in File.ReadAllLines(args[0]).Skip(1))
            {
                var p = line.Split(',');
                ohlc.Add(new BarRow
                {
                    Time = DateTime.Parse(p[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal),
                    Open = double.Parse(p[1], CultureInfo.InvariantCulture),
                    High = double.Parse(p[2], CultureInfo.InvariantCulture),
                    Low = double.Parse(p[3], CultureInfo.InvariantCulture),
                    Close = double.Parse(p[4], CultureInfo.InvariantCulture),
                });
            }

            // 2. 读取 dataset.csv：前 22 列为特征，event_time 列按表头定位
            var header = File.ReadAllLines(args[1]).First().Split(',');
            int timeCol = Array.FindIndex(header, h => h == "event_time");
            var expected = new Dictionary<DateTime, string[]>();
            foreach (var line in File.ReadAllLines(args[1]).Skip(1))
            {
                var p = line.Split(',');
                var t = DateTime.Parse(p[timeCol], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
                expected[t] = p;
            }

            // 3. 重放引擎（默认参数 = 契约），比对每个事件行的特征
            var engine = new BreakoutEngine();
            int checkedEvents = 0;
            int mismatchCount = 0;
            double maxDiff = 0.0;
            var featureNames = FeatureContract.Names;

            for (int i = 0; i < ohlc.Count; i++)
            {
                var b = ohlc[i];
                engine.FeedBar(b.Time, b.Open, b.High, b.Low, b.Close);
                if (!expected.TryGetValue(b.Time, out var expRow))
                {
                    continue;
                }

                var evt = engine.EvaluateLastBar();
                if (evt == null)
                {
                    // 诊断：从 ohlc 列表直接算通道与穿透幅度，定位与训练端的分歧
                    if (mismatchCount < 5)
                    {
                        double priorHigh = double.NegativeInfinity;
                        double priorLow = double.PositiveInfinity;
                        for (int k = i - 20; k <= i - 1; k++)
                        {
                            if (ohlc[k].High > priorHigh) priorHigh = ohlc[k].High;
                            if (ohlc[k].Low < priorLow) priorLow = ohlc[k].Low;
                        }

                        double bodyH = Math.Max(b.Open, b.Close);
                        double bodyL = Math.Min(b.Open, b.Close);
                        Console.WriteLine(
                            "事件缺失：" + b.Time
                            + " priorH=" + priorHigh.ToString("G12", CultureInfo.InvariantCulture)
                            + " priorL=" + priorLow.ToString("G12", CultureInfo.InvariantCulture)
                            + " bodyH=" + bodyH.ToString("G12", CultureInfo.InvariantCulture)
                            + " bodyL=" + bodyL.ToString("G12", CultureInfo.InvariantCulture)
                            + " atr=" + engine.Atr14.ToString("G12", CultureInfo.InvariantCulture)
                            + " marginUp=" + ((bodyH - priorHigh) / (engine.Atr14 + 1e-9)).ToString("G12", CultureInfo.InvariantCulture)
                            + " marginDn=" + ((priorLow - bodyL) / (engine.Atr14 + 1e-9)).ToString("G12", CultureInfo.InvariantCulture));
                    }

                    mismatchCount++;
                    continue;
                }

                var features = engine.ComputeFeatures(evt);
                checkedEvents++;
                for (int j = 0; j < FeatureContract.Count; j++)
                {
                    double exp = double.Parse(expRow[j], CultureInfo.InvariantCulture);
                    double diff = Math.Abs(features[j] - exp);
                    if (diff > maxDiff)
                    {
                        maxDiff = diff;
                    }

                    if (diff > 1e-6)
                    {
                        mismatchCount++;
                        if (mismatchCount <= 20)
                        {
                            Console.WriteLine(
                                "不一致 t=" + b.Time + " [" + featureNames[j] + "]"
                                + " got=" + features[j].ToString("G17", CultureInfo.InvariantCulture)
                                + " exp=" + exp.ToString("G17", CultureInfo.InvariantCulture));
                        }
                    }
                }
            }

            Console.WriteLine("事件数=" + ohlc.Count
                + " 比对事件=" + checkedEvents
                + " 不一致特征数=" + mismatchCount
                + " 最大误差=" + maxDiff.ToString("E3"));
            return (checkedEvents > 0 && mismatchCount == 0) ? 0 : 1;
        }

        /// <summary>OHLC 行（重放用）。</summary>
        private sealed class BarRow
        {
            public DateTime Time;
            public double Open;
            public double High;
            public double Low;
            public double Close;
        }
    }
}

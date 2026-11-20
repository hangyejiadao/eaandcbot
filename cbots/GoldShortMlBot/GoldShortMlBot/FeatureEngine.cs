using System;
using System.Collections.Generic;
using System.Linq;

namespace GoldShortMlBot
{
    /// <summary>单根已收盘 M5 行情；训练端与 cBot 端均只允许使用这些时点可见的数据。</summary>
    public sealed class MarketBar
    {
        /// <summary>UTC 开盘时间。</summary>
        public DateTime Time { get; set; }
        /// <summary>开盘价。</summary>
        public double Open { get; set; }
        /// <summary>最高价。</summary>
        public double High { get; set; }
        /// <summary>最低价。</summary>
        public double Low { get; set; }
        /// <summary>收盘价。</summary>
        public double Close { get; set; }
        /// <summary>tick volume；用于量比、OBV 与近似 VWAP。</summary>
        public double Volume { get; set; }
    }

    /// <summary>特征快照：包含冻结特征、交易过滤所需指标和最近结构位。</summary>
    public sealed class FeatureSnapshot
    {
        /// <summary>已收盘 M5 K 线时间。</summary>
        public DateTime Time { get; set; }
        /// <summary>按 FeatureContract.Names 排列的原始特征。</summary>
        public double[] Values { get; set; }
        /// <summary>ATR14（报价价格单位）。</summary>
        public double Atr { get; set; }
        /// <summary>RSI14。</summary>
        public double Rsi { get; set; }
        /// <summary>当前 tick volume / 过去 20 根均量。</summary>
        public double VolumeRatio { get; set; }
        /// <summary>15 分钟趋势方向：1 多、-1 空、0 中性。</summary>
        public int Trend15 { get; set; }
        /// <summary>任一看涨价格行为候选成立。</summary>
        public bool BullishPattern { get; set; }
        /// <summary>任一看跌价格行为候选成立。</summary>
        public bool BearishPattern { get; set; }
        /// <summary>当前收盘到过去 20 根最高价的距离（ATR 倍数）。</summary>
        public double RoomUpAtr { get; set; }
        /// <summary>当前收盘到过去 20 根最低价的距离（ATR 倍数）。</summary>
        public double RoomDownAtr { get; set; }
    }

    /// <summary>
    /// 黄金 M5/M15 特征引擎。公式刻意使用基础运算，方便与 Python 管线逐项复刻，
    /// 避免 cTrader 指标初始化口径差异造成训练/推理漂移。
    /// </summary>
    public sealed class FeatureEngine
    {
        /// <summary>保留足够历史以覆盖 M15 EMA200，同时限制长期实例的内存占用。</summary>
        private const int MaxBars = 6000;
        private readonly List<MarketBar> _bars = new List<MarketBar>();

        /// <summary>当前已喂入的 M5 K 线数量。</summary>
        public int Count { get { return _bars.Count; } }

        /// <summary>
        /// 加入一根已收盘 M5 K 线；重复或逆序时间会被拒绝，防止回测重放产生重复信号。
        /// </summary>
        /// <param name="bar">已收盘 M5 行情。</param>
        /// <returns>成功加入返回 true；时间非递增或数值非法返回 false。</returns>
        public bool Feed(MarketBar bar)
        {
            if (bar == null || !IsFinite(bar.Open) || !IsFinite(bar.High) || !IsFinite(bar.Low)
                || !IsFinite(bar.Close) || !IsFinite(bar.Volume) || bar.High < bar.Low
                || bar.Open <= 0 || bar.Close <= 0 || bar.Volume < 0)
            {
                return false;
            }

            if (_bars.Count > 0 && bar.Time <= _bars[_bars.Count - 1].Time)
            {
                return false;
            }

            _bars.Add(bar);
            if (_bars.Count > MaxBars)
            {
                _bars.RemoveAt(0);
            }

            return true;
        }

        /// <summary>
        /// 为最新已收盘 M5 K 线生成冻结的 28 项特征；历史不足时保守返回 false。
        /// </summary>
        /// <param name="snapshot">成功时返回特征和规则过滤辅助值。</param>
        /// <returns>全部窗口已预热且数值有限时返回 true。</returns>
        public bool TryGetLatest(out FeatureSnapshot snapshot)
        {
            snapshot = null;
            int n = _bars.Count;
            if (n < 650)
            {
                return false; // M15 EMA200 至少需要约 600 根 M5，额外留出指标预热空间
            }

            var close = _bars.Select(b => b.Close).ToArray();
            var high = _bars.Select(b => b.High).ToArray();
            var low = _bars.Select(b => b.Low).ToArray();
            var open = _bars.Select(b => b.Open).ToArray();
            var volume = _bars.Select(b => b.Volume).ToArray();
            int i = n - 1;
            double atr = WilderAtr(high, low, close, 14, i);
            if (!IsFinite(atr) || atr <= 0)
            {
                return false;
            }

            double range = Math.Max(high[i] - low[i], 1e-12);
            double body = Math.Abs(close[i] - open[i]);
            double upper = high[i] - Math.Max(open[i], close[i]);
            double lower = Math.Min(open[i], close[i]) - low[i];
            double ema20 = Ema(close, 20, i);
            double rsi = WilderRsi(close, 14, i);
            double ema12 = Ema(close, 12, i);
            double ema26 = Ema(close, 26, i);
            double[] macdSeries = BuildMacd(close, 12, 26, i);
            double macd = ema12 - ema26;
            double macdSignal = Ema(macdSeries, 9, macdSeries.Length - 1);
            double mean20 = Mean(close, i - 19, i);
            double std20 = StdPopulation(close, i - 19, i);
            double highest20 = Max(high, i - 20, i - 1);
            double lowest20 = Min(low, i - 20, i - 1);
            double volumeMean20 = Mean(volume, i - 19, i);
            double volumeRatio = SafeDiv(volume[i], volumeMean20);
            double atr5 = WilderAtr(high, low, close, 14, i - 5);
            double obvSlope = ObvSlope(close, volume, i, 5);
            double vwap = RollingVwap(high, low, close, volume, i, 20);

            bool bullPin = close[i] > open[i] && lower >= body * 2.0 && upper <= Math.Max(body, 1e-12);
            bool bearPin = close[i] < open[i] && upper >= body * 2.0 && lower <= Math.Max(body, 1e-12);
            bool bullEngulf = close[i] > open[i] && close[i - 1] < open[i - 1]
                && open[i] <= close[i - 1] && close[i] >= open[i - 1];
            bool bearEngulf = close[i] < open[i] && close[i - 1] > open[i - 1]
                && open[i] >= close[i - 1] && close[i] <= open[i - 1];
            bool inside = high[i] < high[i - 1] && low[i] > low[i - 1];

            var m15 = AggregateM15(_bars);
            if (m15.Count < 205)
            {
                return false;
            }

            double[] m15Close = m15.Select(b => b.Close).ToArray();
            int j = m15Close.Length - 1;
            double m15Ema20 = Ema(m15Close, 20, j);
            double m15Ema50 = Ema(m15Close, 50, j);
            double m15Ema200 = Ema(m15Close, 200, j);
            int trend15 = m15Ema20 > m15Ema50 && m15Close[j] > m15Ema200 ? 1
                : m15Ema20 < m15Ema50 && m15Close[j] < m15Ema200 ? -1 : 0;

            double[] values =
            {
                SafeDiv(body, range),
                SafeDiv(upper, range),
                SafeDiv(lower, range),
                SafeDiv(close[i], close[i - 1]) - 1.0,
                SafeDiv(close[i], close[i - 3]) - 1.0,
                SafeDiv(highest20 - close[i], atr),
                SafeDiv(close[i] - lowest20, atr),
                SafeDiv(close[i] - ema20, atr),
                rsi,
                SafeDiv(macd, atr),
                SafeDiv(macdSignal, atr),
                SafeDiv(macd - macdSignal, atr),
                SafeDiv(atr, close[i]),
                SafeDiv(atr, atr5) - 1.0,
                SafeDiv(close[i] - (mean20 - 2.0 * std20), 4.0 * std20),
                SafeDiv(4.0 * std20, mean20),
                volumeRatio,
                SafeDiv(volume[i], volume[i - 5]) - 1.0,
                SafeDiv(obvSlope, volumeMean20),
                SafeDiv(close[i] - vwap, atr),
                bullPin ? 1.0 : 0.0,
                bearPin ? 1.0 : 0.0,
                bullEngulf ? 1.0 : 0.0,
                bearEngulf ? 1.0 : 0.0,
                inside ? 1.0 : 0.0,
                SafeDiv(m15Ema20 - m15Ema50, atr),
                SafeDiv(m15Close[j] - m15Ema200, atr),
                trend15,
            };

            if (values.Any(v => !IsFinite(v)))
            {
                return false;
            }

            snapshot = new FeatureSnapshot
            {
                Time = _bars[i].Time,
                Values = values,
                Atr = atr,
                Rsi = rsi,
                VolumeRatio = volumeRatio,
                Trend15 = trend15,
                BullishPattern = bullPin || bullEngulf || (inside && close[i] > open[i]) || Math.Abs(close[i] - ema20) <= 0.20 * atr,
                BearishPattern = bearPin || bearEngulf || (inside && close[i] < open[i]) || Math.Abs(close[i] - ema20) <= 0.20 * atr,
                RoomUpAtr = SafeDiv(highest20 - close[i], atr),
                RoomDownAtr = SafeDiv(close[i] - lowest20, atr),
            };
            return true;
        }

        /// <summary>判断数值可用于模型输入。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>非 NaN 且非无穷返回 true。</returns>
        public static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>安全除法；分母过小时返回 0，避免无量或零波幅污染模型。</summary>
        /// <param name="a">分子。</param>
        /// <param name="b">分母。</param>
        /// <returns>商或保守值 0。</returns>
        private static double SafeDiv(double a, double b)
        {
            return Math.Abs(b) < 1e-12 ? 0.0 : a / b;
        }

        /// <summary>按标准递推公式计算 EMA，首个样本作为种子以匹配训练端 adjust=False 口径。</summary>
        /// <param name="values">输入序列。</param>
        /// <param name="period">EMA 周期。</param>
        /// <param name="end">包含的末端索引。</param>
        /// <returns>末端 EMA。</returns>
        private static double Ema(double[] values, int period, int end)
        {
            double alpha = 2.0 / (period + 1.0);
            double ema = values[0];
            for (int k = 1; k <= end; k++)
            {
                ema = alpha * values[k] + (1.0 - alpha) * ema;
            }
            return ema;
        }

        /// <summary>构造截至末端的 MACD 主线序列，供信号线 EMA 使用。</summary>
        /// <param name="values">收盘价。</param>
        /// <param name="fast">快 EMA 周期。</param>
        /// <param name="slow">慢 EMA 周期。</param>
        /// <param name="end">末端索引。</param>
        /// <returns>MACD 主线数组。</returns>
        private static double[] BuildMacd(double[] values, int fast, int slow, int end)
        {
            var result = new double[end + 1];
            double fastValue = values[0];
            double slowValue = values[0];
            double af = 2.0 / (fast + 1.0);
            double ass = 2.0 / (slow + 1.0);
            for (int k = 1; k <= end; k++)
            {
                fastValue = af * values[k] + (1.0 - af) * fastValue;
                slowValue = ass * values[k] + (1.0 - ass) * slowValue;
                result[k] = fastValue - slowValue;
            }
            return result;
        }

        /// <summary>计算 Wilder ATR；使用首个 TR 作为递推种子以保证双端确定性。</summary>
        /// <param name="high">最高价序列。</param>
        /// <param name="low">最低价序列。</param>
        /// <param name="close">收盘价序列。</param>
        /// <param name="period">平滑周期。</param>
        /// <param name="end">末端索引。</param>
        /// <returns>末端 ATR。</returns>
        private static double WilderAtr(double[] high, double[] low, double[] close, int period, int end)
        {
            double atr = high[0] - low[0];
            for (int k = 1; k <= end; k++)
            {
                double tr = Math.Max(high[k] - low[k], Math.Max(Math.Abs(high[k] - close[k - 1]), Math.Abs(low[k] - close[k - 1])));
                atr = (atr * (period - 1) + tr) / period;
            }
            return atr;
        }

        /// <summary>计算 Wilder RSI；无亏损时返回 100，无涨跌时返回中性 50。</summary>
        /// <param name="close">收盘价序列。</param>
        /// <param name="period">平滑周期。</param>
        /// <param name="end">末端索引。</param>
        /// <returns>RSI 值。</returns>
        private static double WilderRsi(double[] close, int period, int end)
        {
            double gain = 0.0;
            double loss = 0.0;
            for (int k = 1; k <= end; k++)
            {
                double diff = close[k] - close[k - 1];
                double g = Math.Max(diff, 0.0);
                double l = Math.Max(-diff, 0.0);
                gain = (gain * (period - 1) + g) / period;
                loss = (loss * (period - 1) + l) / period;
            }
            if (gain < 1e-12 && loss < 1e-12) return 50.0;
            if (loss < 1e-12) return 100.0;
            return 100.0 - 100.0 / (1.0 + gain / loss);
        }

        /// <summary>计算闭区间均值。</summary>
        /// <param name="values">输入序列。</param>
        /// <param name="start">起始索引。</param>
        /// <param name="end">末端索引。</param>
        /// <returns>均值。</returns>
        private static double Mean(double[] values, int start, int end)
        {
            double sum = 0.0;
            for (int k = start; k <= end; k++) sum += values[k];
            return sum / (end - start + 1);
        }

        /// <summary>计算闭区间总体标准差（ddof=0）。</summary>
        /// <param name="values">输入序列。</param>
        /// <param name="start">起始索引。</param>
        /// <param name="end">末端索引。</param>
        /// <returns>总体标准差。</returns>
        private static double StdPopulation(double[] values, int start, int end)
        {
            double mean = Mean(values, start, end);
            double sum = 0.0;
            for (int k = start; k <= end; k++) sum += (values[k] - mean) * (values[k] - mean);
            return Math.Sqrt(sum / (end - start + 1));
        }

        /// <summary>返回闭区间最大值。</summary>
        /// <param name="values">输入序列。</param>
        /// <param name="start">起始索引。</param>
        /// <param name="end">末端索引。</param>
        /// <returns>最大值。</returns>
        private static double Max(double[] values, int start, int end)
        {
            double result = values[start];
            for (int k = start + 1; k <= end; k++) result = Math.Max(result, values[k]);
            return result;
        }

        /// <summary>返回闭区间最小值。</summary>
        /// <param name="values">输入序列。</param>
        /// <param name="start">起始索引。</param>
        /// <param name="end">末端索引。</param>
        /// <returns>最小值。</returns>
        private static double Min(double[] values, int start, int end)
        {
            double result = values[start];
            for (int k = start + 1; k <= end; k++) result = Math.Min(result, values[k]);
            return result;
        }

        /// <summary>计算最近窗口的 OBV 变化斜率，作为量价同向性的轻量代理。</summary>
        /// <param name="close">收盘价。</param>
        /// <param name="volume">tick volume。</param>
        /// <param name="end">末端索引。</param>
        /// <param name="lag">回看根数。</param>
        /// <returns>窗口 OBV 净变化除以根数。</returns>
        private static double ObvSlope(double[] close, double[] volume, int end, int lag)
        {
            double change = 0.0;
            for (int k = end - lag + 1; k <= end; k++)
            {
                change += close[k] > close[k - 1] ? volume[k] : close[k] < close[k - 1] ? -volume[k] : 0.0;
            }
            return change / lag;
        }

        /// <summary>用典型价格与 tick volume 计算滚动近似 VWAP。</summary>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <param name="volume">tick volume。</param>
        /// <param name="end">末端索引。</param>
        /// <param name="period">滚动窗口。</param>
        /// <returns>近似 VWAP；无量时返回当前收盘价。</returns>
        private static double RollingVwap(double[] high, double[] low, double[] close, double[] volume, int end, int period)
        {
            double weighted = 0.0;
            double total = 0.0;
            for (int k = end - period + 1; k <= end; k++)
            {
                weighted += ((high[k] + low[k] + close[k]) / 3.0) * volume[k];
                total += volume[k];
            }
            return total > 0 ? weighted / total : close[end];
        }

        /// <summary>把 M5 按 UTC 15 分钟桶聚合；最后不完整桶仍代表当前已收盘可见信息。</summary>
        /// <param name="bars">时间递增的 M5 行情。</param>
        /// <returns>聚合后的 M15 行情。</returns>
        private static List<MarketBar> AggregateM15(IList<MarketBar> bars)
        {
            var result = new List<MarketBar>();
            MarketBar current = null;
            DateTime bucket = DateTime.MinValue;
            foreach (var bar in bars)
            {
                DateTime b = new DateTime(bar.Time.Year, bar.Time.Month, bar.Time.Day, bar.Time.Hour, bar.Time.Minute / 15 * 15, 0, bar.Time.Kind);
                if (current == null || b != bucket)
                {
                    current = new MarketBar { Time = b, Open = bar.Open, High = bar.High, Low = bar.Low, Close = bar.Close, Volume = bar.Volume };
                    result.Add(current);
                    bucket = b;
                }
                else
                {
                    current.High = Math.Max(current.High, bar.High);
                    current.Low = Math.Min(current.Low, bar.Low);
                    current.Close = bar.Close;
                    current.Volume += bar.Volume;
                }
            }
            return result;
        }
    }
}

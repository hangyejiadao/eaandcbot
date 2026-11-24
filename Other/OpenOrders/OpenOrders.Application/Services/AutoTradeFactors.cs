using System.Globalization;
using System.Text;

namespace OpenOrders.Application.Services;

/// <summary>多因子面板计算器：把一段已收盘 K 线换算成供大模型决策参考的因子读数文本。因子取舍来自因子挖掘第一轮结论：ROC 长周期动量定方向、MA200 偏离作趋势背景、ATR 只定波动尺度、RSI 只作背景读数不得单独定方向。</summary>
public static class AutoTradeFactors
{
    /// <summary>单根 K 线的 OHLC 值（因子计算的输入，按时间正序排列）。</summary>
    /// <param name="Open">开盘价。</param>
    /// <param name="High">最高价。</param>
    /// <param name="Low">最低价。</param>
    /// <param name="Close">收盘价。</param>
    public sealed record Bar(double Open, double High, double Low, double Close);

    /// <summary>生成因子面板所需的最低 K 线根数；不足时不生成面板，决策退回只看 K 线文本。</summary>
    private const int MinimumBars = 60;

    /// <summary>由 K 线序列生成多因子面板文本；根数不足时返回 null，单个因子数据不足时在对应位置标注不可用。</summary>
    /// <param name="timeframe">K 线周期代码（如 H4）。</param>
    /// <param name="bars">按时间正序排列的 K 线（与模型看到的 K 线文本同一批数据）。</param>
    /// <returns>多行因子面板文本；K 线不足时为 null。</returns>
    public static string? BuildPanelText(string timeframe, IReadOnlyList<Bar> bars)
    {
        if (bars.Count < MinimumBars)
        {
            return null;
        }

        var closes = new double[bars.Count];
        for (int i = 0; i < bars.Count; i++)
        {
            closes[i] = bars[i].Close;
        }

        double lastClose = closes[^1];
        double? roc24 = Roc(closes, 24);
        double? roc168 = Roc(closes, 168);
        double? ma200 = SmaLast(closes, 200);
        double? deviation = ma200 is > 0 ? (lastClose / ma200.Value - 1.0) * 100.0 : null;
        double? atr = AtrLast(bars, 14);
        double? rsi = RsiLast(closes, 14);
        (double? Main, double? Signal) macd = MacdLast(closes, 12, 26, 9);
        double swingHigh = double.MinValue;
        double swingLow = double.MaxValue;
        for (int i = Math.Max(0, bars.Count - 50); i < bars.Count; i++)
        {
            swingHigh = Math.Max(swingHigh, bars[i].High);
            swingLow = Math.Min(swingLow, bars[i].Low);
        }

        string regime = ResolveRegime(roc168, deviation);
        var builder = new StringBuilder();
        builder.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "多因子面板（{0}，由系统按 K 线计算）：",
            timeframe));
        builder.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "动量：ROC24={0}；ROC168={1}",
            FormatPercent(roc24),
            FormatPercent(roc168)));
        builder.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "趋势背景：MA200={0}；价格偏离={1}；regime={2}",
            FormatNumber(ma200, "0.00"),
            FormatPercent(deviation),
            regime));
        builder.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "波动：ATR14={0}（占现价 {1}）",
            FormatNumber(atr, "0.00"),
            atr is null || lastClose <= 0
                ? "不可用"
                : (atr.Value / lastClose * 100.0).ToString("0.000", CultureInfo.InvariantCulture) + "%"));
        builder.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "背景读数：RSI14={0}（仅作背景，不得单独定方向）；MACD 主线={1}；信号线={2}；零轴位置={3}",
            FormatNumber(rsi, "0.0"),
            FormatNumber(macd.Main, "0.000"),
            FormatNumber(macd.Signal, "0.000"),
            macd.Main is null ? "不可用" : macd.Main.Value > 0 ? "上方" : "下方"));
        builder.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "区间：近 50 根最高={0}；最低={1}",
            swingHigh.ToString("0.00", CultureInfo.InvariantCulture),
            swingLow.ToString("0.00", CultureInfo.InvariantCulture)));
        return builder.ToString().TrimEnd();
    }

    /// <summary>结构化因子快照（供行情分析页面渲染，与文本面板同一套计算口径）。</summary>
    /// <param name="Roc24Percent">ROC24 动量（百分比），数据不足时为空。</param>
    /// <param name="Roc168Percent">ROC168 动量（百分比），数据不足时为空。</param>
    /// <param name="Ma200DeviationPercent">现价相对 MA200 的偏离（百分比），数据不足时为空。</param>
    /// <param name="Atr14">ATR14（价格单位），数据不足时为空。</param>
    /// <param name="Rsi14">RSI14 背景读数，数据不足时为空。</param>
    /// <param name="Regime">趋势状态代码：uptrend、downtrend、mixed 或 unknown。</param>
    public sealed record FactorSnapshot(
        double? Roc24Percent,
        double? Roc168Percent,
        double? Ma200DeviationPercent,
        double? Atr14,
        double? Rsi14,
        string Regime);

    /// <summary>由 K 线序列生成结构化因子快照；根数不足时返回 null（与文本面板同一门槛）。</summary>
    /// <param name="bars">按时间正序排列的 K 线。</param>
    /// <returns>因子快照；K 线不足时为 null。</returns>
    public static FactorSnapshot? BuildSnapshot(IReadOnlyList<Bar> bars)
    {
        if (bars.Count < MinimumBars)
        {
            return null;
        }

        var closes = new double[bars.Count];
        for (int i = 0; i < bars.Count; i++)
        {
            closes[i] = bars[i].Close;
        }

        double? roc24 = Roc(closes, 24);
        double? roc168 = Roc(closes, 168);
        double? ma200 = SmaLast(closes, 200);
        double? deviation = ma200 is > 0 ? (closes[^1] / ma200.Value - 1.0) * 100.0 : null;
        return new FactorSnapshot(
            roc24,
            roc168,
            deviation,
            AtrLast(bars, 14),
            RsiLast(closes, 14),
            ResolveRegime(roc168, deviation));
    }

    /// <summary>判定趋势背景：ROC168 与 MA200 偏离同为正时为 uptrend、同为负时为 downtrend、其余为 mixed，任一缺失时为 unknown。</summary>
    /// <param name="roc168">ROC168 读数（百分比），可为空。</param>
    /// <param name="deviation">价格相对 MA200 的偏离（百分比），可为空。</param>
    /// <returns>regime 代码。</returns>
    private static string ResolveRegime(double? roc168, double? deviation)
    {
        if (roc168 is null || deviation is null)
        {
            return "unknown";
        }

        if (roc168.Value > 0 && deviation.Value > 0)
        {
            return "uptrend";
        }

        if (roc168.Value < 0 && deviation.Value < 0)
        {
            return "downtrend";
        }

        return "mixed";
    }

    /// <summary>计算 ROC：现价相对 n 根前收盘价的涨跌幅（百分比）。</summary>
    /// <param name="closes">收盘价序列（正序）。</param>
    /// <param name="period">回看根数。</param>
    /// <returns>涨跌幅百分比；数据不足时为 null。</returns>
    private static double? Roc(IReadOnlyList<double> closes, int period)
    {
        if (closes.Count <= period)
        {
            return null;
        }

        double reference = closes[closes.Count - 1 - period];
        if (reference <= 0)
        {
            return null;
        }

        return (closes[^1] / reference - 1.0) * 100.0;
    }

    /// <summary>计算简单移动平均的最新值。</summary>
    /// <param name="values">数值序列（正序）。</param>
    /// <param name="period">平均周期。</param>
    /// <returns>最近 period 个值的平均；数据不足时为 null。</returns>
    private static double? SmaLast(IReadOnlyList<double> values, int period)
    {
        if (values.Count < period || period <= 0)
        {
            return null;
        }

        double sum = 0;
        for (int i = values.Count - period; i < values.Count; i++)
        {
            sum += values[i];
        }

        return sum / period;
    }

    /// <summary>计算 EMA 序列：以 SMA 播种、k=2/(n+1) 递推，与 MT5 内置 EMA 口径一致；数据不足的位置为 null。</summary>
    /// <param name="values">数值序列（正序）。</param>
    /// <param name="period">EMA 周期。</param>
    /// <returns>与输入等长的 EMA 序列。</returns>
    private static double?[] EmaSeries(IReadOnlyList<double> values, int period)
    {
        var result = new double?[values.Count];
        if (period <= 0 || values.Count < period)
        {
            return result;
        }

        double seed = 0;
        for (int i = 0; i < period; i++)
        {
            seed += values[i];
        }

        seed /= period;
        result[period - 1] = seed;
        double previous = seed;
        double k = 2.0 / (period + 1);
        for (int i = period; i < values.Count; i++)
        {
            previous = (values[i] - previous) * k + previous;
            result[i] = previous;
        }

        return result;
    }

    /// <summary>计算 Wilder 口径 RSI 的最新值（与 MT5 iRSI 一致）。</summary>
    /// <param name="closes">收盘价序列（正序）。</param>
    /// <param name="period">RSI 周期。</param>
    /// <returns>最新 RSI（0 到 100）；数据不足时为 null。</returns>
    private static double? RsiLast(IReadOnlyList<double> closes, int period)
    {
        if (period <= 0 || closes.Count <= period)
        {
            return null;
        }

        double gains = 0;
        double losses = 0;
        for (int i = 1; i <= period; i++)
        {
            double diff = closes[i] - closes[i - 1];
            if (diff > 0)
            {
                gains += diff;
            }
            else
            {
                losses -= diff;
            }
        }

        double averageGain = gains / period;
        double averageLoss = losses / period;
        for (int i = period + 1; i < closes.Count; i++)
        {
            double diff = closes[i] - closes[i - 1];
            double gain = diff > 0 ? diff : 0;
            double loss = diff < 0 ? -diff : 0;
            averageGain = (averageGain * (period - 1) + gain) / period;
            averageLoss = (averageLoss * (period - 1) + loss) / period;
        }

        if (averageLoss == 0)
        {
            return 100.0;
        }

        return 100.0 - 100.0 / (1.0 + averageGain / averageLoss);
    }

    /// <summary>计算 ATR 的最新值：真实波幅序列的 EMA 平滑（与因子挖掘脚本同口径）。</summary>
    /// <param name="bars">K 线序列（正序）。</param>
    /// <param name="period">ATR 周期。</param>
    /// <returns>最新 ATR（价格单位）；数据不足时为 null。</returns>
    private static double? AtrLast(IReadOnlyList<Bar> bars, int period)
    {
        if (bars.Count <= period)
        {
            return null;
        }

        var trueRanges = new double[bars.Count - 1];
        for (int i = 1; i < bars.Count; i++)
        {
            double high = bars[i].High;
            double low = bars[i].Low;
            double previousClose = bars[i - 1].Close;
            trueRanges[i - 1] = Math.Max(
                high - low,
                Math.Max(Math.Abs(high - previousClose), Math.Abs(low - previousClose)));
        }

        double?[] smoothed = EmaSeries(trueRanges, period);
        return smoothed[^1];
    }

    /// <summary>计算 MACD 主线与信号线的最新值：主线为快慢 EMA 之差，信号线为主线有效段的 SMA（与 MT5 iMACD 默认口径一致）。</summary>
    /// <param name="closes">收盘价序列（正序）。</param>
    /// <param name="fast">快线 EMA 周期。</param>
    /// <param name="slow">慢线 EMA 周期。</param>
    /// <param name="signal">信号线 SMA 周期。</param>
    /// <returns>主线与信号线的最新值；数据不足时为 null。</returns>
    private static (double? Main, double? Signal) MacdLast(
        IReadOnlyList<double> closes,
        int fast,
        int slow,
        int signal)
    {
        double?[] emaFast = EmaSeries(closes, fast);
        double?[] emaSlow = EmaSeries(closes, slow);
        var main = new double?[closes.Count];
        int firstValid = -1;
        for (int i = 0; i < closes.Count; i++)
        {
            if (emaFast[i] is null || emaSlow[i] is null)
            {
                continue;
            }

            main[i] = emaFast[i]!.Value - emaSlow[i]!.Value;
            if (firstValid < 0)
            {
                firstValid = i;
            }
        }

        if (firstValid < 0)
        {
            return (null, null);
        }

        double? signalValue = null;
        int segmentLength = closes.Count - firstValid;
        if (signal > 0 && segmentLength >= signal)
        {
            double sum = 0;
            for (int i = closes.Count - signal; i < closes.Count; i++)
            {
                sum += main[i] ?? 0;
            }

            signalValue = sum / signal;
        }

        return (main[^1], signalValue);
    }

    /// <summary>把百分比读数格式化为带正负号的两位小数文本；为空时返回“不可用”。</summary>
    /// <param name="value">百分比读数，可为空。</param>
    /// <returns>格式化文本。</returns>
    private static string FormatPercent(double? value)
    {
        if (value is null)
        {
            return "不可用";
        }

        return value.Value.ToString("+0.00;-0.00", CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>把数值读数按指定格式格式化；为空时返回“不可用”。</summary>
    /// <param name="value">数值读数，可为空。</param>
    /// <param name="format">数值格式字符串。</param>
    /// <returns>格式化文本。</returns>
    private static string FormatNumber(double? value, string format)
    {
        if (value is null)
        {
            return "不可用";
        }

        return value.Value.ToString(format, CultureInfo.InvariantCulture);
    }
}

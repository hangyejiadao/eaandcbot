using System;
using System.Globalization;

namespace PinbarOnnxBot.Core.Patterns
{
    /// <summary>定义 Pinbar 识别器的互斥结果。</summary>
    public enum PinbarClassification
    {
        /// <summary>OHLC、实体、范围或 ATR 不满足冻结合法性。</summary>
        InvalidBar,

        /// <summary>合法 K 线未满足任一 Pinbar 方向。</summary>
        NotPinbar,

        /// <summary>长下影线和短上影线满足看涨 Pinbar。</summary>
        Bullish,

        /// <summary>长上影线和短下影线满足看跌 Pinbar。</summary>
        Bearish,

        /// <summary>实现同时得到两个方向，拒绝样本和交易。</summary>
        RuleConflict
    }

    /// <summary>说明 K 线未通过 Pinbar 合法性门禁的首个原因。</summary>
    public enum PinbarInvalidReason
    {
        /// <summary>K 线合法。</summary>
        None,

        /// <summary>OHLC 或 ATR14 包含 NaN 或无穷值。</summary>
        NonFiniteValue,

        /// <summary>OHLC 违反最高价和最低价包络关系。</summary>
        InvalidOhlc,

        /// <summary>最高价不高于最低价。</summary>
        NonPositiveRange,

        /// <summary>开盘价等于收盘价。</summary>
        NonPositiveBody,

        /// <summary>ATR14 未预热、为零或为负。</summary>
        NonPositiveAtr,

        /// <summary>实体占整根 K 线比例低于 0.05。</summary>
        BodyRatioTooSmall,

        /// <summary>实体占整根 K 线比例高于 0.35。</summary>
        BodyRatioTooLarge
    }

    /// <summary>保存 Pinbar 几何计算和互斥分类结果。</summary>
    public sealed class PinbarDetectionResult
    {
        /// <summary>初始化不可变识别结果。</summary>
        /// <param name="classification">互斥形态分类。</param>
        /// <param name="invalidReason">无效 K 线原因，合法 K 线为 None。</param>
        /// <param name="range">整根 K 线范围。</param>
        /// <param name="body">实体绝对长度。</param>
        /// <param name="upperShadow">上影线长度。</param>
        /// <param name="lowerShadow">下影线长度。</param>
        /// <param name="bodyRatio">实体占整根 K 线比例。</param>
        /// <param name="upperShadowToBody">上影线与实体比。</param>
        /// <param name="lowerShadowToBody">下影线与实体比。</param>
        public PinbarDetectionResult(
            PinbarClassification classification,
            PinbarInvalidReason invalidReason,
            double range,
            double body,
            double upperShadow,
            double lowerShadow,
            double bodyRatio,
            double upperShadowToBody,
            double lowerShadowToBody)
        {
            Classification = classification;
            InvalidReason = invalidReason;
            Range = range;
            Body = body;
            UpperShadow = upperShadow;
            LowerShadow = lowerShadow;
            BodyRatio = bodyRatio;
            UpperShadowToBody = upperShadowToBody;
            LowerShadowToBody = lowerShadowToBody;
        }

        /// <summary>互斥形态分类。</summary>
        public PinbarClassification Classification { get; }

        /// <summary>无效 K 线原因，合法 K 线为 None。</summary>
        public PinbarInvalidReason InvalidReason { get; }

        /// <summary>整根 K 线范围。</summary>
        public double Range { get; }

        /// <summary>实体绝对长度。</summary>
        public double Body { get; }

        /// <summary>上影线长度。</summary>
        public double UpperShadow { get; }

        /// <summary>下影线长度。</summary>
        public double LowerShadow { get; }

        /// <summary>实体占整根 K 线比例。</summary>
        public double BodyRatio { get; }

        /// <summary>上影线与实体比。</summary>
        public double UpperShadowToBody { get; }

        /// <summary>下影线与实体比。</summary>
        public double LowerShadowToBody { get; }
    }

    /// <summary>按 T0.2 冻结几何规则识别单根已收盘 Pinbar。</summary>
    public static class PinbarDetector
    {
        private const double MinimumBodyRatio = 0.05;
        private const double MaximumBodyRatio = 0.35;
        private const double MinimumLongShadowToBody = 2.0;
        private const double MaximumShortShadowToBody = 0.3;

        /// <summary>识别一根 K 线的合法性和 Pinbar 方向。</summary>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        /// <param name="atr14">包含信号 K 线的 Wilder ATR14。</param>
        /// <returns>包含几何值、无效原因和互斥方向的识别结果。</returns>
        public static PinbarDetectionResult Detect(double open, double high, double low, double close, double atr14)
        {
            if (!IsFinite(open) || !IsFinite(high) || !IsFinite(low) || !IsFinite(close) || !IsFinite(atr14))
                return Invalid(PinbarInvalidReason.NonFiniteValue);

            if (high < low || open < low || open > high || close < low || close > high)
                return Invalid(PinbarInvalidReason.InvalidOhlc);

            var range = high - low;
            if (range <= 0)
                return Invalid(PinbarInvalidReason.NonPositiveRange, range);

            var body = Math.Abs(close - open);
            if (body <= 0)
                return Invalid(PinbarInvalidReason.NonPositiveBody, range, body);

            if (atr14 <= 0)
                return Invalid(PinbarInvalidReason.NonPositiveAtr, range, body);

            var upperShadow = high - Math.Max(open, close);
            var lowerShadow = Math.Min(open, close) - low;
            var bodyRatio = body / range;
            var upperShadowToBody = upperShadow / body;
            var lowerShadowToBody = lowerShadow / body;

            if (bodyRatio < MinimumBodyRatio)
                return Result(PinbarClassification.InvalidBar, PinbarInvalidReason.BodyRatioTooSmall);

            if (bodyRatio > MaximumBodyRatio)
                return Result(PinbarClassification.InvalidBar, PinbarInvalidReason.BodyRatioTooLarge);

            var isBullish = lowerShadowToBody >= MinimumLongShadowToBody
                && upperShadowToBody <= MaximumShortShadowToBody;
            var isBearish = upperShadowToBody >= MinimumLongShadowToBody
                && lowerShadowToBody <= MaximumShortShadowToBody;

            if (isBullish && isBearish)
                return Result(PinbarClassification.RuleConflict, PinbarInvalidReason.None);

            if (isBullish)
                return Result(PinbarClassification.Bullish, PinbarInvalidReason.None);

            if (isBearish)
                return Result(PinbarClassification.Bearish, PinbarInvalidReason.None);

            return Result(PinbarClassification.NotPinbar, PinbarInvalidReason.None);

            PinbarDetectionResult Result(PinbarClassification classification, PinbarInvalidReason reason)
            {
                return new PinbarDetectionResult(
                    classification,
                    reason,
                    range,
                    body,
                    upperShadow,
                    lowerShadow,
                    bodyRatio,
                    upperShadowToBody,
                    lowerShadowToBody);
            }
        }

        /// <summary>建立冻结格式的唯一 Pinbar 信号 ID。</summary>
        /// <param name="canonicalSymbol">研究契约使用的规范品种名。</param>
        /// <param name="timeFrame">研究契约使用的周期名，例如 H1。</param>
        /// <param name="signalOpenTimeUtc">信号 K 线 UTC 开盘时间。</param>
        /// <param name="classification">必须是看涨或看跌 Pinbar。</param>
        /// <returns>品种、周期、UTC 时间和方向组成的唯一信号 ID。</returns>
        public static string BuildSignalId(
            string canonicalSymbol,
            string timeFrame,
            DateTime signalOpenTimeUtc,
            PinbarClassification classification)
        {
            if (string.IsNullOrWhiteSpace(canonicalSymbol))
                throw new ArgumentException("Canonical symbol cannot be empty.", nameof(canonicalSymbol));
            if (string.IsNullOrWhiteSpace(timeFrame))
                throw new ArgumentException("Timeframe cannot be empty.", nameof(timeFrame));
            if (classification != PinbarClassification.Bullish && classification != PinbarClassification.Bearish)
                throw new ArgumentOutOfRangeException(nameof(classification), "Signal ID requires a Pinbar direction.");

            var direction = classification == PinbarClassification.Bullish ? "BULL" : "BEAR";
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}",
                canonicalSymbol,
                timeFrame,
                signalOpenTimeUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                direction);
        }

        /// <summary>建立不含可用几何比率的无效结果。</summary>
        /// <param name="reason">首个无效原因。</param>
        /// <param name="range">已计算的范围，未计算时为 NaN。</param>
        /// <param name="body">已计算的实体，未计算时为 NaN。</param>
        /// <returns>无效 K 线结果。</returns>
        private static PinbarDetectionResult Invalid(
            PinbarInvalidReason reason,
            double range = double.NaN,
            double body = double.NaN)
        {
            return new PinbarDetectionResult(
                PinbarClassification.InvalidBar,
                reason,
                range,
                body,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN);
        }

        /// <summary>判断双精度值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}

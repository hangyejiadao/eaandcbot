using System;
using System.Globalization;
using InsideBarMachineLearning.Core.Domain;

namespace InsideBarMachineLearning.Core.Patterns
{
    /// <summary>按照 pattern-v1 规则识别严格孕线并维护原始母线边界判断。</summary>
    public sealed class InsideBarDetector
    {
        private const string PatternVersion = "pattern-v1";

        /// <summary>尝试从相邻两根已收盘 K 线创建严格孕线事件。</summary>
        /// <param name="symbolName">用于事件唯一标识的品种名称。</param>
        /// <param name="timeFrameName">用于事件唯一标识的周期名称。</param>
        /// <param name="motherBar">候选母线。</param>
        /// <param name="candidateInsideBar">候选孕线。</param>
        /// <param name="pattern">识别成功时返回孕线事件，否则返回 null。</param>
        /// <returns>满足全部严格孕线条件时返回 true。</returns>
        public bool TryDetect(
            string symbolName,
            string timeFrameName,
            CandleSnapshot motherBar,
            CandleSnapshot candidateInsideBar,
            out InsideBarPattern? pattern)
        {
            pattern = null;

            if (string.IsNullOrWhiteSpace(symbolName) || string.IsNullOrWhiteSpace(timeFrameName))
                return false;

            if (!IsValidClosedCandle(motherBar) || !IsValidClosedCandle(candidateInsideBar))
                return false;

            if (candidateInsideBar.OpenTimeUtc <= motherBar.OpenTimeUtc)
                return false;

            if (!IsStrictlyInside(motherBar, candidateInsideBar))
                return false;

            pattern = new InsideBarPattern(
                motherBar,
                candidateInsideBar,
                BuildIdentity(symbolName, timeFrameName, motherBar));
            return true;
        }

        /// <summary>判断后续 K 线是否仍严格位于原始母线范围内。</summary>
        /// <param name="motherBar">事件创建时冻结的原始母线。</param>
        /// <param name="candidateBar">待检查的后续已收盘 K 线。</param>
        /// <returns>后续 K 线严格位于原始母线内部时返回 true。</returns>
        public bool IsStrictlyInside(CandleSnapshot motherBar, CandleSnapshot candidateBar)
        {
            if (!IsValidClosedCandle(motherBar) || !IsValidClosedCandle(candidateBar))
                return false;

            return candidateBar.High < motherBar.High && candidateBar.Low > motherBar.Low;
        }

        /// <summary>判断 K 线价格和时间是否满足规则计算的基本要求。</summary>
        /// <param name="candle">待检查 K 线。</param>
        /// <returns>OHLC 均为有限值且价格结构有效时返回 true。</returns>
        public bool IsValidClosedCandle(CandleSnapshot? candle)
        {
            if (candle == null)
                return false;

            if (!IsFinite(candle.Open) || !IsFinite(candle.High) || !IsFinite(candle.Low) || !IsFinite(candle.Close))
                return false;

            if (candle.High <= candle.Low)
                return false;

            return candle.Open <= candle.High &&
                   candle.Open >= candle.Low &&
                   candle.Close <= candle.High &&
                   candle.Close >= candle.Low;
        }

        /// <summary>为孕线事件生成不依赖本地文化设置的确定性唯一标识。</summary>
        /// <param name="symbolName">品种名称。</param>
        /// <param name="timeFrameName">周期名称。</param>
        /// <param name="motherBar">事件原始母线。</param>
        /// <returns>包含品种、周期、时间、边界和规则版本的唯一标识。</returns>
        private static string BuildIdentity(string symbolName, string timeFrameName, CandleSnapshot motherBar)
        {
            return string.Join(
                "|",
                symbolName.Trim().ToUpperInvariant(),
                timeFrameName.Trim().ToUpperInvariant(),
                motherBar.OpenTimeUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                motherBar.High.ToString("R", CultureInfo.InvariantCulture),
                motherBar.Low.ToString("R", CultureInfo.InvariantCulture),
                PatternVersion);
        }

        /// <summary>判断浮点数是否为可用于价格计算的有限值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值不是 NaN 或无穷值时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}

using System;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots.StochasticBollinger
{
    internal static class SignalLogic
    {
        /// <summary>根据两根已收盘 K 线的随机指标值检测极值区交叉方向。</summary>
        /// <param name="stochastic">随机震荡指标实例。</param>
        /// <param name="previousIndex">上一根已收盘 K 线索引。</param>
        /// <param name="currentIndex">当前已收盘 K 线索引。</param>
        /// <param name="oversold">超卖阈值。</param>
        /// <param name="overbought">超买阈值。</param>
        /// <returns>做多、做空或无信号方向。</returns>
        public static SignalDirection DetectStochasticCross(
            StochasticOscillator stochastic,
            int previousIndex,
            int currentIndex,
            double oversold,
            double overbought)
        {
            var previousK = stochastic.PercentK[previousIndex];
            var previousD = stochastic.PercentD[previousIndex];
            var currentK = stochastic.PercentK[currentIndex];
            var currentD = stochastic.PercentD[currentIndex];

            if (!IsFinite(previousK) || !IsFinite(previousD) || !IsFinite(currentK) || !IsFinite(currentD))
                return SignalDirection.None;

            var longExtreme = (previousK < oversold && previousD < oversold) ||
                              (currentK < oversold && currentD < oversold);
            if (previousK <= previousD && currentK > currentD && longExtreme)
                return SignalDirection.Long;

            var shortExtreme = (previousK > overbought && previousD > overbought) ||
                               (currentK > overbought && currentD > overbought);
            if (previousK >= previousD && currentK < currentD && shortExtreme)
                return SignalDirection.Short;

            return SignalDirection.None;
        }

        /// <summary>判断价格是否按指定方向严格穿越布林带中轨。</summary>
        /// <param name="direction">等待确认的信号方向。</param>
        /// <param name="bars">当前图表 Bars。</param>
        /// <param name="bollinger">布林带指标实例。</param>
        /// <param name="previousIndex">上一根已收盘 K 线索引。</param>
        /// <param name="currentIndex">当前已收盘 K 线索引。</param>
        /// <returns>完成中轨确认时返回 true。</returns>
        public static bool IsMiddleBandConfirmed(
            SignalDirection direction,
            Bars bars,
            BollingerBands bollinger,
            int previousIndex,
            int currentIndex)
        {
            var previousClose = bars.ClosePrices[previousIndex];
            var currentClose = bars.ClosePrices[currentIndex];
            var previousMiddle = bollinger.Main[previousIndex];
            var currentMiddle = bollinger.Main[currentIndex];

            if (!IsFinite(previousMiddle) || !IsFinite(currentMiddle))
                return false;

            if (direction == SignalDirection.Long)
                return previousClose <= previousMiddle && currentClose > currentMiddle;

            if (direction == SignalDirection.Short)
                return previousClose >= previousMiddle && currentClose < currentMiddle;

            return false;
        }

        /// <summary>判断数值是否为可用于计算的有限值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值不是 NaN 或无穷值时返回 true。</returns>
        public static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}

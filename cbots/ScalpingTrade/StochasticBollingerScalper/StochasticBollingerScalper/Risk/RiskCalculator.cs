using System;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots.StochasticBollinger
{
    internal static class RiskCalculator
    {
        /// <summary>按固定风险金额计算并向下合法化交易量。</summary>
        /// <param name="symbol">当前交易品种。</param>
        /// <param name="equity">用于计算风险金额的账户权益。</param>
        /// <param name="riskPercent">单笔风险百分比。</param>
        /// <param name="stopLossPips">止损距离，单位为 pip。</param>
        /// <returns>合法化后的交易单位数量；无法满足最小交易量时返回 0。</returns>
        public static double CalculateVolumeInUnits(
            Symbol symbol,
            double equity,
            double riskPercent,
            double stopLossPips)
        {
            if (stopLossPips <= 0)
                return 0;

            var riskAmount = equity * riskPercent / 100.0;
            var normalized = symbol.VolumeForFixedRisk(riskAmount, stopLossPips, RoundingMode.Down);

            if (normalized < symbol.VolumeInUnitsMin)
                return 0;

            return Math.Min(normalized, symbol.VolumeInUnitsMax);
        }

        /// <summary>计算指定交易量和止损距离对应的预计亏损金额。</summary>
        /// <param name="symbol">当前交易品种。</param>
        /// <param name="volume">交易量，单位为交易单位。</param>
        /// <param name="stopLossPips">止损距离，单位为 pip。</param>
        /// <returns>账户货币计价的预计风险金额。</returns>
        public static double EstimatedRiskAmount(Symbol symbol, double volume, double stopLossPips)
        {
            return symbol.AmountRisked(volume, stopLossPips);
        }
    }
}

using System;
using PinbarOnnxBot.Core.Patterns;

namespace PinbarOnnxBot.Core.Backtesting
{
    /// <summary>保存规则基线 cBot 的确定性入场保护计划。</summary>
    public sealed class RuleBaselineTradePlan
    {
        /// <summary>初始化不可变交易计划。</summary>
        /// <param name="direction">Pinbar 交易方向。</param>
        /// <param name="stopLossPrice">绝对止损价格。</param>
        /// <param name="takeProfitPrice">绝对止盈价格。</param>
        /// <param name="stopLossPips">入场到止损的 pip 距离。</param>
        /// <param name="takeProfitPips">入场到止盈的 pip 距离。</param>
        public RuleBaselineTradePlan(
            PinbarClassification direction,
            double stopLossPrice,
            double takeProfitPrice,
            double stopLossPips,
            double takeProfitPips)
        {
            Direction = direction;
            StopLossPrice = stopLossPrice;
            TakeProfitPrice = takeProfitPrice;
            StopLossPips = stopLossPips;
            TakeProfitPips = takeProfitPips;
        }

        /// <summary>看涨或看跌 Pinbar 方向。</summary>
        public PinbarClassification Direction { get; }

        /// <summary>绝对止损价格。</summary>
        public double StopLossPrice { get; }

        /// <summary>绝对止盈价格。</summary>
        public double TakeProfitPrice { get; }

        /// <summary>止损距离，单位为 pip。</summary>
        public double StopLossPips { get; }

        /// <summary>止盈距离，单位为 pip。</summary>
        public double TakeProfitPips { get; }
    }

    /// <summary>按冻结 ATR 保护公式建立规则基线交易计划。</summary>
    public static class RuleBaselineTradePlanCalculator
    {
        private const double ShadowBufferAtr = 0.10;
        private const double MinimumRiskAtr = 0.25;
        private const double RewardRisk = 2.0;

        /// <summary>计算看涨或看跌 Pinbar 的止损、目标和 pip 距离。</summary>
        /// <param name="direction">必须是看涨或看跌 Pinbar。</param>
        /// <param name="entryPrice">运行时可成交入场价。</param>
        /// <param name="signalHigh">信号 K 线最高价。</param>
        /// <param name="signalLow">信号 K 线最低价。</param>
        /// <param name="signalAtr">包含信号 K 线的 Wilder ATR14。</param>
        /// <param name="pipSize">运行时品种 pip 大小。</param>
        /// <returns>输入合法时返回确定性交易计划。</returns>
        public static RuleBaselineTradePlan Calculate(
            PinbarClassification direction,
            double entryPrice,
            double signalHigh,
            double signalLow,
            double signalAtr,
            double pipSize)
        {
            if (direction != PinbarClassification.Bullish && direction != PinbarClassification.Bearish)
                throw new ArgumentOutOfRangeException(nameof(direction));
            if (!IsFinite(entryPrice) || !IsFinite(signalHigh) || !IsFinite(signalLow)
                || !IsFinite(signalAtr) || !IsFinite(pipSize)
                || entryPrice <= 0 || signalHigh < signalLow || signalAtr <= 0 || pipSize <= 0)
                throw new ArgumentException("Trade plan inputs must be finite, positive, and structurally valid.");

            var isLong = direction == PinbarClassification.Bullish;
            var rawStop = isLong
                ? signalLow - ShadowBufferAtr * signalAtr
                : signalHigh + ShadowBufferAtr * signalAtr;
            var minimumRisk = MinimumRiskAtr * signalAtr;
            var stop = isLong
                ? Math.Min(rawStop, entryPrice - minimumRisk)
                : Math.Max(rawStop, entryPrice + minimumRisk);
            var risk = isLong ? entryPrice - stop : stop - entryPrice;
            if (!IsFinite(risk) || risk <= 0)
                throw new InvalidOperationException("Trade plan risk must be finite and positive.");

            var target = isLong
                ? entryPrice + RewardRisk * risk
                : entryPrice - RewardRisk * risk;
            if (!IsFinite(target) || target <= 0)
                throw new InvalidOperationException("Trade plan target must be finite and positive.");

            return new RuleBaselineTradePlan(direction, stop, target, risk / pipSize, RewardRisk * risk / pipSize);
        }

        /// <summary>判断持仓是否达到冻结的完整 K 线超时数量。</summary>
        /// <param name="entryBarIndex">入场时平台 K 线索引。</param>
        /// <param name="currentClosedBarIndex">当前已收盘 K 线索引。</param>
        /// <param name="maximumHoldingBars">允许持有的完整 K 线数量。</param>
        /// <returns>已经达到或超过上限时返回 true。</returns>
        public static bool HasTimedOut(int entryBarIndex, int currentClosedBarIndex, int maximumHoldingBars)
        {
            if (entryBarIndex < 0 || currentClosedBarIndex < entryBarIndex || maximumHoldingBars <= 0)
                return false;

            return currentClosedBarIndex - entryBarIndex >= maximumHoldingBars;
        }

        /// <summary>判断双精度值既不是 NaN 也不是无穷值。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>数值有限时返回 true。</returns>
        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }

    /// <summary>提供不依赖 cTrader API 的规则基线开仓风控门禁。</summary>
    public static class RuleBaselineRiskGate
    {
        /// <summary>判断账户精确杠杆是否与冻结回测合同一致。</summary>
        /// <param name="preciseLeverage">cTrader 账户报告的精确杠杆。</param>
        /// <param name="requiredLeverage">合同要求的杠杆倍数。</param>
        /// <returns>有限正数且与要求值一致时返回 true。</returns>
        public static bool IsLeverageAccepted(double preciseLeverage, int requiredLeverage)
        {
            return !double.IsNaN(preciseLeverage)
                && !double.IsInfinity(preciseLeverage)
                && requiredLeverage > 0
                && Math.Abs(preciseLeverage - requiredLeverage) < 0.000001;
        }

        /// <summary>判断运行时点差是否有限、非负且不超过上限。</summary>
        /// <param name="spreadPips">当前点差，单位为 pip。</param>
        /// <param name="maximumSpreadPips">允许的最大点差。</param>
        /// <returns>允许继续评估信号时返回 true。</returns>
        public static bool IsSpreadAccepted(double spreadPips, double maximumSpreadPips)
        {
            const double numericTolerance = 0.000000001;
            return !double.IsNaN(spreadPips)
                && !double.IsInfinity(spreadPips)
                && spreadPips >= 0
                && maximumSpreadPips > 0
                && spreadPips <= maximumSpreadPips + numericTolerance;
        }

        /// <summary>判断当前策略仓位数是否仍允许新开仓。</summary>
        /// <param name="strategyPositionCount">相同 Label 和品种的仓位数。</param>
        /// <param name="maximumPositions">允许的最大策略仓位数。</param>
        /// <returns>仓位数低于上限时返回 true。</returns>
        public static bool HasPositionCapacity(int strategyPositionCount, int maximumPositions)
        {
            return strategyPositionCount >= 0 && maximumPositions > 0 && strategyPositionCount < maximumPositions;
        }

        /// <summary>判断合法化交易量、预计风险和保证金是否满足开仓边界。</summary>
        /// <param name="volume">合法化后的交易单位数。</param>
        /// <param name="minimumVolume">品种最小交易单位数。</param>
        /// <param name="maximumVolume">品种最大交易单位数。</param>
        /// <param name="estimatedRisk">账户货币计价的预计止损风险。</param>
        /// <param name="allowedRisk">账户货币计价的最大允许风险。</param>
        /// <param name="estimatedMargin">预计占用保证金。</param>
        /// <param name="freeMargin">当前可用保证金。</param>
        /// <returns>所有数值和边界均通过时返回 true。</returns>
        public static bool IsVolumeAccepted(
            double volume,
            double minimumVolume,
            double maximumVolume,
            double estimatedRisk,
            double allowedRisk,
            double estimatedMargin,
            double freeMargin)
        {
            return IsFinitePositive(volume)
                && volume >= minimumVolume
                && volume <= maximumVolume
                && IsFinitePositive(estimatedRisk)
                && IsFinitePositive(allowedRisk)
                && estimatedRisk <= allowedRisk + 0.01
                && IsFinitePositive(estimatedMargin)
                && IsFinitePositive(freeMargin)
                && estimatedMargin <= freeMargin;
        }

        /// <summary>判断数值有限且大于零。</summary>
        /// <param name="value">待检查数值。</param>
        /// <returns>有限正数返回 true。</returns>
        private static bool IsFinitePositive(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0;
        }
    }
}

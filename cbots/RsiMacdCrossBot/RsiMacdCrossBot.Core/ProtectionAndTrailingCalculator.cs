using System;

namespace RsiMacdCrossBot.Core
{
    /// <summary>
    /// ATR 初始止损止盈距离（pip）计算结果。
    /// </summary>
    public readonly struct AtrProtectionResult
    {
        /// <summary>
        /// 初始化 ATR 保护距离计算结果。
        /// </summary>
        /// <param name="isValid">计算是否成功。</param>
        /// <param name="stopLossPips">止损距离（单位：pip；未启用时为 null）。</param>
        /// <param name="takeProfitPips">止盈距离（单位：pip；未启用时为 null）。</param>
        public AtrProtectionResult(bool isValid, double? stopLossPips, double? takeProfitPips)
        {
            IsValid = isValid;
            StopLossPips = stopLossPips;
            TakeProfitPips = takeProfitPips;
        }

        /// <summary>计算是否成功。</summary>
        public bool IsValid { get; }

        /// <summary>止损距离（单位：pip；未启用止损时为 null）。</summary>
        public double? StopLossPips { get; }

        /// <summary>止盈距离（单位：pip；未启用止盈时为 null）。</summary>
        public double? TakeProfitPips { get; }

        /// <summary>计算失败时返回的无效结果。</summary>
        public static AtrProtectionResult Invalid => new AtrProtectionResult(false, null, null);
    }

    /// <summary>
    /// 分档移动止损单次评估结果。
    /// </summary>
    public readonly struct TrailingStopDecision
    {
        /// <summary>
        /// 初始化分档移动止损评估结果。
        /// </summary>
        /// <param name="shouldModify">是否需要向盈利方向推进止损。</param>
        /// <param name="reachedTier">当前命中的盈利档位（1/2/3；未命中为 0）。</param>
        /// <param name="profitPerLot">按 1 手折算的当前毛浮盈（单位：账户货币/手）。</param>
        /// <param name="targetLockPerLot">命中档位要求锁定的每手利润（单位：账户货币/手）。</param>
        /// <param name="targetStopLossPrice">按品种 TickSize 与 Digits 规范化后的目标止损价格。</param>
        public TrailingStopDecision(
            bool shouldModify,
            int reachedTier,
            double profitPerLot,
            double targetLockPerLot,
            double targetStopLossPrice)
        {
            ShouldModify = shouldModify;
            ReachedTier = reachedTier;
            ProfitPerLot = profitPerLot;
            TargetLockPerLot = targetLockPerLot;
            TargetStopLossPrice = targetStopLossPrice;
        }

        /// <summary>是否应当修改持仓止损。</summary>
        public bool ShouldModify { get; }

        /// <summary>命中的盈利档位（1、2 或 3）。</summary>
        public int ReachedTier { get; }

        /// <summary>按 1 手折算的当前毛浮盈（单位：账户货币/手）。</summary>
        public double ProfitPerLot { get; }

        /// <summary>目标锁定利润（单位：账户货币/手）。</summary>
        public double TargetLockPerLot { get; }

        /// <summary>规范化后的目标止损绝对价格。</summary>
        public double TargetStopLossPrice { get; }

        /// <summary>无需修改止损的默认结果。</summary>
        public static TrailingStopDecision NoAction => new TrailingStopDecision(false, 0, 0.0, 0.0, 0.0);
    }

    /// <summary>
    /// ATR 止损止盈与三档每手金额移动止损纯计算器（严格对齐 MQL5 策略数学口径）。
    /// </summary>
    public static class ProtectionAndTrailingCalculator
    {
        /// <summary>
        /// 根据已收盘 ATR、当前点差和品种点值精度计算 cTrader 下单所需的相对止损/止盈点数（pip）。
        /// </summary>
        /// <param name="useAtrStopLoss">是否启用 ATR 止损。</param>
        /// <param name="atrStopMultiplier">止损 ATR 倍数。</param>
        /// <param name="useAtrTakeProfit">是否启用 ATR 止盈。</param>
        /// <param name="atrTakeProfitMultiplier">止盈 ATR 倍数。</param>
        /// <param name="atrValue">上一根已收盘图表 K 线的 ATR 价格距离。</param>
        /// <param name="spreadPrice">当前买卖点差价格距离（Ask - Bid）。</param>
        /// <param name="tickSize">品种最小价格跳动（TickSize）。</param>
        /// <param name="pipSize">品种单个 pip 对应的价格跨度（PipSize）。</param>
        /// <returns>包含以 pip 为单位的止损止盈距离；输入数据无效时返回无效结果。</returns>
        public static AtrProtectionResult CalculateAtrProtectionPips(
            bool useAtrStopLoss,
            double atrStopMultiplier,
            bool useAtrTakeProfit,
            double atrTakeProfitMultiplier,
            double atrValue,
            double spreadPrice,
            double tickSize,
            double pipSize)
        {
            if (!useAtrStopLoss && !useAtrTakeProfit)
                return new AtrProtectionResult(true, null, null);

            if (!IsPositiveFinite(atrValue) || !IsPositiveFinite(pipSize))
                return AtrProtectionResult.Invalid;

            var priceStep = IsPositiveFinite(tickSize) ? tickSize : pipSize;
            var safeSpread = spreadPrice > 0.0 && !double.IsNaN(spreadPrice) && !double.IsInfinity(spreadPrice)
                ? spreadPrice
                : 0.0;

            double? slPips = null;
            double? tpPips = null;

            if (useAtrStopLoss)
            {
                if (!IsPositiveFinite(atrStopMultiplier))
                    return AtrProtectionResult.Invalid;

                var stopDistance = Math.Max(atrValue * atrStopMultiplier, priceStep + safeSpread);
                slPips = Math.Round(stopDistance / pipSize, 1, MidpointRounding.AwayFromZero);
                if (slPips <= 0.0)
                    return AtrProtectionResult.Invalid;
            }

            if (useAtrTakeProfit)
            {
                if (!IsPositiveFinite(atrTakeProfitMultiplier))
                    return AtrProtectionResult.Invalid;

                var tpDistance = Math.Max(atrValue * atrTakeProfitMultiplier, priceStep);
                tpPips = Math.Round(tpDistance / pipSize, 1, MidpointRounding.AwayFromZero);
                if (tpPips <= 0.0)
                    return AtrProtectionResult.Invalid;
            }

            return new AtrProtectionResult(true, slPips, tpPips);
        }

        /// <summary>
        /// 评估单个持仓是否达到分档移动止损条件，并计算只向盈利方向推进的目标止损价格。
        /// 盈利与锁利均统一按 1 手账户货币毛利计量，与实际持仓手数无关。
        /// </summary>
        /// <param name="isBuy">true 表示多单，false 表示空单。</param>
        /// <param name="entryPrice">持仓开仓价格。</param>
        /// <param name="currentStopLoss">当前止损价格（未设置时为 null 或 &lt;= 0）。</param>
        /// <param name="bid">当前买价（Bid）。</param>
        /// <param name="ask">当前卖价（Ask）。</param>
        /// <param name="tickSize">品种最小跳动（Symbol.TickSize）。</param>
        /// <param name="tickValuePerOneLot">1 手持仓波动 1 个 TickSize 对应的账户货币价值（cTrader 中等于 Symbol.TickValue * Symbol.LotSize）。</param>
        /// <param name="digits">品种报价小数位数（Symbol.Digits）。</param>
        /// <param name="trigger1">第一档每手触发金额。</param>
        /// <param name="lock1">第一档每手锁利金额。</param>
        /// <param name="trigger2">第二档每手触发金额。</param>
        /// <param name="lock2">第二档每手锁利金额。</param>
        /// <param name="trigger3">第三档每手触发金额。</param>
        /// <param name="lock3">第三档每手锁利金额。</param>
        /// <returns>移动止损评估结果；未达档位或不满足单向改善条件时 <see cref="TrailingStopDecision.ShouldModify"/> 为 false。</returns>
        public static TrailingStopDecision EvaluateTieredTrailingStop(
            bool isBuy,
            double entryPrice,
            double? currentStopLoss,
            double bid,
            double ask,
            double tickSize,
            double tickValuePerOneLot,
            int digits,
            double trigger1,
            double lock1,
            double trigger2,
            double lock2,
            double trigger3,
            double lock3)
        {
            if (!IsPositiveFinite(entryPrice) ||
                !IsPositiveFinite(bid) ||
                !IsPositiveFinite(ask) ||
                !IsPositiveFinite(tickSize) ||
                !IsPositiveFinite(tickValuePerOneLot) ||
                digits < 0)
            {
                return TrailingStopDecision.NoAction;
            }

            // 1 手每盈利 1 单位账户货币对应的价格距离
            var pricePerAccountUnit = tickSize / tickValuePerOneLot;
            var profitPerLot = isBuy
                ? (bid - entryPrice) / pricePerAccountUnit
                : (entryPrice - ask) / pricePerAccountUnit;

            int reachedTier;
            double targetLockPerLot;
            if (profitPerLot >= trigger3)
            {
                reachedTier = 3;
                targetLockPerLot = lock3;
            }
            else if (profitPerLot >= trigger2)
            {
                reachedTier = 2;
                targetLockPerLot = lock2;
            }
            else if (profitPerLot >= trigger1)
            {
                reachedTier = 1;
                targetLockPerLot = lock1;
            }
            else
            {
                return TrailingStopDecision.NoAction;
            }

            double targetStopLoss;
            if (isBuy)
            {
                var raw = entryPrice + targetLockPerLot * pricePerAccountUnit;
                targetStopLoss = Math.Round(Math.Floor(raw / tickSize + 1e-9) * tickSize, digits, MidpointRounding.AwayFromZero);
            }
            else
            {
                var raw = entryPrice - targetLockPerLot * pricePerAccountUnit;
                targetStopLoss = Math.Round(Math.Ceiling(raw / tickSize - 1e-9) * tickSize, digits, MidpointRounding.AwayFromZero);
            }

            var tolerance = tickSize * 0.5;
            var hasExistingStop = currentStopLoss.HasValue && currentStopLoss.Value > 0.0;
            bool canModify;

            if (isBuy)
            {
                canModify = targetStopLoss <= bid - tickSize;
                if (canModify && hasExistingStop)
                    canModify = targetStopLoss > currentStopLoss!.Value + tolerance;
            }
            else
            {
                canModify = targetStopLoss >= ask + tickSize;
                if (canModify && hasExistingStop)
                    canModify = targetStopLoss < currentStopLoss!.Value - tolerance;
            }

            if (!canModify)
                return TrailingStopDecision.NoAction;

            return new TrailingStopDecision(true, reachedTier, profitPerLot, targetLockPerLot, targetStopLoss);
        }

        /// <summary>
        /// 判断数值是否为大于 0 的有限浮点数。
        /// </summary>
        /// <param name="value">待检测数值。</param>
        /// <returns>大于 0 且为有限数值时返回 true。</returns>
        private static bool IsPositiveFinite(double value)
        {
            return value > 0.0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}

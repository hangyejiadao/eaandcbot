using System;

namespace PinbarOnnxBot.Core.Live
{
    /// <summary>提供不依赖 cTrader API 的 LIVE1 授权与账户风控判断。</summary>
    public static class PinbarLiveRiskGate
    {
        /// <summary>LIVE1 用户必须精确输入的 No-Go 风险确认口令。</summary>
        public const string RequiredAcknowledgement = "PINBAR-LIVE1-NOGO-ACK";

        /// <summary>判断订单执行开关和风险确认口令是否同时有效。</summary>
        /// <param name="executionEnabled">用户是否显式启用订单执行。</param>
        /// <param name="acknowledgement">用户输入的风险确认口令。</param>
        /// <returns>两项均满足时返回 true。</returns>
        public static bool IsExecutionAuthorized(bool executionEnabled, string acknowledgement)
        {
            return executionEnabled
                && string.Equals(acknowledgement, RequiredAcknowledgement, StringComparison.Ordinal);
        }

        /// <summary>判断日内已实现亏损、权益亏损或连续亏损是否阻止新开仓。</summary>
        /// <param name="dayStartEquity">UTC 日起始权益。</param>
        /// <param name="currentEquity">当前账户权益。</param>
        /// <param name="realizedLossToday">本策略今日亏损交易绝对值合计。</param>
        /// <param name="realizedLossLimitPercent">日内已实现亏损百分比上限。</param>
        /// <param name="equityLossLimitPercent">日内账户权益亏损百分比上限。</param>
        /// <param name="consecutiveLosses">本策略当前连续亏损笔数。</param>
        /// <param name="maximumConsecutiveLosses">允许的最大连续亏损笔数。</param>
        /// <returns>任一保护条件触发时返回 true。</returns>
        public static bool IsDailyRiskBlocked(
            double dayStartEquity,
            double currentEquity,
            double realizedLossToday,
            double realizedLossLimitPercent,
            double equityLossLimitPercent,
            int consecutiveLosses,
            int maximumConsecutiveLosses)
        {
            if (!IsFinitePositive(dayStartEquity)
                || !IsFinitePositive(currentEquity)
                || realizedLossToday < 0
                || realizedLossLimitPercent <= 0
                || equityLossLimitPercent <= 0
                || consecutiveLosses < 0
                || maximumConsecutiveLosses <= 0)
                return true;

            var realizedLimit = dayStartEquity * realizedLossLimitPercent / 100.0;
            var equityLimit = dayStartEquity * equityLossLimitPercent / 100.0;
            return realizedLossToday >= realizedLimit
                || dayStartEquity - currentEquity >= equityLimit
                || consecutiveLosses >= maximumConsecutiveLosses;
        }

        /// <summary>判断当前和预计保证金条件是否允许新开仓。</summary>
        /// <param name="marginLevel">当前保证金水平；无持仓时可为空。</param>
        /// <param name="minimumMarginLevel">允许开仓的最低保证金水平。</param>
        /// <param name="estimatedMargin">新仓预计保证金。</param>
        /// <param name="freeMargin">当前可用保证金。</param>
        /// <param name="maximumFreeMarginUsagePercent">新仓最多使用的可用保证金百分比。</param>
        /// <returns>全部保证金条件满足时返回 true。</returns>
        public static bool IsMarginAccepted(
            double? marginLevel,
            double minimumMarginLevel,
            double estimatedMargin,
            double freeMargin,
            double maximumFreeMarginUsagePercent)
        {
            if (marginLevel.HasValue && (!IsFinitePositive(marginLevel.Value) || marginLevel.Value < minimumMarginLevel))
                return false;
            if (!IsFinitePositive(minimumMarginLevel)
                || !IsFinitePositive(estimatedMargin)
                || !IsFinitePositive(freeMargin)
                || maximumFreeMarginUsagePercent <= 0
                || maximumFreeMarginUsagePercent > 100)
                return false;

            return estimatedMargin <= freeMargin * maximumFreeMarginUsagePercent / 100.0;
        }

        /// <summary>判断 LIVE1 参数组合是否落在硬上限内。</summary>
        /// <param name="riskPercent">单笔风险百分比。</param>
        /// <param name="maximumSpreadPips">最大点差。</param>
        /// <param name="realizedLossLimitPercent">日内已实现亏损百分比。</param>
        /// <param name="equityLossLimitPercent">日内权益亏损百分比。</param>
        /// <param name="maximumConsecutiveLosses">最大连续亏损笔数。</param>
        /// <param name="minimumMarginLevel">最低保证金水平。</param>
        /// <returns>全部参数符合 LIVE1 合同时返回 true。</returns>
        public static bool AreParametersValid(
            double riskPercent,
            double maximumSpreadPips,
            double realizedLossLimitPercent,
            double equityLossLimitPercent,
            int maximumConsecutiveLosses,
            double minimumMarginLevel)
        {
            return riskPercent >= 0.01 && riskPercent <= 0.25
                && maximumSpreadPips >= 0.1 && maximumSpreadPips <= 5.0
                && realizedLossLimitPercent >= riskPercent && realizedLossLimitPercent <= 1.0
                && equityLossLimitPercent >= realizedLossLimitPercent && equityLossLimitPercent <= 1.5
                && maximumConsecutiveLosses >= 1 && maximumConsecutiveLosses <= 3
                && minimumMarginLevel >= 300.0;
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

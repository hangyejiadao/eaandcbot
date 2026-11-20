namespace InsideBarMachineLearning.Core.Backtesting
{
    /// <summary>定义 pattern-v1 和 risk-v1 规则基线回测参数。</summary>
    public sealed class BaselineBacktestSettings
    {
        /// <summary>创建规则基线回测参数。</summary>
        /// <param name="pipSize">品种一个 pip 对应的价格大小。</param>
        /// <param name="atrPeriod">Wilder ATR 周期。</param>
        /// <param name="breakoutBufferAtr">突破缓冲 ATR 倍数。</param>
        /// <param name="stopBufferAtr">止损缓冲 ATR 倍数。</param>
        /// <param name="validBars">孕线事件最大等待 K 线数量。</param>
        /// <param name="rewardRisk">固定毛目标盈亏比。</param>
        /// <param name="maxHoldingBars">最大持仓 K 线数量。</param>
        /// <param name="fixedRoundTripCostPips">佣金和滑点折算的固定往返成本。</param>
        /// <param name="maxSpreadPips">允许入场的绝对最大点差。</param>
        /// <param name="maxSpreadOfTargetPercent">点差占毛目标距离的最大百分比。</param>
        /// <param name="minimumNetRewardRisk">扣除成本后的最低盈亏比。</param>
        public BaselineBacktestSettings(
            double pipSize,
            int atrPeriod,
            double breakoutBufferAtr,
            double stopBufferAtr,
            int validBars,
            double rewardRisk,
            int maxHoldingBars,
            double fixedRoundTripCostPips,
            double maxSpreadPips,
            double maxSpreadOfTargetPercent,
            double minimumNetRewardRisk)
        {
            PipSize = pipSize;
            AtrPeriod = atrPeriod;
            BreakoutBufferAtr = breakoutBufferAtr;
            StopBufferAtr = stopBufferAtr;
            ValidBars = validBars;
            RewardRisk = rewardRisk;
            MaxHoldingBars = maxHoldingBars;
            FixedRoundTripCostPips = fixedRoundTripCostPips;
            MaxSpreadPips = maxSpreadPips;
            MaxSpreadOfTargetPercent = maxSpreadOfTargetPercent;
            MinimumNetRewardRisk = minimumNetRewardRisk;
        }

        /// <summary>一个 pip 对应的价格大小。</summary>
        public double PipSize { get; }

        /// <summary>Wilder ATR 周期。</summary>
        public int AtrPeriod { get; }

        /// <summary>突破缓冲 ATR 倍数。</summary>
        public double BreakoutBufferAtr { get; }

        /// <summary>止损缓冲 ATR 倍数。</summary>
        public double StopBufferAtr { get; }

        /// <summary>孕线事件最大等待 K 线数量。</summary>
        public int ValidBars { get; }

        /// <summary>固定毛目标盈亏比。</summary>
        public double RewardRisk { get; }

        /// <summary>最大持仓 K 线数量。</summary>
        public int MaxHoldingBars { get; }

        /// <summary>佣金和滑点折算的固定往返成本。</summary>
        public double FixedRoundTripCostPips { get; }

        /// <summary>允许入场的绝对最大点差。</summary>
        public double MaxSpreadPips { get; }

        /// <summary>点差占毛目标距离的最大百分比。</summary>
        public double MaxSpreadOfTargetPercent { get; }

        /// <summary>扣除成本后的最低盈亏比。</summary>
        public double MinimumNetRewardRisk { get; }

        /// <summary>创建 EURUSD H1 的 risk-v1 默认设置。</summary>
        /// <returns>冻结的规则基线设置。</returns>
        public static BaselineBacktestSettings CreateEurUsdH1RiskV1()
        {
            return new BaselineBacktestSettings(
                0.0001,
                14,
                0.05,
                0.05,
                5,
                1.5,
                10,
                0.9,
                2.0,
                10.0,
                1.0);
        }

        /// <summary>创建 cTrader GOLD H1 的 risk-gold-v1 保守默认设置。</summary>
        /// <returns>使用 0.01 pip size 和黄金成本边界的规则基线设置。</returns>
        public static BaselineBacktestSettings CreateGoldH1RiskV1()
        {
            return new BaselineBacktestSettings(
                0.01,
                14,
                0.05,
                0.05,
                5,
                1.5,
                10,
                20.0,
                150.0,
                10.0,
                1.0);
        }
    }
}

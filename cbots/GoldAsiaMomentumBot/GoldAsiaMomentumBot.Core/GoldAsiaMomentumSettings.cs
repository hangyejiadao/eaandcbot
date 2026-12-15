using System;

namespace GoldAsiaMomentumBot.Core
{
    /// <summary>
    /// <see cref="GoldAsiaMomentumEngine"/> 与执行风控层的全量配置模型，提供第 15–18 轮参数高原中心默认参数。
    /// 默认推荐运行周期：Minute30 (M30)。
    /// </summary>
    public sealed class GoldAsiaMomentumSettings
    {
        /// <summary>亚盘观测起点小时（UTC 00:00 开盘）。</summary>
        public int AsiaStartHourUtc { get; set; } = 0;

        /// <summary>亚盘观测截止小时（UTC，含该小时内所有 M30 收盘；默认 6 即 00:00–07:00 UTC）。</summary>
        public int AsiaEndHourUtc { get; set; } = 6;

        /// <summary>触发入场评估的 M30 K 线小时（UTC；默认 7 即 07:00–07:30 K 线收盘、07:30 UTC 入场）。</summary>
        public int EntrySignalHourUtc { get; set; } = 7;

        /// <summary>允许顺势延续开仓的最小亚盘净涨跌幅绝对值（基点 bps），默认 25.0。</summary>
        public double MinAsiaReturnBps { get; set; } = 25.0;

        /// <summary>M30 Wilder ATR 计算周期（根数），默认 14。</summary>
        public int M30AtrPeriod { get; set; } = 14;

        /// <summary>是否启用 1 小时 ATR 波动率门控，默认开启。</summary>
        public bool EnableH1VolGate { get; set; } = true;

        /// <summary>1 小时 Wilder ATR 周期（根数），默认 14。</summary>
        public int H1AtrPeriod { get; set; } = 14;

        /// <summary>允许入场的 1 小时最小 ATR 波动率（基点 bps），默认 28.0。</summary>
        public double MinH1AtrBps { get; set; } = 28.0;

        /// <summary>是否额外启用 1 小时 EMA 趋势同向过滤，默认关闭（设为 true 可进一步精选但交易次数减半）。</summary>
        public bool EnableH1TrendFilter { get; set; } = false;

        /// <summary>1 小时趋势快线 EMA 周期（根数），默认 20。</summary>
        public int H1FastEmaPeriod { get; set; } = 20;

        /// <summary>1 小时趋势慢线 EMA 周期（根数），默认 50。</summary>
        public int H1SlowEmaPeriod { get; set; } = 50;

        /// <summary>止损相对 M30 ATR 的倍数，默认 2.0。</summary>
        public double StopLossAtrMult { get; set; } = 2.0;

        /// <summary>止盈相对 M30 ATR 的倍数，默认 2.5。</summary>
        public double TakeProfitAtrMult { get; set; } = 2.5;

        /// <summary>欧盘尾盘强制平仓小时（UTC；默认 16 即 16:00–16:30 K 线收盘时强平）。</summary>
        public int EodExitHourUtc { get; set; } = 16;

        /// <summary>最大持仓 M30 K 线根数，默认 24（12 小时）。</summary>
        public int MaxHoldBars { get; set; } = 24;

        /// <summary>每笔下单承担的账户净值风险百分比（%），默认 0.50%。</summary>
        public double RiskPerTradePercent { get; set; } = 0.50;

        /// <summary>最大允许实时点差（pip），默认 6.5。</summary>
        public double MaxSpreadPips { get; set; } = 6.5;

        /// <summary>同品种同时持有最大仓位数，默认 1。</summary>
        public int MaxPositions { get; set; } = 1;

        /// <summary>单日最大亏损占日初权益百分比上限（%），默认 2.5%。</summary>
        public double DailyMaxLossPercent { get; set; } = 2.5;

        /// <summary>触发当日保护停止的最大连亏笔数，默认 4。</summary>
        public int MaxConsecutiveLosses { get; set; } = 4;

        /// <summary>允许开新仓的最低账户保证金水平（%），默认 200.0。</summary>
        public double MinMarginLevelPercent { get; set; } = 200.0;

        /// <summary>触发执行器锁定的连续下单失败次数上限，默认 3。</summary>
        public int MaxConsecutiveTradeErrors { get; set; } = 3;

        /// <summary>是否允许发送实际市价单，默认开启。</summary>
        public bool EnableTrading { get; set; } = true;

        /// <summary>策略持仓与历史隔离标签。</summary>
        public string Label { get; set; } = "EAHubs.GoldAsiaMomentum.v1";

        /// <summary>
        /// 校验配置参数的数值边界与时段逻辑一致性。
        /// </summary>
        /// <param name="errorMessage">不合法时返回具体错误描述。</param>
        /// <returns>全部通过返回 true，否则返回 false。</returns>
        public bool Validate(out string errorMessage)
        {
            if (AsiaStartHourUtc < 0 || AsiaStartHourUtc > 22)
            {
                errorMessage = "AsiaStartHourUtc 必须在 0..22 之间。";
                return false;
            }
            if (AsiaEndHourUtc < AsiaStartHourUtc || AsiaEndHourUtc > 22)
            {
                errorMessage = "AsiaEndHourUtc 必须不小于 AsiaStartHourUtc 且不超过 22。";
                return false;
            }
            if (EntrySignalHourUtc <= AsiaEndHourUtc || EntrySignalHourUtc > 22)
            {
                errorMessage = "EntrySignalHourUtc 必须严格大于 AsiaEndHourUtc 且不超过 22。";
                return false;
            }
            if (EodExitHourUtc <= EntrySignalHourUtc || EodExitHourUtc > 23)
            {
                errorMessage = "EodExitHourUtc 必须严格大于 EntrySignalHourUtc 且不超过 23。";
                return false;
            }
            if (!IsFinitePositive(MinAsiaReturnBps) || MinAsiaReturnBps > 500.0)
            {
                errorMessage = "MinAsiaReturnBps 必须在 (0, 500] 基点范围内。";
                return false;
            }
            if (M30AtrPeriod < 2 || H1AtrPeriod < 2)
            {
                errorMessage = "M30AtrPeriod 与 H1AtrPeriod 必须至少为 2。";
                return false;
            }
            if (H1FastEmaPeriod < 2 || H1SlowEmaPeriod <= H1FastEmaPeriod)
            {
                errorMessage = "H1FastEmaPeriod 必须 >= 2 且严格小于 H1SlowEmaPeriod。";
                return false;
            }
            if (double.IsNaN(MinH1AtrBps) || double.IsInfinity(MinH1AtrBps) || MinH1AtrBps < 0.0 || MinH1AtrBps > 500.0)
            {
                errorMessage = "MinH1AtrBps 必须在 [0, 500] 基点范围内。";
                return false;
            }
            if (!IsFinitePositive(StopLossAtrMult) || !IsFinitePositive(TakeProfitAtrMult))
            {
                errorMessage = "StopLossAtrMult 与 TakeProfitAtrMult 必须大于 0。";
                return false;
            }
            if (MaxHoldBars < 1)
            {
                errorMessage = "MaxHoldBars 必须至少为 1。";
                return false;
            }
            if (!IsFinitePositive(RiskPerTradePercent) || RiskPerTradePercent > 5.0)
            {
                errorMessage = "RiskPerTradePercent 必须在 (0, 5.0]% 合理区间内。";
                return false;
            }
            if (!IsFinitePositive(MaxSpreadPips))
            {
                errorMessage = "MaxSpreadPips 必须大于 0。";
                return false;
            }
            if (MaxPositions < 1 || MaxPositions > 5)
            {
                errorMessage = "MaxPositions 必须在 1..5 之间。";
                return false;
            }
            if (!IsFinitePositive(DailyMaxLossPercent) || DailyMaxLossPercent > 50.0)
            {
                errorMessage = "DailyMaxLossPercent 必须在 (0, 50]% 范围内。";
                return false;
            }
            if (MaxConsecutiveLosses < 1 || MaxConsecutiveTradeErrors < 1)
            {
                errorMessage = "MaxConsecutiveLosses 与 MaxConsecutiveTradeErrors 必须至少为 1。";
                return false;
            }
            if (string.IsNullOrWhiteSpace(Label))
            {
                errorMessage = "BotLabel 不能为空。";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// 检查浮点数是否为有限正数。
        /// </summary>
        /// <param name="value">待检测数值。</param>
        /// <returns>有限正数返回 true。</returns>
        private static bool IsFinitePositive(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0.0;
        }
    }
}

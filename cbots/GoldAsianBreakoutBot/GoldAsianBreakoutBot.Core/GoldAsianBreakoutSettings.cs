using System;

namespace GoldAsianBreakoutBot.Core
{
    /// <summary>
    /// 黄金亚盘箱体突破策略不可变配置对象。
    /// 包含经过样本内外与跨周期高原检验的默认参数；使用前必须调用 <see cref="Validate"/>。
    /// </summary>
    public sealed class GoldAsianBreakoutSettings
    {
        /// <summary>默认策略持仓隔离标签。</summary>
        public const string DefaultBotLabel = "EAHubs.GoldAsianBreakout.v1";

        /// <summary>亚盘箱体统计起始小时（UTC，含），默认 0。</summary>
        public int BoxStartHourUtc { get; init; } = 0;

        /// <summary>亚盘箱体统计结束小时（UTC，含），默认 5（覆盖 00:00–05:59 UTC）。</summary>
        public int BoxEndHourUtc { get; init; } = 5;

        /// <summary>突破入场起始小时（UTC，含），默认 6。</summary>
        public int EntryStartHourUtc { get; init; } = 6;

        /// <summary>突破入场结束小时（UTC，含），默认 15（覆盖 06:00–15:59 UTC）。</summary>
        public int EntryEndHourUtc { get; init; } = 15;

        /// <summary>是否启用日内定时强平，默认开启。</summary>
        public bool EnableEodClose { get; init; } = true;

        /// <summary>日内强平小时（UTC，含），默认 16（16:00 UTC 触发平仓）。</summary>
        public int EodCloseHourUtc { get; init; } = 16;

        /// <summary>允许交易的最小亚盘箱体振幅（基点 bps），默认 18.0。</summary>
        public double MinBoxRangeBps { get; init; } = 18.0;

        /// <summary>允许交易的最大亚盘箱体振幅（基点 bps），默认 220.0。</summary>
        public double MaxBoxRangeBps { get; init; } = 220.0;

        /// <summary>是否启用 1 小时 ATR 百分比波动率门控，默认开启。</summary>
        public bool EnableH1VolGate { get; init; } = true;

        /// <summary>1 小时 Wilder ATR 计算周期（单位：H1 K 线根数），默认 14。</summary>
        public int H1AtrPeriod { get; init; } = 14;

        /// <summary>允许触发突破的 1 小时最小 ATR 波动率（基点 bps），默认 28.0。</summary>
        public double MinH1AtrBps { get; init; } = 28.0;

        /// <summary>初始止损占亚盘箱体振幅的倍数，默认 0.65。</summary>
        public double StopLossBoxRatio { get; init; } = 0.65;

        /// <summary>初始止盈占亚盘箱体振幅的倍数，默认 1.15。</summary>
        public double TakeProfitBoxRatio { get; init; } = 1.15;

        /// <summary>每个自然日最多开仓次数（含单方向），默认 1。</summary>
        public int MaxTradesPerDay { get; init; } = 1;

        /// <summary>是否允许发送实际市价单，默认开启（回测与模拟盘即插即用）。</summary>
        public bool EnableTrading { get; init; } = true;

        /// <summary>单笔交易承担的账户权益风险百分比，默认 0.50%。</summary>
        public double RiskPerTradePercent { get; init; } = 0.50;

        /// <summary>本策略在同一品种上允许同时持有的最大持仓笔数，默认 1。</summary>
        public int MaxPositions { get; init; } = 1;

        /// <summary>允许开仓的绝对最大实时点差（单位：pip），默认 6.5。</summary>
        public double MaxSpreadPips { get; init; } = 6.5;

        /// <summary>单日最大已实现亏损占账户日初权益百分比上限，默认 2.0%。</summary>
        public double DailyMaxLossPercent { get; init; } = 2.0;

        /// <summary>触发当日停盘保护的最大连续亏损笔数，默认 4。</summary>
        public int MaxConsecutiveLosses { get; init; } = 4;

        /// <summary>已有保证金占用时允许开仓的最低保证金水平百分比，默认 200.0%。</summary>
        public double MinMarginLevelPercent { get; init; } = 200.0;

        /// <summary>触发保护模式前允许的连续下单错误次数，默认 3。</summary>
        public int MaxConsecutiveTradeErrors { get; init; } = 3;

        /// <summary>策略订单与持仓隔离标签。</summary>
        public string Label { get; init; } = DefaultBotLabel;

        /// <summary>
        /// 校验全部参数边界与跨字段逻辑一致性。
        /// </summary>
        /// <param name="errorMessage">校验失败时返回可读错误描述，成功时为空字符串。</param>
        /// <returns>所有参数均合法时返回 true，否则返回 false。</returns>
        public bool Validate(out string errorMessage)
        {
            if (BoxStartHourUtc < 0 || BoxStartHourUtc > 23 || BoxEndHourUtc < 0 || BoxEndHourUtc > 23)
            {
                errorMessage = "亚盘箱体起止小时必须在 0 到 23 之间。";
                return false;
            }
            if (BoxStartHourUtc > BoxEndHourUtc)
            {
                errorMessage = "亚盘箱体开始小时不能大于结束小时。";
                return false;
            }
            if (EntryStartHourUtc < 0 || EntryStartHourUtc > 23 || EntryEndHourUtc < 0 || EntryEndHourUtc > 23)
            {
                errorMessage = "突破入场起止小时必须在 0 到 23 之间。";
                return false;
            }
            if (EntryStartHourUtc <= BoxEndHourUtc)
            {
                errorMessage = "突破入场开始小时必须严格大于亚盘箱体结束小时，避免箱体未封闭即入场。";
                return false;
            }
            if (EntryStartHourUtc > EntryEndHourUtc)
            {
                errorMessage = "突破入场开始小时不能大于结束小时。";
                return false;
            }
            if (EodCloseHourUtc < 0 || EodCloseHourUtc > 23)
            {
                errorMessage = "日内强平小时必须在 0 到 23 之间。";
                return false;
            }
            if (EnableEodClose && EodCloseHourUtc <= EntryEndHourUtc)
            {
                errorMessage = "启用日内定时强平时，强平小时必须大于突破入场结束小时。";
                return false;
            }
            if (!IsFinitePositive(MinBoxRangeBps) || !IsFinitePositive(MaxBoxRangeBps) || MinBoxRangeBps >= MaxBoxRangeBps)
            {
                errorMessage = "箱体振幅上下限必须为正有限数，且最小振幅必须小于最大振幅。";
                return false;
            }
            if (H1AtrPeriod < 2 || H1AtrPeriod > 200)
            {
                errorMessage = "1H ATR 周期必须在 2 到 200 之间。";
                return false;
            }
            if (double.IsNaN(MinH1AtrBps) || double.IsInfinity(MinH1AtrBps) || MinH1AtrBps < 0.0)
            {
                errorMessage = "1H 最小 ATR 波动率不能为负数或非有限数。";
                return false;
            }
            if (!IsFinitePositive(StopLossBoxRatio) || StopLossBoxRatio > 5.0 ||
                !IsFinitePositive(TakeProfitBoxRatio) || TakeProfitBoxRatio > 10.0)
            {
                errorMessage = "止损与止盈箱体倍数必须为合理的正有限数。";
                return false;
            }
            if (MaxTradesPerDay < 1 || MaxTradesPerDay > 5)
            {
                errorMessage = "每日最大开仓次数必须在 1 到 5 之间。";
                return false;
            }
            if (!IsFinitePositive(RiskPerTradePercent) || RiskPerTradePercent > 2.0)
            {
                errorMessage = "单笔风险百分比必须在 (0, 2.0%] 范围内。";
                return false;
            }
            if (MaxPositions < 1 || MaxPositions > 3)
            {
                errorMessage = "最大同时持仓数必须在 1 到 3 之间。";
                return false;
            }
            if (!IsFinitePositive(MaxSpreadPips) || MaxSpreadPips > 200.0)
            {
                errorMessage = "最大点差(pip)必须在 (0, 200] 范围内。";
                return false;
            }
            if (!IsFinitePositive(DailyMaxLossPercent) || DailyMaxLossPercent > 20.0)
            {
                errorMessage = "单日最大亏损百分比必须在 (0, 20%] 范围内。";
                return false;
            }
            if (MaxConsecutiveLosses < 1 || MaxConsecutiveLosses > 50)
            {
                errorMessage = "最大连续亏损笔数必须在 1 到 50 之间。";
                return false;
            }
            if (double.IsNaN(MinMarginLevelPercent) || double.IsInfinity(MinMarginLevelPercent) || MinMarginLevelPercent < 0.0)
            {
                errorMessage = "最低保证金水平百分比不能为负数。";
                return false;
            }
            if (MaxConsecutiveTradeErrors < 1 || MaxConsecutiveTradeErrors > 50)
            {
                errorMessage = "最大连续交易错误数必须在 1 到 50 之间。";
                return false;
            }
            if (string.IsNullOrWhiteSpace(Label))
            {
                errorMessage = "策略持仓标签不能为空。";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// 判断数值是否为大于 0 的有限浮点数。
        /// </summary>
        /// <param name="value">待检测数值。</param>
        /// <returns>若大于 0 且为有限浮点数则返回 true。</returns>
        private static bool IsFinitePositive(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0.0;
        }
    }
}

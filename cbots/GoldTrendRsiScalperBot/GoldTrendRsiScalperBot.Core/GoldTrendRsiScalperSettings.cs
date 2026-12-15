using System;

namespace GoldTrendRsiScalperBot.Core
{
    /// <summary>
    /// 黄金 M5 顺 H1 趋势回调 RSI(5) 剥头皮策略配置对象。
    /// 默认参数来自第 12–14 轮黄金 M5 参数高原中心与 M1 逐分钟路径验证结果；使用前必须调用 <see cref="Validate"/>。
    /// </summary>
    public sealed class GoldTrendRsiScalperSettings
    {
        /// <summary>默认策略持仓隔离标签。</summary>
        public const string DefaultBotLabel = "EAHubs.GoldTrendRsiScalper.v1";

        /// <summary>M5 短周期 RSI 计算周期（根数），默认 5。</summary>
        public int RsiPeriod { get; init; } = 5;

        /// <summary>RSI 超卖阈值（H1 多头趋势下 RSI &lt;= 该值做多），默认 17.0。</summary>
        public double OversoldLevel { get; init; } = 17.0;

        /// <summary>RSI 超买阈值（H1 空头趋势下 RSI &gt;= 该值做空），默认 83.0。</summary>
        public double OverboughtLevel { get; init; } = 83.0;

        /// <summary>M5 Wilder ATR 计算周期（根数），默认 14。</summary>
        public int M5AtrPeriod { get; init; } = 14;

        /// <summary>H1 趋势快线 EMA 周期，默认 20。</summary>
        public int H1FastEmaPeriod { get; init; } = 20;

        /// <summary>H1 趋势慢线 EMA 周期，默认 50。</summary>
        public int H1SlowEmaPeriod { get; init; } = 50;

        /// <summary>是否启用 H1 ATR 波动率门控，默认开启。</summary>
        public bool EnableH1VolGate { get; init; } = true;

        /// <summary>H1 Wilder ATR 计算周期，默认 14。</summary>
        public int H1AtrPeriod { get; init; } = 14;

        /// <summary>H1 ATR 最小波动率门槛（bps），默认 25.0。</summary>
        public double MinH1AtrBps { get; init; } = 25.0;

        /// <summary>第一高流动性时段开始小时（UTC，含），默认 9（伦敦早盘反抽）。</summary>
        public int Session1StartHourUtc { get; init; } = 9;

        /// <summary>第一高流动性时段结束小时（UTC，含），默认 11。</summary>
        public int Session1EndHourUtc { get; init; } = 11;

        /// <summary>第二高流动性时段开始小时（UTC，含），默认 14（美盘中段反抽）。</summary>
        public int Session2StartHourUtc { get; init; } = 14;

        /// <summary>第二高流动性时段结束小时（UTC，含），默认 16。</summary>
        public int Session2EndHourUtc { get; init; } = 16;

        /// <summary>初始止损相对 M5 ATR 的倍数，默认 2.5。</summary>
        public double StopLossAtrMult { get; init; } = 2.5;

        /// <summary>初始止盈相对 M5 ATR 的倍数，默认 1.5。</summary>
        public double TakeProfitAtrMult { get; init; } = 1.5;

        /// <summary>最大持仓 M5 K 线数（时间止损，默认 6 根 = 30 分钟）。</summary>
        public int MaxHoldBars { get; init; } = 6;

        /// <summary>平仓后冷却 K 线根数，默认 1。</summary>
        public int CooldownBars { get; init; } = 1;

        /// <summary>是否允许发送实际市价单，默认开启。</summary>
        public bool EnableTrading { get; init; } = true;

        /// <summary>单笔风险占账户净值百分比（%），默认 0.50%。</summary>
        public double RiskPerTradePercent { get; init; } = 0.50;

        /// <summary>最大同时持仓数（笔），默认 1。</summary>
        public int MaxPositions { get; init; } = 1;

        /// <summary>允许开仓的绝对最大点差（pip），默认 6.5。</summary>
        public double MaxSpreadPips { get; init; } = 6.5;

        /// <summary>单日最大亏损占日初权益百分比上限（%），默认 2.0%。</summary>
        public double DailyMaxLossPercent { get; init; } = 2.0;

        /// <summary>触发当日停盘保护的最大连续亏损笔数，默认 4。</summary>
        public int MaxConsecutiveLosses { get; init; } = 4;

        /// <summary>最低保证金水平百分比（%），默认 200.0%。</summary>
        public double MinMarginLevelPercent { get; init; } = 200.0;

        /// <summary>最大连续交易错误次数，默认 3。</summary>
        public int MaxConsecutiveTradeErrors { get; init; } = 3;

        /// <summary>策略订单与持仓隔离标签。</summary>
        public string Label { get; init; } = DefaultBotLabel;

        /// <summary>
        /// 校验全部参数边界与跨字段一致性。
        /// </summary>
        /// <param name="errorMessage">校验失败时输出错误说明。</param>
        /// <returns>合法时返回 true。</returns>
        public bool Validate(out string errorMessage)
        {
            if (RsiPeriod < 2 || RsiPeriod > 50)
            {
                errorMessage = "RSI 周期必须在 2 到 50 之间。";
                return false;
            }
            if (!IsFinitePositive(OversoldLevel) || OversoldLevel >= 50.0 ||
                !IsFinitePositive(OverboughtLevel) || OverboughtLevel <= 50.0 ||
                OverboughtLevel >= 100.0 || OversoldLevel >= OverboughtLevel)
            {
                errorMessage = "RSI 超买超卖阈值必须满足 0 < 超卖 < 50 < 超买 < 100。";
                return false;
            }
            if (M5AtrPeriod < 2 || M5AtrPeriod > 200 || H1AtrPeriod < 2 || H1AtrPeriod > 200)
            {
                errorMessage = "M5/H1 ATR 周期必须在 2 到 200 之间。";
                return false;
            }
            if (H1FastEmaPeriod < 2 || H1SlowEmaPeriod <= H1FastEmaPeriod || H1SlowEmaPeriod > 500)
            {
                errorMessage = "H1 EMA 周期必须满足 2 <= 快线 < 慢线 <= 500。";
                return false;
            }
            if (double.IsNaN(MinH1AtrBps) || double.IsInfinity(MinH1AtrBps) || MinH1AtrBps < 0.0)
            {
                errorMessage = "H1 最小 ATR 波动率不能为负。";
                return false;
            }
            if (!IsValidHourRange(Session1StartHourUtc, Session1EndHourUtc) ||
                !IsValidHourRange(Session2StartHourUtc, Session2EndHourUtc))
            {
                errorMessage = "交易时段起止小时必须在 0 到 23 之间且开始不大于结束。";
                return false;
            }
            if (!IsFinitePositive(StopLossAtrMult) || StopLossAtrMult > 10.0 ||
                !IsFinitePositive(TakeProfitAtrMult) || TakeProfitAtrMult > 10.0)
            {
                errorMessage = "止损与止盈 ATR 倍数必须在 (0, 10] 范围内。";
                return false;
            }
            if (MaxHoldBars < 1 || MaxHoldBars > 120 || CooldownBars < 0 || CooldownBars > 50)
            {
                errorMessage = "最大持仓 K 线数与冷却 K 线数超出合法范围。";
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
                errorMessage = "最大点差必须在 (0, 200] pip 范围内。";
                return false;
            }
            if (!IsFinitePositive(DailyMaxLossPercent) || DailyMaxLossPercent > 20.0)
            {
                errorMessage = "单日最大亏损百分比必须在 (0, 20%] 范围内。";
                return false;
            }
            if (MaxConsecutiveLosses < 1 || MaxConsecutiveLosses > 50 ||
                MaxConsecutiveTradeErrors < 1 || MaxConsecutiveTradeErrors > 50)
            {
                errorMessage = "最大连亏或连续错误阈值超出范围。";
                return false;
            }
            if (double.IsNaN(MinMarginLevelPercent) || double.IsInfinity(MinMarginLevelPercent) || MinMarginLevelPercent < 0.0)
            {
                errorMessage = "最低保证金水平不能为负。";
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
        /// 校验小时起止范围合法性。
        /// </summary>
        /// <param name="startHour">起始小时。</param>
        /// <param name="endHour">结束小时。</param>
        /// <returns>在 [0,23] 且 startHour &lt;= endHour 时返回 true。</returns>
        private static bool IsValidHourRange(int startHour, int endHour)
        {
            return startHour >= 0 && startHour <= 23 && endHour >= 0 && endHour <= 23 && startHour <= endHour;
        }

        /// <summary>
        /// 判断浮点数是否为大于 0 的有限值。
        /// </summary>
        /// <param name="value">待检测数值。</param>
        /// <returns>大于 0 且有限时返回 true。</returns>
        private static bool IsFinitePositive(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0.0;
        }
    }
}

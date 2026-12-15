using cAlgo.API;
using GoldTrendRsiScalperBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// <see cref="GoldTrendRsiScalperBot"/> 的 cTrader 可视化与 CLI 参数声明分部类。
    /// 默认参数来自第 12–14 轮黄金 M5 参数高原与 M1 逐分钟路径验证中心值。
    /// </summary>
    public sealed partial class GoldTrendRsiScalperBot
    {
        /// <summary>M5 短周期 RSI 计算周期（根数），默认 5。</summary>
        [Parameter("M5 RSI周期(根)", DefaultValue = 5, MinValue = 2, MaxValue = 50, Group = "信号参数")]
        public int RsiPeriod { get; set; }

        /// <summary>RSI 超卖做多阈值（H1 多头趋势下触发），默认 17.0。</summary>
        [Parameter("RSI 超卖阈值", DefaultValue = 17.0, MinValue = 1.0, MaxValue = 49.0, Step = 1.0, Group = "信号参数")]
        public double OversoldLevel { get; set; }

        /// <summary>RSI 超买做空阈值（H1 空头趋势下触发），默认 83.0。</summary>
        [Parameter("RSI 超买阈值", DefaultValue = 83.0, MinValue = 51.0, MaxValue = 99.0, Step = 1.0, Group = "信号参数")]
        public double OverboughtLevel { get; set; }

        /// <summary>M5 Wilder ATR 周期（根数），用于止盈止损自适应缩放，默认 14。</summary>
        [Parameter("M5 ATR周期(根)", DefaultValue = 14, MinValue = 2, MaxValue = 200, Group = "信号参数")]
        public int M5AtrPeriod { get; set; }

        /// <summary>1 小时趋势快线 EMA 周期（根数），默认 20。</summary>
        [Parameter("1H快线EMA周期(根)", DefaultValue = 20, MinValue = 2, MaxValue = 200, Group = "趋势与波动率过滤")]
        public int H1FastEmaPeriod { get; set; }

        /// <summary>1 小时趋势慢线 EMA 周期（根数），默认 50。</summary>
        [Parameter("1H慢线EMA周期(根)", DefaultValue = 50, MinValue = 5, MaxValue = 500, Group = "趋势与波动率过滤")]
        public int H1SlowEmaPeriod { get; set; }

        /// <summary>是否启用 1 小时 ATR 波动率门控，默认开启。</summary>
        [Parameter("启用1H波动率门控", DefaultValue = true, Group = "趋势与波动率过滤")]
        public bool EnableH1VolGate { get; set; }

        /// <summary>1 小时 Wilder ATR 周期（根数），默认 14。</summary>
        [Parameter("1H ATR周期(根)", DefaultValue = 14, MinValue = 2, MaxValue = 200, Group = "趋势与波动率过滤")]
        public int H1AtrPeriod { get; set; }

        /// <summary>允许触发剥头皮的 1 小时最小 ATR 波动率（基点 bps），默认 25.0。</summary>
        [Parameter("1H最小ATR波动率(基点)", DefaultValue = 25.0, MinValue = 0.0, MaxValue = 200.0, Step = 1.0, Group = "趋势与波动率过滤")]
        public double MinH1AtrBps { get; set; }

        /// <summary>第一高流动性时段起始小时（UTC，含），默认 9（伦敦早盘反抽）。</summary>
        [Parameter("时段1开始小时(UTC)", DefaultValue = 9, MinValue = 0, MaxValue = 23, Group = "交易时段")]
        public int Session1StartHourUtc { get; set; }

        /// <summary>第一高流动性时段结束小时（UTC，含），默认 11。</summary>
        [Parameter("时段1结束小时(UTC)", DefaultValue = 11, MinValue = 0, MaxValue = 23, Group = "交易时段")]
        public int Session1EndHourUtc { get; set; }

        /// <summary>第二高流动性时段起始小时（UTC，含），默认 14（美盘中段反抽）。</summary>
        [Parameter("时段2开始小时(UTC)", DefaultValue = 14, MinValue = 0, MaxValue = 23, Group = "交易时段")]
        public int Session2StartHourUtc { get; set; }

        /// <summary>第二高流动性时段结束小时（UTC，含），默认 16。</summary>
        [Parameter("时段2结束小时(UTC)", DefaultValue = 16, MinValue = 0, MaxValue = 23, Group = "交易时段")]
        public int Session2EndHourUtc { get; set; }

        /// <summary>初始止损相对 M5 ATR 的倍数，默认 2.5。</summary>
        [Parameter("止损距离(ATR倍数)", DefaultValue = 2.5, MinValue = 0.5, MaxValue = 10.0, Step = 0.1, Group = "止盈止损")]
        public double StopLossAtrMult { get; set; }

        /// <summary>初始止盈相对 M5 ATR 的倍数，默认 1.5。</summary>
        [Parameter("止盈距离(ATR倍数)", DefaultValue = 1.5, MinValue = 0.3, MaxValue = 10.0, Step = 0.1, Group = "止盈止损")]
        public double TakeProfitAtrMult { get; set; }

        /// <summary>最大持仓 M5 K 线根数（时间止损，默认 6 根 = 30 分钟）。</summary>
        [Parameter("最大持仓K线数(根)", DefaultValue = 6, MinValue = 1, MaxValue = 120, Group = "止盈止损")]
        public int MaxHoldBars { get; set; }

        /// <summary>平仓后冷却等待 K 线根数，默认 1。</summary>
        [Parameter("平仓后冷却K线数(根)", DefaultValue = 1, MinValue = 0, MaxValue = 50, Group = "止盈止损")]
        public int CooldownBars { get; set; }

        /// <summary>是否允许发送实际市价单，默认开启；关闭时仅输出信号日志。</summary>
        [Parameter("启用实际下单", DefaultValue = true, Group = "交易与风控")]
        public bool EnableTrading { get; set; }

        /// <summary>单笔交易承担的账户权益风险百分比（%），默认 0.50%。</summary>
        [Parameter("单笔风险百分比(%)", DefaultValue = 0.50, MinValue = 0.05, MaxValue = 2.0, Step = 0.05, Group = "交易与风控")]
        public double RiskPerTradePercent { get; set; }

        /// <summary>本策略在同一品种上允许同时持有的最大持仓笔数，默认 1。</summary>
        [Parameter("最大同时持仓数(笔)", DefaultValue = 1, MinValue = 1, MaxValue = 3, Group = "交易与风控")]
        public int MaxPositions { get; set; }

        /// <summary>允许开仓的绝对最大实时点差（pip），默认 6.5。</summary>
        [Parameter("最大允许点差(pip)", DefaultValue = 6.5, MinValue = 0.5, MaxValue = 200.0, Step = 0.5, Group = "交易与风控")]
        public double MaxSpreadPips { get; set; }

        /// <summary>单日最大亏损占日初权益百分比上限（%），默认 2.0%。</summary>
        [Parameter("单日最大亏损百分比(%)", DefaultValue = 2.0, MinValue = 0.2, MaxValue = 20.0, Step = 0.2, Group = "交易与风控")]
        public double DailyMaxLossPercent { get; set; }

        /// <summary>触发当日停盘保护的最大连续亏损笔数，默认 4。</summary>
        [Parameter("最大连续亏损笔数(笔)", DefaultValue = 4, MinValue = 1, MaxValue = 50, Group = "交易与风控")]
        public int MaxConsecutiveLosses { get; set; }

        /// <summary>已有保证金占用时允许开仓的最低保证金水平百分比（%），默认 200.0%。</summary>
        [Parameter("最低保证金水平百分比(%)", DefaultValue = 200.0, MinValue = 0.0, MaxValue = 10000.0, Step = 10.0, Group = "交易与风控")]
        public double MinMarginLevelPercent { get; set; }

        /// <summary>触发执行保护锁前允许的连续下单错误次数，默认 3。</summary>
        [Parameter("最大连续交易错误数(次)", DefaultValue = 3, MinValue = 1, MaxValue = 50, Group = "交易与风控")]
        public int MaxConsecutiveTradeErrors { get; set; }

        /// <summary>本策略专用持仓隔离标签。</summary>
        [Parameter("策略持仓标签", DefaultValue = GoldTrendRsiScalperSettings.DefaultBotLabel, Group = "交易与风控")]
        public string BotLabel { get; set; } = GoldTrendRsiScalperSettings.DefaultBotLabel;

        /// <summary>
        /// 组装不可变核心配置对象。
        /// </summary>
        /// <returns>组装完成的 <see cref="GoldTrendRsiScalperSettings"/> 实例。</returns>
        private GoldTrendRsiScalperSettings BuildSettings()
        {
            return new GoldTrendRsiScalperSettings
            {
                RsiPeriod = RsiPeriod,
                OversoldLevel = OversoldLevel,
                OverboughtLevel = OverboughtLevel,
                M5AtrPeriod = M5AtrPeriod,
                H1FastEmaPeriod = H1FastEmaPeriod,
                H1SlowEmaPeriod = H1SlowEmaPeriod,
                EnableH1VolGate = EnableH1VolGate,
                H1AtrPeriod = H1AtrPeriod,
                MinH1AtrBps = MinH1AtrBps,
                Session1StartHourUtc = Session1StartHourUtc,
                Session1EndHourUtc = Session1EndHourUtc,
                Session2StartHourUtc = Session2StartHourUtc,
                Session2EndHourUtc = Session2EndHourUtc,
                StopLossAtrMult = StopLossAtrMult,
                TakeProfitAtrMult = TakeProfitAtrMult,
                MaxHoldBars = MaxHoldBars,
                CooldownBars = CooldownBars,
                EnableTrading = EnableTrading,
                RiskPerTradePercent = RiskPerTradePercent,
                MaxPositions = MaxPositions,
                MaxSpreadPips = MaxSpreadPips,
                DailyMaxLossPercent = DailyMaxLossPercent,
                MaxConsecutiveLosses = MaxConsecutiveLosses,
                MinMarginLevelPercent = MinMarginLevelPercent,
                MaxConsecutiveTradeErrors = MaxConsecutiveTradeErrors,
                Label = (BotLabel ?? string.Empty).Trim()
            };
        }
    }
}

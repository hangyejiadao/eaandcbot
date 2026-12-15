using cAlgo.API;
using GoldAsianBreakoutBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// <see cref="GoldAsianBreakoutBot"/> 的 cTrader 可视化与 CLI 参数声明分部类。
    /// 默认参数均来自黄金 XAUUSD M15 跨样本/跨经纪商参数高原中心值。
    /// </summary>
    public sealed partial class GoldAsianBreakoutBot
    {
        /// <summary>亚盘箱体统计起始小时（UTC，含），默认 0。</summary>
        [Parameter("亚盘箱体开始小时(UTC)", DefaultValue = 0, MinValue = 0, MaxValue = 23, Group = "箱体与时段")]
        public int BoxStartHourUtc { get; set; }

        /// <summary>亚盘箱体统计结束小时（UTC，含），默认 5（统计 00:00-05:59 UTC）。</summary>
        [Parameter("亚盘箱体结束小时(UTC)", DefaultValue = 5, MinValue = 0, MaxValue = 23, Group = "箱体与时段")]
        public int BoxEndHourUtc { get; set; }

        /// <summary>突破入场起始小时（UTC，含），默认 6。</summary>
        [Parameter("突破入场开始小时(UTC)", DefaultValue = 6, MinValue = 0, MaxValue = 23, Group = "箱体与时段")]
        public int EntryStartHourUtc { get; set; }

        /// <summary>突破入场结束小时（UTC，含），默认 15。</summary>
        [Parameter("突破入场结束小时(UTC)", DefaultValue = 15, MinValue = 0, MaxValue = 23, Group = "箱体与时段")]
        public int EntryEndHourUtc { get; set; }

        /// <summary>是否启用日内定时强平，默认开启。</summary>
        [Parameter("启用日内定时强平", DefaultValue = true, Group = "箱体与时段")]
        public bool EnableEodClose { get; set; }

        /// <summary>日内强平小时（UTC，含），默认 16。</summary>
        [Parameter("日内强平小时(UTC)", DefaultValue = 16, MinValue = 0, MaxValue = 23, Group = "箱体与时段")]
        public int EodCloseHourUtc { get; set; }

        /// <summary>允许开仓的最小亚盘箱体振幅（基点 bps），默认 18.0。</summary>
        [Parameter("最小箱体振幅(基点)", DefaultValue = 18.0, MinValue = 1.0, MaxValue = 200.0, Step = 1.0, Group = "箱体与时段")]
        public double MinBoxRangeBps { get; set; }

        /// <summary>允许开仓的最大亚盘箱体振幅（基点 bps），默认 220.0。</summary>
        [Parameter("最大箱体振幅(基点)", DefaultValue = 220.0, MinValue = 20.0, MaxValue = 1000.0, Step = 5.0, Group = "箱体与时段")]
        public double MaxBoxRangeBps { get; set; }

        /// <summary>是否启用基于 1 小时已收盘 ATR 的波动率门控，默认开启。</summary>
        [Parameter("启用1H波动率门控", DefaultValue = true, Group = "波动率过滤")]
        public bool EnableH1VolGate { get; set; }

        /// <summary>1 小时 Wilder ATR 计算周期（H1 K 线根数），默认 14。</summary>
        [Parameter("1H ATR周期(根)", DefaultValue = 14, MinValue = 2, MaxValue = 200, Group = "波动率过滤")]
        public int H1AtrPeriod { get; set; }

        /// <summary>1 小时 ATR 占价格的最小波动率门槛（基点 bps），默认 28.0。</summary>
        [Parameter("1H最小ATR波动率(基点)", DefaultValue = 28.0, MinValue = 0.0, MaxValue = 200.0, Step = 1.0, Group = "波动率过滤")]
        public double MinH1AtrBps { get; set; }

        /// <summary>初始止损距离相对亚盘箱体振幅的倍数，默认 0.65。</summary>
        [Parameter("止损箱体倍数(倍)", DefaultValue = 0.65, MinValue = 0.2, MaxValue = 5.0, Step = 0.05, Group = "止盈止损")]
        public double StopLossBoxRatio { get; set; }

        /// <summary>初始止盈距离相对亚盘箱体振幅的倍数，默认 1.15。</summary>
        [Parameter("止盈箱体倍数(倍)", DefaultValue = 1.15, MinValue = 0.2, MaxValue = 10.0, Step = 0.05, Group = "止盈止损")]
        public double TakeProfitBoxRatio { get; set; }

        /// <summary>每日最多允许开仓次数（笔），默认 1。</summary>
        [Parameter("每日最大开仓次数(笔)", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "交易与风控")]
        public int MaxTradesPerDay { get; set; }

        /// <summary>是否允许发送实际市价单，默认开启；关闭时仅记录信号日志。</summary>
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

        /// <summary>单日最大已实现亏损占日初权益百分比上限（%），默认 2.0%。</summary>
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

        /// <summary>本策略专用持仓隔离标签，用于隔离其他 cBot 与人工仓位。</summary>
        [Parameter("策略持仓标签", DefaultValue = GoldAsianBreakoutSettings.DefaultBotLabel, Group = "交易与风控")]
        public string BotLabel { get; set; } = GoldAsianBreakoutSettings.DefaultBotLabel;

        /// <summary>
        /// 将 cTrader 可视化参数属性组装为不可变核心配置对象。
        /// </summary>
        /// <returns>组装完成的 <see cref="GoldAsianBreakoutSettings"/> 实例。</returns>
        private GoldAsianBreakoutSettings BuildSettings()
        {
            return new GoldAsianBreakoutSettings
            {
                BoxStartHourUtc = BoxStartHourUtc,
                BoxEndHourUtc = BoxEndHourUtc,
                EntryStartHourUtc = EntryStartHourUtc,
                EntryEndHourUtc = EntryEndHourUtc,
                EnableEodClose = EnableEodClose,
                EodCloseHourUtc = EodCloseHourUtc,
                MinBoxRangeBps = MinBoxRangeBps,
                MaxBoxRangeBps = MaxBoxRangeBps,
                EnableH1VolGate = EnableH1VolGate,
                H1AtrPeriod = H1AtrPeriod,
                MinH1AtrBps = MinH1AtrBps,
                StopLossBoxRatio = StopLossBoxRatio,
                TakeProfitBoxRatio = TakeProfitBoxRatio,
                MaxTradesPerDay = MaxTradesPerDay,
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

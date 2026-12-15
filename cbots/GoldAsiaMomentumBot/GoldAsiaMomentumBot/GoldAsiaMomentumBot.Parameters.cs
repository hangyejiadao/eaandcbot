using cAlgo.API;
using GoldAsiaMomentumBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// <see cref="GoldAsiaMomentumBot"/> 的 cTrader 可视化与 CLI 参数声明分部类。
    /// 默认参数来自第 15–18 轮黄金 M30 参数高原验证中心值（MT5 2026 + DecodeGlobal 4年全通过）。
    /// </summary>
    public sealed partial class GoldAsiaMomentumBot
    {
        /// <summary>亚盘观测起点小时（UTC 00:00 开盘基准），默认 0。</summary>
        [Parameter("亚盘开始小时(UTC)", DefaultValue = 0, MinValue = 0, MaxValue = 22, Group = "信号参数")]
        public int AsiaStartHourUtc { get; set; }

        /// <summary>亚盘观测截止小时（UTC，含该小时收盘），默认 6（对应 00:00–07:00 UTC）。</summary>
        [Parameter("亚盘结束小时(UTC)", DefaultValue = 6, MinValue = 0, MaxValue = 22, Group = "信号参数")]
        public int AsiaEndHourUtc { get; set; }

        /// <summary>触发动量入场评估的 M30 K 线小时（UTC），默认 7（07:00 柱收盘、07:30 UTC 入场）。</summary>
        [Parameter("入场评估小时(UTC)", DefaultValue = 7, MinValue = 1, MaxValue = 22, Group = "信号参数")]
        public int EntrySignalHourUtc { get; set; }

        /// <summary>触发顺势开仓所需的亚盘最小净涨幅/跌幅（基点 bps），默认 25.0。</summary>
        [Parameter("最小亚盘动量(基点)", DefaultValue = 25.0, MinValue = 1.0, MaxValue = 500.0, Step = 5.0, Group = "信号参数")]
        public double MinAsiaReturnBps { get; set; }

        /// <summary>M30 Wilder ATR 周期（根数），用于止损与止盈波动率缩放，默认 14。</summary>
        [Parameter("M30 ATR周期(根)", DefaultValue = 14, MinValue = 2, MaxValue = 200, Group = "信号参数")]
        public int M30AtrPeriod { get; set; }

        /// <summary>是否启用 1 小时 ATR 波动率门控过滤低波震荡，默认开启。</summary>
        [Parameter("启用1H波动率门控", DefaultValue = true, Group = "趋势与波动率过滤")]
        public bool EnableH1VolGate { get; set; }

        /// <summary>1 小时 Wilder ATR 周期（根数），默认 14。</summary>
        [Parameter("1H ATR周期(根)", DefaultValue = 14, MinValue = 2, MaxValue = 200, Group = "趋势与波动率过滤")]
        public int H1AtrPeriod { get; set; }

        /// <summary>允许开仓的 1 小时最小 ATR 波动率（基点 bps），默认 28.0。</summary>
        [Parameter("1H最小ATR波动率(基点)", DefaultValue = 28.0, MinValue = 0.0, MaxValue = 200.0, Step = 1.0, Group = "趋势与波动率过滤")]
        public double MinH1AtrBps { get; set; }

        /// <summary>是否额外要求与 1 小时 EMA 趋势同向，默认关闭。</summary>
        [Parameter("启用1H趋势过滤", DefaultValue = false, Group = "趋势与波动率过滤")]
        public bool EnableH1TrendFilter { get; set; }

        /// <summary>1 小时趋势快线 EMA 周期（根数），默认 20。</summary>
        [Parameter("1H快线EMA周期(根)", DefaultValue = 20, MinValue = 2, MaxValue = 200, Group = "趋势与波动率过滤")]
        public int H1FastEmaPeriod { get; set; }

        /// <summary>1 小时趋势慢线 EMA 周期（根数），默认 50。</summary>
        [Parameter("1H慢线EMA周期(根)", DefaultValue = 50, MinValue = 5, MaxValue = 500, Group = "趋势与波动率过滤")]
        public int H1SlowEmaPeriod { get; set; }

        /// <summary>初始止损相对 M30 ATR 的倍数，默认 2.0。</summary>
        [Parameter("止损距离(ATR倍数)", DefaultValue = 2.0, MinValue = 0.5, MaxValue = 10.0, Step = 0.1, Group = "止盈止损")]
        public double StopLossAtrMult { get; set; }

        /// <summary>初始止盈相对 M30 ATR 的倍数，默认 2.5。</summary>
        [Parameter("止盈距离(ATR倍数)", DefaultValue = 2.5, MinValue = 0.5, MaxValue = 15.0, Step = 0.1, Group = "止盈止损")]
        public double TakeProfitAtrMult { get; set; }

        /// <summary>日内欧盘尾盘强制平仓小时（UTC），默认 16（16:00 K 线收盘、16:30 UTC 平仓）。</summary>
        [Parameter("尾盘强平小时(UTC)", DefaultValue = 16, MinValue = 8, MaxValue = 23, Group = "止盈止损")]
        public int EodExitHourUtc { get; set; }

        /// <summary>最大持仓 M30 K 线根数（兜底时间止损），默认 24（12 小时）。</summary>
        [Parameter("最大持仓K线数(根)", DefaultValue = 24, MinValue = 1, MaxValue = 120, Group = "止盈止损")]
        public int MaxHoldBars { get; set; }

        /// <summary>是否允许发送实际市价单，默认开启；关闭时仅记录信号日志。</summary>
        [Parameter("启用实际下单", DefaultValue = true, Group = "交易与风控")]
        public bool EnableTrading { get; set; }

        /// <summary>单笔下单承担的账户权益风险百分比（%），默认 0.50%。</summary>
        [Parameter("单笔风险百分比(%)", DefaultValue = 0.50, MinValue = 0.05, MaxValue = 2.0, Step = 0.05, Group = "交易与风控")]
        public double RiskPerTradePercent { get; set; }

        /// <summary>本策略在同一品种上允许同时持有的最大仓位数，默认 1。</summary>
        [Parameter("最大同时持仓数(笔)", DefaultValue = 1, MinValue = 1, MaxValue = 3, Group = "交易与风控")]
        public int MaxPositions { get; set; }

        /// <summary>允许开仓的实时最大点差（pip），默认 6.5。</summary>
        [Parameter("最大允许点差(pip)", DefaultValue = 6.5, MinValue = 0.5, MaxValue = 200.0, Step = 0.5, Group = "交易与风控")]
        public double MaxSpreadPips { get; set; }

        /// <summary>单日最大亏损占日初权益百分比上限（%），默认 2.5%。</summary>
        [Parameter("单日最大亏损百分比(%)", DefaultValue = 2.5, MinValue = 0.2, MaxValue = 20.0, Step = 0.5, Group = "交易与风控")]
        public double DailyMaxLossPercent { get; set; }

        /// <summary>触发当日停盘保护的最大连亏次数，默认 4。</summary>
        [Parameter("最大连亏停盘次数(笔)", DefaultValue = 4, MinValue = 1, MaxValue = 20, Group = "交易与风控")]
        public int MaxConsecutiveLosses { get; set; }

        /// <summary>允许开新仓的最低账户保证金水平（%），默认 200%。</summary>
        [Parameter("最低保证金水平(%)", DefaultValue = 200.0, MinValue = 50.0, MaxValue = 2000.0, Step = 10.0, Group = "交易与风控")]
        public double MinMarginLevelPercent { get; set; }

        /// <summary>连续下单失败触发执行锁的次数上限，默认 3。</summary>
        [Parameter("最大连续错误次数(次)", DefaultValue = 3, MinValue = 1, MaxValue = 20, Group = "交易与风控")]
        public int MaxConsecutiveTradeErrors { get; set; }

        /// <summary>策略订单识别标签，用于与其他实例和人工交易隔离。</summary>
        [Parameter("实例隔离标签", DefaultValue = "EAHubs.GoldAsiaMomentum.v1", Group = "交易与风控")]
        public string BotLabel { get; set; } = "EAHubs.GoldAsiaMomentum.v1";

        /// <summary>
        /// 将 cTrader 参数快照组装为不可篡改的核心配置对象。
        /// </summary>
        /// <returns>策略配置对象。</returns>
        private GoldAsiaMomentumSettings BuildSettings()
        {
            return new GoldAsiaMomentumSettings
            {
                AsiaStartHourUtc = AsiaStartHourUtc,
                AsiaEndHourUtc = AsiaEndHourUtc,
                EntrySignalHourUtc = EntrySignalHourUtc,
                MinAsiaReturnBps = MinAsiaReturnBps,
                M30AtrPeriod = M30AtrPeriod,
                EnableH1VolGate = EnableH1VolGate,
                H1AtrPeriod = H1AtrPeriod,
                MinH1AtrBps = MinH1AtrBps,
                EnableH1TrendFilter = EnableH1TrendFilter,
                H1FastEmaPeriod = H1FastEmaPeriod,
                H1SlowEmaPeriod = H1SlowEmaPeriod,
                StopLossAtrMult = StopLossAtrMult,
                TakeProfitAtrMult = TakeProfitAtrMult,
                EodExitHourUtc = EodExitHourUtc,
                MaxHoldBars = MaxHoldBars,
                EnableTrading = EnableTrading,
                RiskPerTradePercent = RiskPerTradePercent,
                MaxPositions = MaxPositions,
                MaxSpreadPips = MaxSpreadPips,
                DailyMaxLossPercent = DailyMaxLossPercent,
                MaxConsecutiveLosses = MaxConsecutiveLosses,
                MinMarginLevelPercent = MinMarginLevelPercent,
                MaxConsecutiveTradeErrors = MaxConsecutiveTradeErrors,
                Label = BotLabel
            };
        }
    }
}

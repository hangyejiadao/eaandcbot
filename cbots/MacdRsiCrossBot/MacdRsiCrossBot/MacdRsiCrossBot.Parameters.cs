using cAlgo.API;
using MacdRsiCrossBot.Core;

namespace cAlgo.Robots
{
    /// <summary>
    /// <see cref="MacdRsiCrossBot"/> 的 cTrader 可视化与 CLI 参数声明分部类。
    /// </summary>
    public sealed partial class MacdRsiCrossBot
    {
        /// <summary>默认策略持仓隔离标签。</summary>
        private const string DefaultBotLabel = "EAHubs.MacdRsiCrossBot.v1";

        /// <summary>RSI 指标计算周期，单位为图表 K 线根数，必须大于 0。</summary>
        [Parameter("RSI 周期(根)", DefaultValue = 14, MinValue = 1, Group = "RSI 参数")]
        public int RsiPeriod { get; set; }

        /// <summary>RSI 指标使用的 K 线价格口径（Close/Open/High/Low/Median/Typical/Weighted）。</summary>
        [Parameter("RSI 计算价格", DefaultValue = AppliedPriceMode.Close, Group = "RSI 参数")]
        public AppliedPriceMode RsiAppliedPrice { get; set; }

        /// <summary>RSI 超卖阈值，必须满足 0 &lt; 超卖阈值 &lt; 超买阈值 &lt; 100。</summary>
        [Parameter("RSI 超卖阈值", DefaultValue = 30.0, MinValue = 0.1, MaxValue = 99.8, Step = 0.5, Group = "RSI 参数")]
        public double OversoldLevel { get; set; }

        /// <summary>RSI 超买阈值，必须满足 0 &lt; 超卖阈值 &lt; 超买阈值 &lt; 100。</summary>
        [Parameter("RSI 超买阈值", DefaultValue = 70.0, MinValue = 0.2, MaxValue = 99.9, Step = 0.5, Group = "RSI 参数")]
        public double OverboughtLevel { get; set; }

        /// <summary>是否使用自定义 MACD 时间周期；关闭时自动跟随当前图表或 CLI PERIOD 周期。</summary>
        [Parameter("启用自定义MACD周期", DefaultValue = true, Group = "MACD 参数")]
        public bool UseCustomMacdTimeFrame { get; set; }

        /// <summary>MACD 应用时间周期，仅当“启用自定义MACD周期”为 true 时生效（默认半小时周期）。</summary>
        [Parameter("MACD 应用时间周期", DefaultValue = "Minute30", Group = "MACD 参数")]
        public TimeFrame MacdTimeFrame { get; set; } = null!;

        /// <summary>MACD 快线 EMA 周期（单位：根），必须大于 0 且小于慢线周期。</summary>
        [Parameter("MACD 快线周期(根)", DefaultValue = 12, MinValue = 1, Group = "MACD 参数")]
        public int MacdFastPeriod { get; set; }

        /// <summary>MACD 慢线 EMA 周期（单位：根），必须大于快线周期。</summary>
        [Parameter("MACD 慢线周期(根)", DefaultValue = 26, MinValue = 2, Group = "MACD 参数")]
        public int MacdSlowPeriod { get; set; }

        /// <summary>MACD 信号线周期（单位：根），必须大于 0。</summary>
        [Parameter("MACD 信号线周期(根)", DefaultValue = 9, MinValue = 1, Group = "MACD 参数")]
        public int MacdSignalPeriod { get; set; }

        /// <summary>MACD 指标使用的 K 线价格口径。</summary>
        [Parameter("MACD 计算价格", DefaultValue = AppliedPriceMode.Close, Group = "MACD 参数")]
        public AppliedPriceMode MacdAppliedPrice { get; set; }

        /// <summary>是否允许发送实际市价单；默认关闭以便先在模拟或容器日志中核验信号。</summary>
        [Parameter("启用实际下单", DefaultValue = false, Group = "交易与风控")]
        public bool EnableTrading { get; set; }

        /// <summary>每次开仓交易手数（单位：手），下单前会按品种规则标准化。</summary>
        [Parameter("每次交易手数(手)", DefaultValue = 0.10, MinValue = 0.01, Step = 0.01, Group = "交易与风控")]
        public double LotSize { get; set; }

        /// <summary>市价单允许的最大滑点范围（单位：pip）；设为 0 时使用不限滑点的普通市价单。</summary>
        [Parameter("最大允许滑点(pip)", DefaultValue = 2.0, MinValue = 0.0, Step = 0.1, Group = "交易与风控")]
        public double MaxSlippagePips { get; set; }

        /// <summary>开仓前允许的最大点差上限（单位：pip）；设为 0 时关闭点差过滤。</summary>
        [Parameter("最大允许点差(pip)", DefaultValue = 5.0, MinValue = 0.0, Step = 0.1, Group = "交易与风控")]
        public double MaxSpreadPips { get; set; }

        /// <summary>本策略在同一品种上允许同时持有的最大持仓笔数（单位：笔）。</summary>
        [Parameter("最大同时持仓数(笔)", DefaultValue = 1, MinValue = 1, MaxValue = 10, Group = "交易与风控")]
        public int MaxPositions { get; set; }

        /// <summary>本策略专用持仓标签，用于严格隔离人工或其他 cBot 仓位。</summary>
        [Parameter("策略持仓标签", DefaultValue = DefaultBotLabel, Group = "交易与风控")]
        public string BotLabel { get; set; } = DefaultBotLabel;

        /// <summary>是否启用基于已收盘 ATR 的初始止损；开启实际下单时必须为 true。</summary>
        [Parameter("启用ATR止损", DefaultValue = true, Group = "ATR 止盈止损")]
        public bool UseAtrStopLoss { get; set; }

        /// <summary>初始止损距离对应的 ATR 倍数（单位：ATR 倍数）。</summary>
        [Parameter("止损距离(ATR倍数)", DefaultValue = 1.5, MinValue = 0.1, Step = 0.1, Group = "ATR 止盈止损")]
        public double AtrStopMultiplier { get; set; }

        /// <summary>是否启用基于已收盘 ATR 的初始止盈。</summary>
        [Parameter("启用ATR止盈", DefaultValue = true, Group = "ATR 止盈止损")]
        public bool UseAtrTakeProfit { get; set; }

        /// <summary>初始止盈距离对应的 ATR 倍数（单位：ATR 倍数）。</summary>
        [Parameter("止盈距离(ATR倍数)", DefaultValue = 3.0, MinValue = 0.1, Step = 0.1, Group = "ATR 止盈止损")]
        public double AtrTakeProfitMultiplier { get; set; }

        /// <summary>ATR 计算周期（单位：图表 K 线根数）。</summary>
        [Parameter("ATR 计算周期(根)", DefaultValue = 14, MinValue = 1, Group = "ATR 止盈止损")]
        public int AtrPeriod { get; set; }

        /// <summary>是否启用三档每手金额分档移动止损（仅向盈利方向推进，不回退）。</summary>
        [Parameter("启用分档移动止损", DefaultValue = false, Group = "分档移动止损")]
        public bool UseTrailingStop { get; set; }

        /// <summary>第一档移动止损触发盈利金额（单位：账户货币/手）。</summary>
        [Parameter("第一档触发金额(每手账户货币)", DefaultValue = 100.0, MinValue = 0.0, Step = 10.0, Group = "分档移动止损")]
        public double TrailTrigger1 { get; set; }

        /// <summary>第一档移动止损锁定利润金额（单位：账户货币/手）。</summary>
        [Parameter("第一档锁利金额(每手账户货币)", DefaultValue = 10.0, MinValue = 0.0, Step = 5.0, Group = "分档移动止损")]
        public double TrailLock1 { get; set; }

        /// <summary>第二档移动止损触发盈利金额（单位：账户货币/手）。</summary>
        [Parameter("第二档触发金额(每手账户货币)", DefaultValue = 150.0, MinValue = 0.0, Step = 10.0, Group = "分档移动止损")]
        public double TrailTrigger2 { get; set; }

        /// <summary>第二档移动止损锁定利润金额（单位：账户货币/手）。</summary>
        [Parameter("第二档锁利金额(每手账户货币)", DefaultValue = 50.0, MinValue = 0.0, Step = 5.0, Group = "分档移动止损")]
        public double TrailLock2 { get; set; }

        /// <summary>第三档移动止损触发盈利金额（单位：账户货币/手）。</summary>
        [Parameter("第三档触发金额(每手账户货币)", DefaultValue = 200.0, MinValue = 0.0, Step = 10.0, Group = "分档移动止损")]
        public double TrailTrigger3 { get; set; }

        /// <summary>第三档移动止损锁定利润金额（单位：账户货币/手）。</summary>
        [Parameter("第三档锁利金额(每手账户货币)", DefaultValue = 60.0, MinValue = 0.0, Step = 5.0, Group = "分档移动止损")]
        public double TrailLock3 { get; set; }

        /// <summary>
        /// 将当前 cBot 参数属性组装为不可变核心配置对象。
        /// </summary>
        /// <returns>用于校验与运行的 <see cref="MacdRsiCrossSettings"/> 实例。</returns>
        private MacdRsiCrossSettings BuildSettings()
        {
            return new MacdRsiCrossSettings
            {
                RsiPeriod = RsiPeriod,
                OversoldLevel = OversoldLevel,
                OverboughtLevel = OverboughtLevel,
                MacdFastPeriod = MacdFastPeriod,
                MacdSlowPeriod = MacdSlowPeriod,
                MacdSignalPeriod = MacdSignalPeriod,
                LotSize = LotSize,
                MaxSlippagePips = MaxSlippagePips,
                MaxSpreadPips = MaxSpreadPips,
                MaxPositions = MaxPositions,
                EnableTrading = EnableTrading,
                UseAtrStopLoss = UseAtrStopLoss,
                AtrStopMultiplier = AtrStopMultiplier,
                UseAtrTakeProfit = UseAtrTakeProfit,
                AtrTakeProfitMultiplier = AtrTakeProfitMultiplier,
                AtrPeriod = AtrPeriod,
                UseTrailingStop = UseTrailingStop,
                TrailTrigger1 = TrailTrigger1,
                TrailLock1 = TrailLock1,
                TrailTrigger2 = TrailTrigger2,
                TrailLock2 = TrailLock2,
                TrailTrigger3 = TrailTrigger3,
                TrailLock3 = TrailLock3,
                Label = (BotLabel ?? string.Empty).Trim()
            };
        }
    }
}

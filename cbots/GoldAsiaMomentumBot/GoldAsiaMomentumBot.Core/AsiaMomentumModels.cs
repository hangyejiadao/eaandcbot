using System;

namespace GoldAsiaMomentumBot.Core
{
    /// <summary>
    /// 黄金亚盘动量延续策略在已收盘 M30 K 线后的决策类型。
    /// </summary>
    public enum MomentumActionType
    {
        /// <summary>无动作，继续观望或持仓。</summary>
        None = 0,

        /// <summary>触发多头动量延续开仓。</summary>
        OpenLong = 1,

        /// <summary>触发空头动量延续开仓。</summary>
        OpenShort = 2,

        /// <summary>达到欧盘尾盘强平时间（EOD）或最大持仓 K 线数时间止损。</summary>
        CloseSessionOrTimeExit = 3
    }

    /// <summary>
    /// 标准化的已收盘 K 线快照（UTC 开盘时间与 OHLC）。
    /// </summary>
    public readonly struct ClosedBarSnapshot
    {
        /// <summary>
        /// 初始化已收盘 K 线快照。
        /// </summary>
        /// <param name="openTimeUtc">K 线开盘 UTC 时间。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        public ClosedBarSnapshot(DateTime openTimeUtc, double open, double high, double low, double close)
        {
            OpenTimeUtc = openTimeUtc.Kind == DateTimeKind.Utc
                ? openTimeUtc
                : DateTime.SpecifyKind(openTimeUtc, DateTimeKind.Utc);
            Open = open;
            High = high;
            Low = low;
            Close = close;
        }

        /// <summary>K 线开盘 UTC 时间。</summary>
        public DateTime OpenTimeUtc { get; }

        /// <summary>开盘价。</summary>
        public double Open { get; }

        /// <summary>最高价。</summary>
        public double High { get; }

        /// <summary>最低价。</summary>
        public double Low { get; }

        /// <summary>收盘价。</summary>
        public double Close { get; }
    }

    /// <summary>
    /// 单根已收盘 K 线评估后产生的策略决策及其快照特征。
    /// </summary>
    public readonly struct MomentumDecision
    {
        /// <summary>
        /// 初始化策略决策结果。
        /// </summary>
        /// <param name="action">决策动作。</param>
        /// <param name="signalBarOpenTimeUtc">触发决策的已收盘 K 线开盘 UTC 时间。</param>
        /// <param name="asiaReturnBps">亚洲时段相对日内开盘价的收益率（基点 bps）。</param>
        /// <param name="m30AtrPrice">当前 M30 ATR(14) 价格差。</param>
        /// <param name="h1AtrBps">已收盘 H1 ATR(14) 波动率占比（基点 bps）。</param>
        /// <param name="h1TrendDirection">已收盘 H1 EMA 趋势方向（+1/-1/0）。</param>
        /// <param name="stopLossDistancePrice">建议止损距离（价格单位）。</param>
        /// <param name="takeProfitDistancePrice">建议止盈距离（价格单位）。</param>
        /// <param name="reason">人类可读决策说明。</param>
        public MomentumDecision(
            MomentumActionType action,
            DateTime signalBarOpenTimeUtc,
            double asiaReturnBps,
            double m30AtrPrice,
            double h1AtrBps,
            int h1TrendDirection,
            double stopLossDistancePrice,
            double takeProfitDistancePrice,
            string reason)
        {
            Action = action;
            SignalBarOpenTimeUtc = signalBarOpenTimeUtc;
            AsiaReturnBps = asiaReturnBps;
            M30AtrPrice = m30AtrPrice;
            H1AtrBps = h1AtrBps;
            H1TrendDirection = h1TrendDirection;
            StopLossDistancePrice = stopLossDistancePrice;
            TakeProfitDistancePrice = takeProfitDistancePrice;
            Reason = reason;
        }

        /// <summary>决策动作类型。</summary>
        public MomentumActionType Action { get; }

        /// <summary>信号所属已收盘 K 线开盘 UTC 时间。</summary>
        public DateTime SignalBarOpenTimeUtc { get; }

        /// <summary>亚盘净涨幅（基点 bps）。</summary>
        public double AsiaReturnBps { get; }

        /// <summary>M30 ATR 价格差。</summary>
        public double M30AtrPrice { get; }

        /// <summary>H1 ATR 波动率占比（基点 bps）。</summary>
        public double H1AtrBps { get; }

        /// <summary>H1 EMA 趋势方向。</summary>
        public int H1TrendDirection { get; }

        /// <summary>止损价格距离。</summary>
        public double StopLossDistancePrice { get; }

        /// <summary>止盈价格距离。</summary>
        public double TakeProfitDistancePrice { get; }

        /// <summary>人类可读决策说明。</summary>
        public string Reason { get; }
    }

    /// <summary>
    /// 核心回测器输出的汇总统计指标。
    /// </summary>
    public readonly struct MomentumBacktestSummary
    {
        /// <summary>
        /// 初始化回测汇总统计。
        /// </summary>
        /// <param name="tradeCount">成交总笔数。</param>
        /// <param name="winRate">胜率（0..1）。</param>
        /// <param name="profitFactor">盈亏比（总盈利 / 总亏损）。</param>
        /// <param name="expectancyR">单笔期望（R 倍数）。</param>
        /// <param name="totalR">累计总收益（R 倍数）。</param>
        /// <param name="maxDrawdownR">最大净值回撤（R 倍数）。</param>
        /// <param name="longExpectancyR">多头平均每笔 R 收益。</param>
        /// <param name="shortExpectancyR">空头平均每笔 R 收益。</param>
        public MomentumBacktestSummary(
            int tradeCount,
            double winRate,
            double profitFactor,
            double expectancyR,
            double totalR,
            double maxDrawdownR,
            double longExpectancyR,
            double shortExpectancyR)
        {
            TradeCount = tradeCount;
            WinRate = winRate;
            ProfitFactor = profitFactor;
            ExpectancyR = expectancyR;
            TotalR = totalR;
            MaxDrawdownR = maxDrawdownR;
            LongExpectancyR = longExpectancyR;
            ShortExpectancyR = shortExpectancyR;
        }

        /// <summary>成交总笔数。</summary>
        public int TradeCount { get; }

        /// <summary>胜率（0..1）。</summary>
        public double WinRate { get; }

        /// <summary>Profit Factor。</summary>
        public double ProfitFactor { get; }

        /// <summary>单笔平均期望 R。</summary>
        public double ExpectancyR { get; }

        /// <summary>累计总收益 R。</summary>
        public double TotalR { get; }

        /// <summary>最大回撤 R。</summary>
        public double MaxDrawdownR { get; }

        /// <summary>多头平均单笔 R。</summary>
        public double LongExpectancyR { get; }

        /// <summary>空头平均单笔 R。</summary>
        public double ShortExpectancyR { get; }
    }
}

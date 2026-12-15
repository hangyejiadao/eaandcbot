using System;

namespace GoldTrendRsiScalperBot.Core
{
    /// <summary>
    /// 交易信号方向枚举。
    /// </summary>
    public enum ScalpDirection
    {
        /// <summary>无信号。</summary>
        None = 0,

        /// <summary>做多。</summary>
        Long = 1,

        /// <summary>做空。</summary>
        Short = -1
    }

    /// <summary>
    /// 状态机在已收盘 K 线上输出的决策动作类型。
    /// </summary>
    public enum ScalpActionType
    {
        /// <summary>无交易动作。</summary>
        None = 0,

        /// <summary>H1 多头趋势下 M5 RSI 超卖，开多剥头皮。</summary>
        OpenLong = 1,

        /// <summary>H1 空头趋势下 M5 RSI 超买，开空剥头皮。</summary>
        OpenShort = 2,

        /// <summary>达到最大持仓 K 线数时间止损，平仓。</summary>
        CloseTimeExit = 3
    }

    /// <summary>
    /// 单根已收盘 K 线快照（UTC 开盘时间）。
    /// </summary>
    /// <param name="OpenTimeUtc">K 线开盘 UTC 时间。</param>
    /// <param name="Open">开盘价。</param>
    /// <param name="High">最高价。</param>
    /// <param name="Low">最低价。</param>
    /// <param name="Close">收盘价。</param>
    public readonly record struct ClosedBarSnapshot(
        DateTime OpenTimeUtc,
        double Open,
        double High,
        double Low,
        double Close);

    /// <summary>
    /// 黄金短线剥头皮状态机单柱决策结果。
    /// </summary>
    /// <param name="Action">决策动作。</param>
    /// <param name="SignalBarOpenTimeUtc">触发 K 线开盘 UTC 时间。</param>
    /// <param name="RsiValue">最新已收盘 M5 RSI 数值。</param>
    /// <param name="M5AtrPrice">最新已收盘 M5 ATR 价格差。</param>
    /// <param name="H1TrendDirection">已收盘 H1 EMA 趋势方向（+1 多 / -1 空 / 0 中性）。</param>
    /// <param name="H1AtrBps">已收盘 H1 ATR 占收盘价比例（bps）。</param>
    /// <param name="StopLossDistancePrice">建议止损距离（价格）。</param>
    /// <param name="TakeProfitDistancePrice">建议止盈距离（价格）。</param>
    /// <param name="Reason">决策或过滤原因。</param>
    public readonly record struct ScalpDecision(
        ScalpActionType Action,
        DateTime SignalBarOpenTimeUtc,
        double RsiValue,
        double M5AtrPrice,
        int H1TrendDirection,
        double H1AtrBps,
        double StopLossDistancePrice,
        double TakeProfitDistancePrice,
        string Reason);
}

using System;

namespace GoldAsianBreakoutBot.Core
{
    /// <summary>
    /// 交易信号方向枚举。
    /// </summary>
    public enum BreakoutDirection
    {
        /// <summary>无信号。</summary>
        None = 0,

        /// <summary>向上突破做多。</summary>
        Long = 1,

        /// <summary>向下突破做空。</summary>
        Short = -1
    }

    /// <summary>
    /// 状态机在已收盘 K 线上输出的动作类型。
    /// </summary>
    public enum EngineActionType
    {
        /// <summary>无交易动作。</summary>
        None = 0,

        /// <summary>触发亚盘箱体向上突破开多信号。</summary>
        OpenLong = 1,

        /// <summary>触发亚盘箱体向下突破开空信号。</summary>
        OpenShort = 2,

        /// <summary>到达日内强平时间窗口，请求平仓。</summary>
        CloseEndOfDay = 3
    }

    /// <summary>
    /// 单个已收盘 K 线快照（严格使用 UTC 开盘时间）。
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
    /// 策略状态机在单根已收盘 K 线上生成的决策结果。
    /// </summary>
    /// <param name="Action">决策动作类型。</param>
    /// <param name="SignalBarOpenTimeUtc">触发决策的 K 线开盘 UTC 时间。</param>
    /// <param name="BoxHigh">当日统计的亚盘箱体上沿价格。</param>
    /// <param name="BoxLow">当日统计的亚盘箱体下沿价格。</param>
    /// <param name="BoxRange">当日亚盘箱体振幅（价差）。</param>
    /// <param name="BoxRangeBps">当日亚盘箱体振幅（基点，bps）。</param>
    /// <param name="H1AtrBps">信号时点最新已收盘 1 小时 ATR 占收盘价比例（基点，bps）。</param>
    /// <param name="StopLossDistancePrice">建议止损距离（价格差，绝对值）。</param>
    /// <param name="TakeProfitDistancePrice">建议止盈距离（价格差，绝对值）。</param>
    /// <param name="Reason">决策或过滤原因说明。</param>
    public readonly record struct EngineDecision(
        EngineActionType Action,
        DateTime SignalBarOpenTimeUtc,
        double BoxHigh,
        double BoxLow,
        double BoxRange,
        double BoxRangeBps,
        double H1AtrBps,
        double StopLossDistancePrice,
        double TakeProfitDistancePrice,
        string Reason);
}

using cAlgo.API;

namespace HedgeMartin.Src.Common;

/// <summary>
/// 表示策略判断出的市场方向。
/// </summary>
public enum Direction
{
    /// <summary>
    /// 没有明确方向。
    /// </summary>
    None,

    /// <summary>
    /// 看涨方向。
    /// </summary>
    Bullish,

    /// <summary>
    /// 看跌方向。
    /// </summary>
    Bearish
}

/// <summary>
/// 表示对冲马丁策略当前所处的运行阶段。
/// </summary>
public enum StrategyPhase
{
    /// <summary>
    /// 空仓或等待新信号阶段。
    /// </summary>
    Idle,

    /// <summary>
    /// 已经建立初始持仓。
    /// </summary>
    InitialPosition,

    /// <summary>
    /// 正在执行加仓逻辑。
    /// </summary>
    Adding,

    /// <summary>
    /// 已触发对冲请求但尚未开出对冲仓位。
    /// </summary>
    HedgePending,

    /// <summary>
    /// 对冲仓位已经建立。
    /// </summary>
    HedgeActive,

    /// <summary>
    /// 策略正在尝试恢复净持仓。
    /// </summary>
    Recovery,

    /// <summary>
    /// 策略正在关闭持仓。
    /// </summary>
    Closing,

    /// <summary>
    /// 策略已停止交易。
    /// </summary>
    Stopped
}

/// <summary>
/// 表示加仓类型。
/// </summary>
public enum AddKind
{
    /// <summary>
    /// 顺势加仓。
    /// </summary>
    Trend,

    /// <summary>
    /// 逆向恢复加仓。
    /// </summary>
    Recovery
}

/// <summary>
/// 表示入场信号及其评分。
/// </summary>
public sealed class EntrySignal
{
    /// <summary>
    /// 入场信号方向。
    /// </summary>
    public Direction Direction { get; init; }

    /// <summary>
    /// 生成入场信号的原因。
    /// </summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>
    /// 入场信号评分。
    /// </summary>
    public int Score { get; init; }
}

/// <summary>
/// 表示加仓评估后的执行决策。
/// </summary>
public sealed class AddDecision
{
    /// <summary>
    /// 是否应该执行加仓。
    /// </summary>
    public bool ShouldAdd { get; init; }

    /// <summary>
    /// 加仓交易方向。
    /// </summary>
    public TradeType TradeType { get; init; }

    /// <summary>
    /// 加仓类型。
    /// </summary>
    public AddKind Kind { get; init; }

    /// <summary>
    /// 加仓手数。
    /// </summary>
    public double Lot { get; init; }

    /// <summary>
    /// 加仓原因。
    /// </summary>
    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// 表示对冲评估后的执行决策。
/// </summary>
public sealed class HedgeDecision
{
    /// <summary>
    /// 是否应该执行对冲。
    /// </summary>
    public bool ShouldHedge { get; init; }

    /// <summary>
    /// 对冲交易方向。
    /// </summary>
    public TradeType TradeType { get; init; }

    /// <summary>
    /// 对冲手数。
    /// </summary>
    public double Lot { get; init; }

    /// <summary>
    /// 对冲原因。
    /// </summary>
    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// 表示风控模块对当前策略动作的允许状态。
/// </summary>
public sealed class RiskState
{
    /// <summary>
    /// 是否允许开初始仓。
    /// </summary>
    public bool CanOpen { get; init; }

    /// <summary>
    /// 是否允许加仓。
    /// </summary>
    public bool CanAdd { get; init; }

    /// <summary>
    /// 是否允许对冲。
    /// </summary>
    public bool CanHedge { get; init; }

    /// <summary>
    /// 是否应该停止交易并触发强制处理。
    /// </summary>
    public bool ShouldStopTrading { get; init; }

    /// <summary>
    /// 风控状态说明。
    /// </summary>
    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// 表示单笔异步订单执行后的结果。
/// </summary>
public sealed class OrderExecutionResult
{
    /// <summary>
    /// 初始化单笔异步订单执行结果。
    /// </summary>
    /// <param name="isSuccessful">订单是否执行成功。</param>
    /// <param name="error">订单失败时的平台错误或异常信息。</param>
    /// <param name="position">订单成功后生成的持仓。</param>
    public OrderExecutionResult(bool isSuccessful, string error, Position? position)
    {
        IsSuccessful = isSuccessful;
        Error = error;
        Position = position;
    }

    /// <summary>
    /// 订单是否执行成功。
    /// </summary>
    public bool IsSuccessful { get; }

    /// <summary>
    /// 订单失败时的平台错误或异常信息。
    /// </summary>
    public string Error { get; }

    /// <summary>
    /// 订单成功后生成的持仓。
    /// </summary>
    public Position? Position { get; }

    /// <summary>
    /// 根据 cBot 异步订单回调结果创建订单执行结果。
    /// </summary>
    /// <param name="tradeResult">cBot 异步订单回调返回的交易结果。</param>
    /// <returns>单笔订单执行结果。</returns>
    public static OrderExecutionResult FromTradeResult(TradeResult tradeResult)
    {
        bool isSuccessful = tradeResult.IsSuccessful && tradeResult.Position != null;
        string error = isSuccessful
            ? string.Empty
            : tradeResult.Error?.ToString() ?? "Unknown order execution error";

        return new OrderExecutionResult(isSuccessful, error, tradeResult.Position);
    }

    /// <summary>
    /// 根据提交异步订单时抛出的异常创建失败结果。
    /// </summary>
    /// <param name="exception">提交异步订单时发生的异常。</param>
    /// <returns>单笔订单执行失败结果。</returns>
    public static OrderExecutionResult FromException(Exception exception)
    {
        return new OrderExecutionResult(false, exception.Message, null);
    }
}

/// <summary>
/// 表示单个持仓异步平仓后的结果。
/// </summary>
public sealed class PositionCloseResult
{
    /// <summary>
    /// 初始化单个持仓平仓结果。
    /// </summary>
    /// <param name="positionId">持仓标识。</param>
    /// <param name="isSuccessful">平仓是否成功。</param>
    /// <param name="error">平仓失败时的平台错误信息。</param>
    public PositionCloseResult(long positionId, bool isSuccessful, string error)
    {
        PositionId = positionId;
        IsSuccessful = isSuccessful;
        Error = error;
    }

    /// <summary>
    /// 持仓标识。
    /// </summary>
    public long PositionId { get; }

    /// <summary>
    /// 平仓是否成功。
    /// </summary>
    public bool IsSuccessful { get; }

    /// <summary>
    /// 平仓失败时的平台错误信息。
    /// </summary>
    public string Error { get; }

    /// <summary>
    /// 根据 cBot 平仓回调结果创建单个持仓平仓结果。
    /// </summary>
    /// <param name="position">被关闭的持仓。</param>
    /// <param name="tradeResult">cBot 平仓回调返回的交易结果。</param>
    /// <returns>单个持仓平仓结果。</returns>
    public static PositionCloseResult FromTradeResult(Position position, TradeResult tradeResult)
    {
        string error = tradeResult.IsSuccessful
            ? string.Empty
            : tradeResult.Error?.ToString() ?? "Unknown close error";

        return new PositionCloseResult(position.Id, tradeResult.IsSuccessful, error);
    }

    /// <summary>
    /// 根据提交异步平仓时抛出的异常创建失败结果。
    /// </summary>
    /// <param name="position">提交失败的持仓。</param>
    /// <param name="exception">提交异步平仓时发生的异常。</param>
    /// <returns>单个持仓平仓失败结果。</returns>
    public static PositionCloseResult FromException(Position position, Exception exception)
    {
        return new PositionCloseResult(position.Id, false, exception.Message);
    }
}

/// <summary>
/// 表示一组持仓异步批量平仓后的汇总结果。
/// </summary>
public sealed class PositionBatchCloseResult
{
    /// <summary>
    /// 初始化批量平仓汇总结果。
    /// </summary>
    /// <param name="results">每个持仓的平仓结果。</param>
    public PositionBatchCloseResult(IEnumerable<PositionCloseResult> results)
    {
        Results = results.ToArray();
    }

    /// <summary>
    /// 每个持仓的平仓结果。
    /// </summary>
    public IReadOnlyCollection<PositionCloseResult> Results { get; }

    /// <summary>
    /// 本次批量平仓涉及的持仓数量。
    /// </summary>
    public int TotalCount => Results.Count;

    /// <summary>
    /// 平仓成功的持仓数量。
    /// </summary>
    public int SuccessfulCount => Results.Count(result => result.IsSuccessful);

    /// <summary>
    /// 平仓失败的持仓数量。
    /// </summary>
    public int FailedCount => TotalCount - SuccessfulCount;

    /// <summary>
    /// 是否所有持仓都平仓成功。
    /// </summary>
    public bool IsSuccessful => FailedCount == 0;
}

using cAlgo.API;
using HedgeMartin.Config;
using HedgeMartin.Src.Common;
using HedgeMartin.Src.State;
using PositionStatsModel = HedgeMartin.Src.PositionStats.PositionStats;

namespace HedgeMartin.Src.ClosePosition;

/// <summary>
/// 负责根据盈利、亏损和局部平仓条件关闭策略持仓。
/// </summary>
public sealed class ClosePositionStrategy
{
    /// <summary>
    /// 保护异步批量平仓提交状态，避免 tick 与 bar 事件重复提交同一批持仓。
    /// </summary>
    private readonly object _batchCloseLock = new();

    /// <summary>
    /// 表示当前是否存在尚未完成回调汇总的异步批量平仓。
    /// </summary>
    private bool _isBatchCloseActive;

    /// <summary>
    /// 执行平仓策略，并在需要关闭多个持仓时提交异步批量平仓。
    /// </summary>
    /// <param name="robot">执行交易操作的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果本次调用触发或正在等待平仓操作，则返回 true；否则返回 false。</returns>
    public bool Execute(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (stats.HasNoPositions)
        {
            return false;
        }

        if (IsBatchCloseActive())
        {
            return true;
        }

        bool targetMoney = stats.NetProfit >= config.Close.TargetProfitMoney;
        bool targetPips = stats.EquivalentProfitPips.HasValue && stats.EquivalentProfitPips.Value >= config.Close.TargetProfitPips;
        bool hardLoss = stats.NetProfit <= -config.MaxFloatingLossMoney;

        if (!targetMoney && !targetPips && !hardLoss)
        {
            return TryPairCloseAsync(robot, config, stats) || TryPartialCloseAsync(robot, config, stats, state);
        }

        if (hardLoss && TryPairCloseAsync(robot, config, stats))
        {
            return true;
        }

        state.OnClosing();
        var positions = stats.Positions.ToArray();
        return ClosePositionsAsync(robot, positions, result =>
        {
            PrintBatchCloseResult(robot, "Close all", result);
            robot.Print($"Close all requested: profit={stats.NetProfit:F2}, pips={stats.EquivalentProfitPips:F1}, hardLoss={hardLoss}");
        });
    }

    /// <summary>
    /// 判断当前是否存在正在等待汇总回调的异步批量平仓。
    /// </summary>
    /// <returns>如果已有批量平仓正在执行，则返回 true。</returns>
    private bool IsBatchCloseActive()
    {
        lock (_batchCloseLock)
        {
            return _isBatchCloseActive;
        }
    }

    /// <summary>
    /// 尝试异步关闭收益最大和亏损最大的反向持仓。
    /// </summary>
    /// <param name="robot">执行交易操作的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <returns>如果已提交配对平仓，则返回 true；否则返回 false。</returns>
    private bool TryPairCloseAsync(Robot robot, StrategyConfig config, PositionStatsModel stats)
    {
        var best = stats.BestProfitPosition;
        var worst = stats.WorstLossPosition;
        if (best == null || worst == null || best.Id == worst.Id || best.TradeType == worst.TradeType)
        {
            return false;
        }

        double pairProfit = best.NetProfit + worst.NetProfit;
        if (pairProfit < config.Close.MinPairCloseProfitMoney)
        {
            return false;
        }

        return ClosePositionsAsync(robot, new[] { best, worst }, result =>
        {
            PrintBatchCloseResult(robot, "Pair close", result);
            robot.Print($"Pair close requested: profit={pairProfit:F2}, success={result.SuccessfulCount}, failed={result.FailedCount}");
        });
    }

    /// <summary>
    /// 尝试异步关闭单个达到部分平仓条件的持仓。
    /// </summary>
    /// <param name="robot">执行交易操作的 cBot 实例。</param>
    /// <param name="config">策略配置。</param>
    /// <param name="stats">当前策略持仓统计。</param>
    /// <param name="state">策略状态管理器。</param>
    /// <returns>如果部分平仓请求已提交，则返回 true；否则返回 false。</returns>
    private bool TryPartialCloseAsync(Robot robot, StrategyConfig config, PositionStatsModel stats, StrategyStateManager state)
    {
        if (state.CurrentState is not StrategyPhase.HedgeActive and not StrategyPhase.Recovery && stats.OrderCount < config.MaxOrders)
        {
            return false;
        }

        var candidate = stats.Positions
            .Where(position => position.NetProfit >= config.Close.PartialCloseProfitMoney)
            .OrderBy(position => position.VolumeInUnits)
            .ThenByDescending(position => position.NetProfit)
            .FirstOrDefault();

        if (candidate == null)
        {
            return false;
        }

        return ClosePositionsAsync(robot, new[] { candidate }, result =>
        {
            PrintBatchCloseResult(robot, "Partial close", result);
            robot.Print($"Partial close requested: id={candidate.Id}, profit={candidate.NetProfit:F2}, success={result.IsSuccessful}");
        });
    }

    /// <summary>
    /// 异步批量关闭指定持仓，并在所有回调完成后返回汇总结果。
    /// </summary>
    /// <param name="robot">执行平仓操作的 cBot 实例。</param>
    /// <param name="positions">需要关闭的持仓集合。</param>
    /// <param name="onCompleted">全部异步平仓回调完成后触发的汇总回调。</param>
    /// <returns>如果异步批量平仓已提交或已有批量平仓正在执行，则返回 true；否则返回 false。</returns>
    private bool ClosePositionsAsync(
        Robot robot,
        IReadOnlyCollection<Position> positions,
        Action<PositionBatchCloseResult> onCompleted)
    {
        if (positions.Count == 0)
        {
            onCompleted(new PositionBatchCloseResult(Array.Empty<PositionCloseResult>()));
            return false;
        }

        lock (_batchCloseLock)
        {
            if (_isBatchCloseActive)
            {
                return true;
            }

            _isBatchCloseActive = true;
        }

        var closeResults = new List<PositionCloseResult>(positions.Count);
        foreach (var position in positions)
        {
            try
            {
                robot.ClosePositionAsync(position, tradeResult =>
                {
                    CompletePositionClose(PositionCloseResult.FromTradeResult(position, tradeResult), positions.Count, closeResults, onCompleted);
                });
            }
            catch (Exception exception)
            {
                CompletePositionClose(PositionCloseResult.FromException(position, exception), positions.Count, closeResults, onCompleted);
            }
        }

        return true;
    }

    /// <summary>
    /// 记录单个异步平仓结果，并在全部持仓都有结果时完成批量汇总。
    /// </summary>
    /// <param name="closeResult">单个持仓的平仓结果。</param>
    /// <param name="expectedCount">本批次需要关闭的持仓数量。</param>
    /// <param name="closeResults">当前批次已收到的平仓结果集合。</param>
    /// <param name="onCompleted">全部异步平仓回调完成后触发的汇总回调。</param>
    private void CompletePositionClose(
        PositionCloseResult closeResult,
        int expectedCount,
        ICollection<PositionCloseResult> closeResults,
        Action<PositionBatchCloseResult> onCompleted)
    {
        PositionBatchCloseResult? batchResult = null;

        lock (_batchCloseLock)
        {
            closeResults.Add(closeResult);
            if (closeResults.Count == expectedCount)
            {
                _isBatchCloseActive = false;
                batchResult = new PositionBatchCloseResult(closeResults);
            }
        }

        if (batchResult != null)
        {
            onCompleted(batchResult);
        }
    }

    /// <summary>
    /// 打印批量平仓汇总和逐笔失败原因。
    /// </summary>
    /// <param name="robot">输出日志的 cBot 实例。</param>
    /// <param name="actionName">批量平仓动作名称。</param>
    /// <param name="result">批量平仓汇总结果。</param>
    private static void PrintBatchCloseResult(Robot robot, string actionName, PositionBatchCloseResult result)
    {
        robot.Print($"{actionName}: total={result.TotalCount}, success={result.SuccessfulCount}, failed={result.FailedCount}");

        foreach (var failed in result.Results.Where(closeResult => !closeResult.IsSuccessful))
        {
            robot.Print($"{actionName} failed: id={failed.PositionId}, error={failed.Error}");
        }
    }
}

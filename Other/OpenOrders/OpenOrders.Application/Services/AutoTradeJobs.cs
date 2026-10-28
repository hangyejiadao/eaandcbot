using OpenOrders.Domain.Entities;
using TickerQ.Utilities.Base;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Application.Services;

/// <summary>TickerQ 自动交易调度入口：把到点的配置编号交给自动交易引擎执行一轮决策。</summary>
/// <param name="engine">自动交易决策引擎，内部以租约防止同配置重叠执行。</param>
public sealed class AutoTradeJobs(AutoTradeEngine engine) : ITickerFunction<AutoTradeRequest>
{
    /// <summary>由 TickerQ 触发，执行请求中配置的一轮自动交易决策。</summary>
    /// <param name="context">携带配置编号与本次执行编号的调度上下文。</param>
    /// <param name="cancellationToken">宿主停止或调度取消标记。</param>
    /// <returns>本次执行任务。</returns>
    /// <exception cref="InvalidOperationException">调度请求缺少配置编号时抛出。</exception>
    public async Task ExecuteAsync(TickerFunctionContext<AutoTradeRequest> context, CancellationToken cancellationToken = default)
    {
        if (context.Request == null || context.Request.ConfigId <= 0)
        {
            throw new InvalidOperationException("自动交易调度请求缺少配置编号。");
        }

        await engine.RunScheduledAsync(context.Request.ConfigId, context.Id, cancellationToken);
    }
}

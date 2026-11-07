using OpenOrders.Domain.Entities;
using TickerQ.Utilities.Base;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Application.Services;

/// <summary>TickerQ 自动交易调度入口：把到点的配置编号交给自动交易引擎执行一轮决策；授权闸门未放行（过期超免费期或无授权）时跳过本轮，不产生任何订单。</summary>
/// <param name="engine">自动交易决策引擎，内部以租约防止同配置重叠执行。</param>
/// <param name="licenseSettings">读取授权状态缓存的服务，执行前先过授权闸门。</param>
/// <param name="logger">记录闸门跳过的日志。</param>
public sealed class AutoTradeJobs(
    AutoTradeEngine engine,
    LicenseSettingsService licenseSettings,
    ILogger<AutoTradeJobs> logger) : ITickerFunction<AutoTradeRequest>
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

        LicenseStatusView status = await licenseSettings.GetStatusAsync(cancellationToken);
        if (status.GateState is LicenseGateState.Locked or LicenseGateState.NoLicense)
        {
            logger.LogInformation(
                "授权闸门未放行（状态={GateState}），本轮自动交易跳过，配置={ConfigId}",
                status.GateState,
                context.Request.ConfigId);
            return;
        }

        await engine.RunScheduledAsync(context.Request.ConfigId, context.Id, cancellationToken);
    }
}

using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.Utilities;
using TickerQ.Utilities.Base;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Logging;

/// <summary>
/// 定义由 TickerQ 持久化调度的每小时磁盘监控任务，不依赖常驻循环。
/// </summary>
public static class DiskMonitorSchedule
{
    /// <summary>
    /// 系统磁盘监控任务的固定标识，确保应用重启不会重复创建调度记录。
    /// </summary>
    public static readonly Guid TickerId = Guid.Parse("3ff30874-6318-4445-bbd3-9b2243657dae");

    /// <summary>
    /// 注册到 TickerQ 的函数名称。
    /// </summary>
    public const string FunctionName = nameof(DiskMonitorJob);

    /// <summary>
    /// 面向页面展示的五段 Cron 表达式，每小时整点执行。
    /// </summary>
    public const string CronExpression = "0 * * * *";

    /// <summary>
    /// 包含秒字段的 TickerQ Cron 表达式。
    /// </summary>
    public const string TickerExpression = "0 0 * * * *";

    /// <summary>
    /// 系统任务名称。
    /// </summary>
    public const string DisplayName = "服务器磁盘监控";

    /// <summary>
    /// 系统任务用途说明。
    /// </summary>
    public const string Description = "每小时检查应用所在磁盘使用率，达到设定阈值（默认 90%，可在配置中修改）时通过微信和邮件通知，同一次超限 24 小时内只通知一次。";
}

/// <summary>
/// TickerQ 磁盘监控函数请求；检查参数由固定服务提供，不接受外部输入。
/// </summary>
public sealed record DiskMonitorRequest;

/// <summary>
/// 由 TickerQ 每小时触发一次磁盘检查。
/// </summary>
/// <param name="scheduler">负责注册和执行磁盘监控任务的调度服务。</param>
public sealed class DiskMonitorJob(DiskMonitorScheduler scheduler) : ITickerFunction<DiskMonitorRequest>
{
    /// <summary>
    /// 执行一次磁盘检查，并把检查结果写入应用日志。
    /// </summary>
    /// <param name="context">TickerQ 提供的本次执行上下文。</param>
    /// <param name="cancellationToken">宿主取消标记。</param>
    /// <returns>磁盘检查任务。</returns>
    public async Task ExecuteAsync(
        TickerFunctionContext<DiskMonitorRequest> context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        await scheduler.RunNowAsync(cancellationToken);
    }
}

/// <summary>
/// 初始化并执行固定磁盘监控任务；调度记录通过 TickerQ 的 Cron 表持久化。
/// </summary>
/// <param name="database">包含 TickerQ 调度记录的主数据库。</param>
/// <param name="monitor">执行磁盘检查并发送告警的服务。</param>
/// <param name="logger">记录任务运行结果。</param>
public sealed class DiskMonitorScheduler(
    OpenOrdersDbContext database,
    DiskMonitorService monitor,
    ILogger<DiskMonitorScheduler> logger)
{
    /// <summary>
    /// 确保 TickerQ 中存在唯一的每小时磁盘监控计划，并在本次启动时立即检查一次，
    /// 使磁盘已经超限时部署后无需等待整点即可收到告警。
    /// </summary>
    /// <param name="cancellationToken">应用启动取消标记。</param>
    /// <returns>初始化和首次检查任务。</returns>
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await EnsureScheduleAsync(cancellationToken);
        await RunNowAsync(cancellationToken);
    }

    /// <summary>
    /// 立即执行一次磁盘检查并记录结果。
    /// </summary>
    /// <param name="cancellationToken">执行取消标记。</param>
    /// <returns>本次检查结果。</returns>
    public async Task<DiskMonitorResult> RunNowAsync(CancellationToken cancellationToken)
    {
        DiskMonitorResult result = await monitor.CheckAsync(cancellationToken);
        logger.LogInformation(
            "磁盘监控执行完成，使用率={UsagePercent}，超限={OverThreshold}，微信已发={WeixinSent}，邮件已发={EmailSent}，说明={Note}",
            result.Snapshot?.UsagePercent,
            result.OverThreshold,
            result.WeixinSent,
            result.EmailSent,
            result.Note);
        return result;
    }

    /// <summary>
    /// 创建或修复固定系统任务，使升级前缺失或禁用的监控计划自动恢复。
    /// </summary>
    /// <param name="cancellationToken">数据库写入取消标记。</param>
    /// <returns>调度记录初始化任务。</returns>
    private async Task EnsureScheduleAsync(CancellationToken cancellationToken)
    {
        byte[] request = TickerHelper.CreateTickerRequest(new DiskMonitorRequest());
        CronTickerEntity? schedule = await database.Set<CronTickerEntity>()
            .SingleOrDefaultAsync(item => item.Id == DiskMonitorSchedule.TickerId, cancellationToken);
        if (schedule == null)
        {
            database.Set<CronTickerEntity>().Add(new CronTickerEntity
            {
                Id = DiskMonitorSchedule.TickerId,
                Function = DiskMonitorSchedule.FunctionName,
                Description = DiskMonitorSchedule.DisplayName,
                Expression = DiskMonitorSchedule.TickerExpression,
                Request = request,
                Retries = 0,
                RetryIntervals = [],
                IsEnabled = true,
            });
        }
        else
        {
            schedule.Function = DiskMonitorSchedule.FunctionName;
            schedule.Description = DiskMonitorSchedule.DisplayName;
            schedule.Expression = DiskMonitorSchedule.TickerExpression;
            schedule.Request = request;
            schedule.Retries = 0;
            schedule.RetryIntervals = [];
            schedule.IsEnabled = true;
            schedule.IsSystemPaused = false;
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}

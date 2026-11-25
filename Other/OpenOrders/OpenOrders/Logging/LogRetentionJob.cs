using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.Utilities;
using TickerQ.Utilities.Base;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Logging;

/// <summary>
/// 定义由 TickerQ 持久化调度的每日日志保留任务，不依赖常驻循环或数据库专用 SQL。
/// </summary>
public static class LogRetentionSchedule
{
    /// <summary>
    /// 系统日志清理任务的固定标识，确保应用重启不会重复创建调度记录。
    /// </summary>
    public static readonly Guid TickerId = Guid.Parse("45f8ff3b-6591-4feb-8dec-9f836be3de24");

    /// <summary>
    /// 注册到 TickerQ 的函数名称。
    /// </summary>
    public const string FunctionName = nameof(LogRetentionJob);

    /// <summary>
    /// 面向页面展示的五段 Cron 表达式，每天北京时间 03:00 执行。
    /// </summary>
    public const string CronExpression = "0 3 * * *";

    /// <summary>
    /// 包含秒字段的 TickerQ Cron 表达式。
    /// </summary>
    public const string TickerExpression = "0 0 3 * * *";

    /// <summary>
    /// 系统任务名称。
    /// </summary>
    public const string DisplayName = "日志保留清理";

    /// <summary>
    /// 系统任务用途说明。
    /// </summary>
    public const string Description = "每天北京时间 03:00 清理请求日志和应用日志，每类只保留最新 10,000 条，并截断日志数据库的 WAL 文件。";
}

/// <summary>
/// TickerQ 日志清理函数请求；清理参数由固定服务提供，不接受模型或请求体输入。
/// </summary>
public sealed record LogRetentionRequest;

/// <summary>
/// 由 TickerQ 每日触发日志保留清理。
/// </summary>
/// <param name="scheduler">负责注册、执行和查询日志清理任务的调度服务。</param>
public sealed class LogRetentionJob(LogRetentionScheduler scheduler) : ITickerFunction<LogRetentionRequest>
{
    /// <summary>
    /// 执行一次日志清理，并把删除数量写入应用日志。
    /// </summary>
    /// <param name="context">TickerQ 提供的本次执行上下文。</param>
    /// <param name="cancellationToken">宿主取消标记。</param>
    /// <returns>清理任务。</returns>
    public async Task ExecuteAsync(
        TickerFunctionContext<LogRetentionRequest> context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        await scheduler.RunNowAsync(cancellationToken);
    }
}

/// <summary>
/// 初始化并查询固定日志清理任务，同时通过 EF Core 执行不受数据库类型限制的清理和状态读取。
/// </summary>
/// <param name="database">包含 TickerQ 调度记录的主数据库。</param>
/// <param name="retention">请求日志和应用日志清理服务。</param>
/// <param name="applicationLogs">用于统计当前应用日志数量的数据库上下文。</param>
/// <param name="clock">提供当前 UTC 时间。</param>
/// <param name="logger">记录启动清理和任务运行结果。</param>
public sealed class LogRetentionScheduler(
    OpenOrdersDbContext database,
    LogRetentionService retention,
    ApplicationLogDbContext applicationLogs,
    TimeProvider clock,
    ILogger<LogRetentionScheduler> logger)
{
    /// <summary>
    /// 确保 TickerQ 中存在唯一的每日日志清理计划，并在本次启动时立即执行一次清理。
    /// </summary>
    /// <param name="cancellationToken">应用启动取消标记。</param>
    /// <returns>初始化和首次清理任务。</returns>
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await EnsureScheduleAsync(cancellationToken);
        await RunNowAsync(cancellationToken);
    }

    /// <summary>
    /// 立即执行一次保留清理并记录结果。
    /// </summary>
    /// <param name="cancellationToken">执行取消标记。</param>
    /// <returns>两类日志实际删除数量。</returns>
    public async Task<LogRetentionResult> RunNowAsync(CancellationToken cancellationToken)
    {
        LogRetentionResult result = await retention.CleanupAsync(
            LogRetentionService.DefaultKeepLatest,
            cancellationToken);
        logger.LogInformation(
            "日志保留清理完成，请求日志删除={RequestLogsDeleted}，应用日志删除={ApplicationLogsDeleted}",
            result.RequestLogsDeleted,
            result.ApplicationLogsDeleted);
        return result;
    }

    /// <summary>
    /// 读取系统日志清理任务的持久化调度状态和最近一次计划执行结果。
    /// </summary>
    /// <param name="cancellationToken">查询取消标记。</param>
    /// <returns>面向定时任务页面的系统任务摘要。</returns>
    public async Task<SystemScheduledTaskDto> GetStatusAsync(CancellationToken cancellationToken)
    {
        CronTickerEntity? schedule = await database.Set<CronTickerEntity>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == LogRetentionSchedule.TickerId, cancellationToken);
        CronTickerOccurrenceEntity<CronTickerEntity>? lastRun = await database
            .Set<CronTickerOccurrenceEntity<CronTickerEntity>>()
            .AsNoTracking()
            .Where(item => item.CronTickerId == LogRetentionSchedule.TickerId)
            .OrderByDescending(item => item.ExecutionTime)
            .FirstOrDefaultAsync(cancellationToken);
        DateTime now = clock.GetUtcNow().UtcDateTime;
        int applicationLogCount = await applicationLogs.Events.CountAsync(cancellationToken);
        int requestLogCount = await database.RequestLogs.CountAsync(cancellationToken);
        bool enabled = schedule?.IsEnabled == true;
        return new SystemScheduledTaskDto
        {
            Id = LogRetentionSchedule.TickerId,
            Name = LogRetentionSchedule.DisplayName,
            Description = LogRetentionSchedule.Description,
            Schedule = LogRetentionSchedule.CronExpression,
            TimeZoneId = "Asia/Shanghai",
            NextRunUtc = enabled ? AiScheduledTaskService.NextOccurrence(LogRetentionSchedule.CronExpression, now) : null,
            LastRunUtc = lastRun?.ExecutedAt,
            Enabled = enabled,
            Status = !enabled
                ? "disabled"
                : !string.IsNullOrWhiteSpace(lastRun?.ExceptionMessage)
                    ? "failed"
                    : lastRun?.ExecutedAt.HasValue == true ? "completed" : "scheduled",
            LastError = lastRun?.ExceptionMessage,
            CurrentApplicationLogCount = applicationLogCount,
            CurrentRequestLogCount = requestLogCount,
            KeepLatest = LogRetentionService.DefaultKeepLatest
        };
    }

    /// <summary>
    /// 创建或修复固定系统任务，使升级前缺失或禁用的清理计划自动恢复。
    /// </summary>
    /// <param name="cancellationToken">数据库写入取消标记。</param>
    /// <returns>调度记录初始化任务。</returns>
    private async Task EnsureScheduleAsync(CancellationToken cancellationToken)
    {
        byte[] request = TickerHelper.CreateTickerRequest(new LogRetentionRequest());
        CronTickerEntity? schedule = await database.Set<CronTickerEntity>()
            .SingleOrDefaultAsync(item => item.Id == LogRetentionSchedule.TickerId, cancellationToken);
        if (schedule == null)
        {
            database.Set<CronTickerEntity>().Add(new CronTickerEntity
            {
                Id = LogRetentionSchedule.TickerId,
                Function = LogRetentionSchedule.FunctionName,
                Description = LogRetentionSchedule.DisplayName,
                Expression = LogRetentionSchedule.TickerExpression,
                Request = request,
                Retries = 0,
                RetryIntervals = [],
                IsEnabled = true,
            });
        }
        else
        {
            schedule.Function = LogRetentionSchedule.FunctionName;
            schedule.Description = LogRetentionSchedule.DisplayName;
            schedule.Expression = LogRetentionSchedule.TickerExpression;
            schedule.Request = request;
            schedule.Retries = 0;
            schedule.RetryIntervals = [];
            schedule.IsEnabled = true;
            schedule.IsSystemPaused = false;
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}

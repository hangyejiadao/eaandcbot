using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Domain.Entities;
using OpenOrders.Application.Services;
using OpenOrders.Logging;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户的定时任务查询和执行控制接口。</summary>
/// <param name="scheduledTasks">任务查询与调度服务。</param>
/// <param name="jobs">立即执行任务的 TickerQ 作业。</param>
/// <param name="logRetention">应用内置日志清理任务的调度和状态服务。</param>
[ApiController]
[Authorize]
[Route("api/scheduled-tasks")]
public sealed class ScheduledTasksController(
    AiScheduledTaskService scheduledTasks,
    AiScheduledTaskJobs jobs,
    LogRetentionScheduler logRetention) : ControllerBase
{
    /// <summary>读取当前用户的一页定时任务。</summary>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页任务数。</param>
    /// <param name="snapshotUtc">可选翻页快照。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>定时任务分页结果。</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPage(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = AiScheduledTaskService.DefaultPageSize,
        [FromQuery] DateTimeOffset? snapshotUtc = null,
        CancellationToken cancellationToken = default)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        AiScheduledTaskPage page = await scheduledTasks.ListPageAsync(
            owner,
            pageNumber,
            pageSize,
            snapshotUtc,
            cancellationToken);
        SystemScheduledTaskDto logRetentionTask = await logRetention.GetStatusAsync(cancellationToken);
        return Ok(new ScheduledTaskPageDto
        {
            Tasks = page.Tasks.Select(Map).ToArray(),
            PageNumber = page.PageNumber,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
            TotalPages = page.TotalPages,
            SnapshotUtc = page.SnapshotUtc,
            SystemTasks = [logRetentionTask]
        });
    }

    /// <summary>立即执行应用内置的日志保留清理任务。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>本次清理删除的两类日志数量。</returns>
    [HttpPost("system/log-retention/run-now")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RunLogRetention(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        LogRetentionResult result = await logRetention.RunNowAsync(cancellationToken);
        return Ok(new ScheduledTaskOperationDto(
            true,
            $"日志清理完成：请求日志删除 {result.RequestLogsDeleted} 条，应用日志删除 {result.ApplicationLogsDeleted} 条。"));
    }
    /// <summary>读取当前用户单个任务的最近执行结果。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>最近结果和错误；不存在或无权访问时返回未找到。</returns>
    [HttpGet("{id:guid}/result")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetResult(Guid id, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return BadRequest();
        }

        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        AiScheduledTask? task = await scheduledTasks.GetAsync(owner, id, cancellationToken);
        return task == null
            ? NotFound()
            : Ok(new { result = task.LastResult, error = task.LastError });
    }

    /// <summary>取消当前用户尚未执行完成的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>操作反馈；任务不存在或无权访问时返回未找到。</returns>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return BadRequest();
        }

        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        bool cancelled = await scheduledTasks.CancelAsync(owner, id, cancellationToken);
        return cancelled
            ? Ok(new ScheduledTaskOperationDto(true, "任务已取消后续执行。正在执行的操作不会被强行中断，可能仍会完成。"))
            : NotFound();
    }

    /// <summary>立即执行当前用户允许执行的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>操作反馈；任务不存在或无权访问时返回未找到。</returns>
    [HttpPost("{id:guid}/run-now")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunNow(Guid id, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return BadRequest();
        }

        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        AiScheduledTask? task = await scheduledTasks.GetAsync(owner, id, cancellationToken);
        if (task == null)
        {
            return NotFound();
        }

        if (!task.Enabled)
        {
            return Ok(new ScheduledTaskOperationDto(false, "任务已取消或已完成，不能立即执行。"));
        }

        bool executed = await jobs.RunAsync(id, Guid.NewGuid(), cancellationToken);
        return Ok(new ScheduledTaskOperationDto(
            executed,
            executed ? "任务已立即执行，结果已保存。" : "任务当前正在执行，未重复启动。"));
    }

    /// <summary>永久删除当前用户已停止的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>操作反馈；任务不存在或无权访问时返回未找到。</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return BadRequest();
        }

        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        AiScheduledTask? task = await scheduledTasks.GetAsync(owner, id, cancellationToken);
        if (task == null)
        {
            return NotFound();
        }

        if (task.Status == "running")
        {
            return Ok(new ScheduledTaskOperationDto(false, "任务正在执行，完成后才能永久删除。"));
        }

        bool deleted = await scheduledTasks.DeleteAsync(owner, id, cancellationToken);
        return deleted
            ? Ok(new ScheduledTaskOperationDto(true, "任务已永久删除。"))
            : NotFound();
    }

    /// <summary>将任务实体映射为不包含完整指令和结果的列表摘要。</summary>
    /// <param name="task">待映射的任务实体。</param>
    /// <returns>安全的任务摘要。</returns>
    private static ScheduledTaskSummaryDto Map(AiScheduledTask task)
    {
        return new ScheduledTaskSummaryDto
        {
            Id = task.Id,
            Name = task.Name,
            Kind = task.Kind,
            Delivery = task.Delivery,
            Schedule = task.Schedule,
            TimeZoneId = task.TimeZoneId,
            NextRunUtc = task.NextRunUtc,
            LastRunUtc = task.LastRunUtc,
            Enabled = task.Enabled,
            Status = task.Status,
            ConversationId = task.ConversationId,
            LastError = task.LastError
        };
    }
}
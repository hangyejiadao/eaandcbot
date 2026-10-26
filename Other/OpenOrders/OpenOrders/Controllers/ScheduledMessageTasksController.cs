using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Domain.Entities;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户定时微信消息任务的配置界面接口，支持新增、查询、编辑。</summary>
/// <param name="scheduledTasks">任务校验、保存与调度服务。</param>
/// <param name="logger">记录参数校验异常及完整堆栈的诊断日志。</param>
[ApiController]
[Authorize]
[Route("api/scheduled-message-tasks")]
public sealed class ScheduledMessageTasksController(
    AiScheduledTaskService scheduledTasks,
    ILogger<ScheduledMessageTasksController> logger) : ControllerBase
{
    /// <summary>读取当前用户的一页定时微信消息任务。</summary>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页任务数。</param>
    /// <param name="snapshotUtc">可选翻页快照。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>只包含 message 类型任务的分页结果。</returns>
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
            cancellationToken,
            kind: "message");
        return Ok(new ScheduledTaskPageDto
        {
            Tasks = page.Tasks.Select(Map).ToArray(),
            PageNumber = page.PageNumber,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
            TotalPages = page.TotalPages,
            SnapshotUtc = page.SnapshotUtc,
            SystemTasks = []
        });
    }

    /// <summary>读取当前用户单个定时微信消息任务的完整配置，供配置界面编辑。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>任务名称、消息内容和 Cron；不存在、无权访问或不是消息任务时返回未找到。</returns>
    [HttpGet("{id:guid}/detail")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDetail(Guid id, CancellationToken cancellationToken)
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
        if (task == null || task.Kind != "message")
        {
            return NotFound();
        }

        return Ok(new ScheduledMessageTaskDetailDto
        {
            Id = task.Id,
            Name = task.Name,
            Message = task.Prompt,
            Cron = task.Schedule,
            Enabled = task.Enabled,
            Status = task.Status,
            NextRunUtc = task.NextRunUtc,
            LastRunUtc = task.LastRunUtc,
            LastError = task.LastError
        });
    }

    /// <summary>新增当前用户的定时微信消息任务，保存后由内置 TickerQ 按 Cron 投递。</summary>
    /// <param name="input">任务名称、消息内容和 Cron 表达式。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>创建反馈和新任务编号；参数无效时返回说明。</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] ScheduledMessageTaskInputDto input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            AiScheduledTask task = await scheduledTasks.CreateMessageTaskAsync(
                owner, input.Name, input.Message, input.Cron, cancellationToken);
            return Ok(new ScheduledMessageTaskOperationDto(true, $"定时微信消息「{task.Name}」已创建。", task.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "创建定时微信消息任务参数无效，用户={UserName}", owner);
            return BadRequest(new ScheduledMessageTaskOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>修改当前用户的定时微信消息任务的名称、内容、Cron 和启用状态。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="input">新的任务名称、消息内容、Cron 表达式和启用状态。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>修改反馈；任务不存在、无权访问或不是消息任务时返回未找到。</returns>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] ScheduledMessageTaskInputDto input,
        CancellationToken cancellationToken)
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

        try
        {
            AiScheduledTask? task = await scheduledTasks.UpdateMessageTaskAsync(
                owner, id, input.Name, input.Message, input.Cron, input.Enabled, cancellationToken);
            return task == null
                ? NotFound(new ScheduledMessageTaskOperationDto(false, "任务不存在或没有访问权限。", null))
                : Ok(new ScheduledMessageTaskOperationDto(true, $"定时微信消息「{task.Name}」已保存。", task.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "修改定时微信消息任务参数无效，用户={UserName}，任务编号={TaskId}", owner, id);
            return BadRequest(new ScheduledMessageTaskOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>将消息任务实体映射为不包含消息正文的列表摘要。</summary>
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

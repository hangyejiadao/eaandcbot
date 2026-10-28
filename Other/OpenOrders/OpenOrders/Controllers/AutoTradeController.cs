using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.AutoTrade;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户的大模型自动交易配置接口：配置增删改查、表单候选项、运行记录与手动触发。</summary>
/// <param name="autoTrade">自动交易配置管理服务。</param>
/// <param name="engine">自动交易决策引擎，供页面手动触发一轮。</param>
/// <param name="database">读取手动触发后的最新运行记录。</param>
/// <param name="logger">记录参数校验异常及完整堆栈的诊断日志。</param>
[ApiController]
[Authorize]
[Route("api/auto-trade")]
public sealed class AutoTradeController(
    AutoTradeService autoTrade,
    AutoTradeEngine engine,
    OpenOrdersDbContext database,
    ILogger<AutoTradeController> logger) : ControllerBase
{
    /// <summary>读取当前用户的全部自动交易配置。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>按名称排序的配置列表。</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetList(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        IReadOnlyList<AutoTradeConfigDto> items = await autoTrade.ListAsync(owner, cancellationToken);
        return Ok(items);
    }

    /// <summary>读取配置表单所需的候选项（提供商与模型、Skill、交易策略）。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>表单候选项集合。</returns>
    [HttpGet("options")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetOptions(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        AutoTradeOptionsDto options = await autoTrade.GetOptionsAsync(owner, cancellationToken);
        return Ok(options);
    }

    /// <summary>新增当前用户的一条自动交易配置。</summary>
    /// <param name="input">配置表单内容。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>创建反馈和新配置编号；参数无效时返回说明。</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] AutoTradeConfigInputDto input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            AutoTradeConfig config = await autoTrade.CreateAsync(owner, input, cancellationToken);
            return Ok(new AutoTradeOperationDto(true, $"自动交易配置「{config.Name}」已创建。", config.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "创建自动交易配置参数无效，用户={UserName}", owner);
            return BadRequest(new AutoTradeOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>修改当前用户的一条自动交易配置。</summary>
    /// <param name="id">配置编号。</param>
    /// <param name="input">新的配置内容。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>修改反馈；配置不存在或无权访问时返回未找到。</returns>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] AutoTradeConfigInputDto input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            AutoTradeConfig? config = await autoTrade.UpdateAsync(owner, id, input, cancellationToken);
            if (config == null)
            {
                return NotFound(new AutoTradeOperationDto(false, "配置不存在或没有访问权限。", null));
            }

            return Ok(new AutoTradeOperationDto(true, $"自动交易配置「{config.Name}」已保存。", config.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "修改自动交易配置参数无效，用户={UserName}，配置编号={ConfigId}", owner, id);
            return BadRequest(new AutoTradeOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>删除当前用户的一条自动交易配置及其调度记录；历史运行记录保留。</summary>
    /// <param name="id">配置编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>删除反馈；配置不存在或无权访问时返回未找到。</returns>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        bool deleted = await autoTrade.DeleteAsync(owner, id, cancellationToken);
        return deleted
            ? Ok(new AutoTradeOperationDto(true, "自动交易配置已删除。", id))
            : NotFound(new AutoTradeOperationDto(false, "配置不存在或没有访问权限。", null));
    }

    /// <summary>恢复被自动暂停的配置，清除连续失败计数后调度按原周期继续。</summary>
    /// <param name="id">配置编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>恢复反馈；配置不存在或无权访问时返回未找到。</returns>
    [HttpPost("{id:int}/resume")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resume(int id, CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        bool resumed = await autoTrade.ResumeAsync(owner, id, cancellationToken);
        return resumed
            ? Ok(new AutoTradeOperationDto(true, "已恢复，调度将按原周期继续运行。", id))
            : NotFound(new AutoTradeOperationDto(false, "配置不存在或没有访问权限。", null));
    }

    /// <summary>立即手动执行一轮决策（忽略启用与暂停状态），返回本轮最新运行记录摘要。</summary>
    /// <param name="id">配置编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>本轮结果反馈；配置不存在、正在运行或无权访问时给出相应说明。</returns>
    [HttpPost("{id:int}/run-now")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunNow(int id, CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        bool exists = await database.AutoTradeConfigs
            .AsNoTracking()
            .AnyAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (!exists)
        {
            return NotFound(new AutoTradeOperationDto(false, "配置不存在或没有访问权限。", null));
        }

        bool ran = await engine.RunManualAsync(id, Guid.NewGuid(), cancellationToken);
        if (!ran)
        {
            return Ok(new AutoTradeOperationDto(false, "该配置正在运行中，本次手动触发已跳过。", id));
        }

        AutoTradeRunLog? latest = await database.AutoTradeRunLogs
            .AsNoTracking()
            .Where(item => item.ConfigId == id && item.UserName == owner)
            .OrderByDescending(item => item.StartedUtc)
            .FirstOrDefaultAsync(cancellationToken);
        string message = latest == null
            ? "本轮已执行。"
            : $"本轮结果：{latest.Outcome}。{latest.Error ?? latest.RiskNote}";
        return Ok(new AutoTradeOperationDto(latest?.Outcome != "failed", message, id));
    }

    /// <summary>分页读取某条配置的运行记录。</summary>
    /// <param name="id">配置编号。</param>
    /// <param name="page">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>当前页运行记录与总数。</returns>
    [HttpGet("{id:int}/logs")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetLogs(
        int id,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        AutoTradeRunLogPageDto result = await autoTrade.ListLogsAsync(owner, id, page, pageSize, cancellationToken);
        return Ok(result);
    }
}

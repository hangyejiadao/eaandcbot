using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Services;
using OpenOrders.Application.TradingStrategies;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户交易策略的配置接口；策略用于开仓时必选的复盘标注。</summary>
/// <param name="strategies">策略校验与保存服务。</param>
/// <param name="logger">记录参数校验异常及完整堆栈的诊断日志。</param>
[ApiController]
[Authorize]
[Route("api/trading-strategies")]
public sealed class TradingStrategiesController(
    TradingStrategyService strategies,
    ILogger<TradingStrategiesController> logger) : ControllerBase
{
    /// <summary>读取当前用户的策略列表；开仓页传 enabledOnly=true 时只返回已启用策略。</summary>
    /// <param name="enabledOnly">是否只返回已启用策略。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>按名称排序的策略列表。</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetList(
        [FromQuery] bool enabledOnly,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        IReadOnlyList<TradingStrategy> items = await strategies.ListAsync(owner, enabledOnly, cancellationToken);
        return Ok(items.Select(Map).ToArray());
    }

    /// <summary>新增当前用户的一条策略。</summary>
    /// <param name="input">策略名称、说明与启用状态。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>创建反馈和新策略编号；参数无效时返回说明。</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] TradingStrategyInputDto input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            TradingStrategy strategy = await strategies.CreateAsync(owner, input, cancellationToken);
            return Ok(new TradingStrategyOperationDto(true, $"策略「{strategy.Name}」已创建。", strategy.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "创建策略参数无效，用户={UserName}", owner);
            return BadRequest(new TradingStrategyOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>修改当前用户的一条策略。</summary>
    /// <param name="id">策略编号。</param>
    /// <param name="input">新的策略内容。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>修改反馈；策略不存在或无权访问时返回未找到。</returns>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] TradingStrategyInputDto input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            TradingStrategy? strategy = await strategies.UpdateAsync(owner, id, input, cancellationToken);
            if (strategy == null)
            {
                return NotFound(new TradingStrategyOperationDto(false, "策略不存在或没有访问权限。", null));
            }

            return Ok(new TradingStrategyOperationDto(true, $"策略「{strategy.Name}」已保存。", strategy.Id));
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "修改策略参数无效，用户={UserName}，策略编号={StrategyId}", owner, id);
            return BadRequest(new TradingStrategyOperationDto(false, exception.Message, null));
        }
    }

    /// <summary>删除当前用户的一条策略；历史订单记录保留名称快照，不受影响。</summary>
    /// <param name="id">策略编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>删除反馈；策略不存在或无权访问时返回未找到。</returns>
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

        bool deleted = await strategies.DeleteAsync(owner, id, cancellationToken);
        if (!deleted)
        {
            return NotFound(new TradingStrategyOperationDto(false, "策略不存在或没有访问权限。", null));
        }

        return Ok(new TradingStrategyOperationDto(true, "策略已删除。", id));
    }

    /// <summary>把策略实体映射为列表视图。</summary>
    /// <param name="strategy">策略实体。</param>
    /// <returns>策略列表项。</returns>
    private static TradingStrategyDto Map(TradingStrategy strategy)
    {
        return new TradingStrategyDto
        {
            Id = strategy.Id,
            Name = strategy.Name,
            Description = strategy.Description,
            Enabled = strategy.Enabled,
            CreatedUtc = strategy.CreatedUtc,
            UpdatedUtc = strategy.UpdatedUtc
        };
    }
}

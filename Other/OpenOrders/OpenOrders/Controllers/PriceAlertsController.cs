using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供价格提醒接口：图表页据此增删查当前用户的提醒，触发与推送由后台监控服务完成。</summary>
/// <param name="alerts">管理价格提醒增删查的服务。</param>
/// <param name="logger">价格提醒接口诊断日志。</param>
public sealed class PriceAlertsController(
    PriceAlertService alerts,
    ILogger<PriceAlertsController> logger) : ControllerBase
{
    /// <summary>读取当前用户的全部价格提醒，活跃在前。</summary>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>提醒列表；未登录时返回 401。</returns>
    [HttpGet("api/price-alerts")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        IReadOnlyList<PriceAlertDto> result = await alerts.ListAsync(owner, cancellationToken);
        return Ok(result);
    }

    /// <summary>为当前用户新建一条价格提醒并进入后台监控。</summary>
    /// <param name="request">品种、方向、目标价与可选备注。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>新建的提醒；入参不合法时返回 400，未登录时返回 401。</returns>
    [HttpPost("api/price-alerts")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] CreatePriceAlertRequest request,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            PriceAlertDto result = await alerts.CreateAsync(
                owner,
                request.Symbol,
                request.Condition,
                request.TargetPrice,
                request.Note,
                cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "创建价格提醒失败，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
    }

    /// <summary>删除当前用户的一条价格提醒。</summary>
    /// <param name="id">待删除提醒的编号。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>删除成功返回 200；提醒不存在或不属于当前用户时返回 404，未登录时返回 401。</returns>
    [HttpDelete("api/price-alerts/{id:int}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        bool deleted = await alerts.DeleteAsync(owner, id, cancellationToken);
        if (!deleted)
        {
            return NotFound(new { error = "提醒不存在或已删除。" });
        }

        return Ok(new { id });
    }
}

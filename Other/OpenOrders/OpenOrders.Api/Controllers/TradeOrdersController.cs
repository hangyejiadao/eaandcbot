using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.TradeOrders;

namespace OpenOrders.Api.Controllers;

/// <summary>提供当前用户的交易记录只读接口。</summary>
/// <param name="queries">交易记录应用层查询服务。</param>
[ApiController]
[Authorize]
[Route("api/trade-orders")]
public sealed class TradeOrdersController(ITradeOrderQueryService queries) : ControllerBase
{
    /// <summary>读取当前用户的一页交易记录。</summary>
    /// <param name="search">可选的品种或操作筛选文本。</param>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>当前用户交易记录的分页结果。</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPage(
        [FromQuery] string? search,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = TradeOrderQueryService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        return Ok(await queries.GetPageAsync(
            userName,
            search,
            pageNumber,
            pageSize,
            cancellationToken));
    }

    /// <summary>读取当前用户的一笔交易记录详情。</summary>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>交易记录详情；不存在或不属于当前用户时返回未找到。</returns>
    [HttpGet("{id:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        TradeOrderRecordDto? record = await queries.GetAsync(userName, id, cancellationToken);
        return record == null ? NotFound() : Ok(record);
    }
}

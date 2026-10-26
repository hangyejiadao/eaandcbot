using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.RequestLogs;

namespace OpenOrders.Controllers;

/// <summary>提供登录用户可以查看的 HTTP 请求审计日志接口。</summary>
/// <param name="queries">请求日志应用层查询服务。</param>
[ApiController]
[Authorize]
[Route("api/request-logs")]
public sealed class RequestLogsController(IRequestLogQueryService queries) : ControllerBase
{
    /// <summary>按路径、TraceId、方法和错误状态读取一页请求日志。</summary>
    /// <param name="search">可选的请求路径筛选文本。</param>
    /// <param name="traceId">可选的精确请求跟踪标识。</param>
    /// <param name="method">可选的 HTTP 方法。</param>
    /// <param name="errorsOnly">是否仅返回错误请求。</param>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页日志数。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>请求日志分页结果。</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPage(
        [FromQuery] string? search,
        [FromQuery] string? traceId,
        [FromQuery] string? method,
        [FromQuery] bool errorsOnly = false,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = RequestLogQueryService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        return Ok(await queries.GetPageAsync(
            search,
            traceId,
            method,
            errorsOnly,
            pageNumber,
            pageSize,
            cancellationToken));
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.RequestLogs;
using OpenOrders.Domain.Common;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>从 API 读取需要登录才能查看的请求日志分页数据。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class RequestLogsModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>获取当前页的请求日志。</summary>
    public IReadOnlyList<RequestLogDto> Logs { get; private set; } = [];

    /// <summary>获取或设置请求路径筛选文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    /// <summary>获取或设置用于精确关联请求日志与 Serilog 事件的 TraceId。</summary>
    [BindProperty(SupportsGet = true)]
    public string? TraceId { get; set; }

    /// <summary>获取或设置 HTTP 方法筛选值。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Method { get; set; }

    /// <summary>获取或设置是否仅显示错误请求。</summary>
    [BindProperty(SupportsGet = true)]
    public bool ErrorsOnly { get; set; }

    /// <summary>获取或设置从 1 开始的页码。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>获取当前筛选条件的日志总数。</summary>
    public int TotalCount { get; private set; }

    /// <summary>获取总页数；空结果也返回一页。</summary>
    public int TotalPages { get; private set; } = 1;

    /// <summary>从 API 读取请求日志分页结果。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>请求日志页面。</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        PagedResult<RequestLogDto> page = await api.GetRequestLogPageAsync(
            Search,
            TraceId,
            Method,
            ErrorsOnly,
            PageNumber,
            RequestLogQueryService.DefaultPageSize,
            cancellationToken);
        Logs = page.Items;
        PageNumber = page.PageNumber;
        TotalCount = page.TotalCount;
        TotalPages = page.TotalPages;
    }
}
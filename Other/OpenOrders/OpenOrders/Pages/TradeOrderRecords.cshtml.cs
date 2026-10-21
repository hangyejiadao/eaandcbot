using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Common;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>按当前登录用户从 API 读取交易记录分页数据。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class TradeOrderRecordsModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>每页显示的交易记录数。</summary>
    public const int PageSize = TradeOrderQueryService.DefaultPageSize;

    /// <summary>获取当前页的交易记录。</summary>
    public IReadOnlyList<TradeOrderRecordDto> Records { get; private set; } = [];

    /// <summary>获取或设置交易品种或操作筛选文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    /// <summary>获取或设置从 1 开始的页码。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>获取当前筛选条件的记录总数。</summary>
    public int TotalCount { get; private set; }

    /// <summary>获取总页数；空结果也返回一页。</summary>
    public int TotalPages { get; private set; } = 1;

    /// <summary>从 API 读取当前用户的交易记录分页结果。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>交易记录页面；未登录时要求登录。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Challenge();
        }

        PagedResult<TradeOrderRecordDto> page = await api.GetTradeOrderPageAsync(
            Search,
            PageNumber,
            PageSize,
            cancellationToken);
        Records = page.Items;
        PageNumber = page.PageNumber;
        TotalCount = page.TotalCount;
        TotalPages = page.TotalPages;
        return Page();
    }
}
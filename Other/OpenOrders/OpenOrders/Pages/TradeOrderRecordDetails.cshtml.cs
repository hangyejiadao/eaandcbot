using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>从 API 读取属于当前登录用户的单笔交易记录详情。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class TradeOrderRecordDetailsModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>获取当前交易记录详情。</summary>
    public TradeOrderRecordDto Record { get; private set; } = null!;

    /// <summary>获取或设置返回列表时保留的页码。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>获取或设置返回列表时保留的筛选文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    /// <summary>调用 API 读取交易记录详情。</summary>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>详情页面；不存在或不属于当前用户时返回未找到。</returns>
    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Challenge();
        }

        TradeOrderRecordDto? record = await api.GetTradeOrderAsync(id, cancellationToken);
        if (record == null)
        {
            return NotFound();
        }

        Record = record;
        return Page();
    }
}
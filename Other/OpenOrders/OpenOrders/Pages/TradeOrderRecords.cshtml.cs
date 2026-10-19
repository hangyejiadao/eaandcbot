using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;

namespace OpenOrders.Pages;

/// <summary>按当前登录用户提供交易提交记录的只读分页查询。</summary>
/// <param name="database">交易记录数据库。</param>
[Authorize]
public sealed class TradeOrderRecordsModel(OpenOrdersDbContext database) : PageModel
{
    /// <summary>每页显示的交易记录数量。</summary>
    public const int PageSize = 20;

    /// <summary>当前页按提交时间和标识倒序排列的记录。</summary>
    public List<TradeOrderRecord> Records { get; private set; } = [];

    /// <summary>交易品种或操作的筛选文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    /// <summary>从一开始的页码，查询时限制在有效范围内。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>当前用户符合筛选条件的记录总数。</summary>
    public int TotalCount { get; private set; }

    /// <summary>总页数，空结果也显示为一页。</summary>
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    /// <summary>只读取当前用户的记录，筛选后在数据库中分页。</summary>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>缺少用户名时要求登录，否则返回分页页面。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Challenge();
        }

        var query = database.TradeOrderRecords.AsNoTracking().Where(record => record.UserName == userName);
        Search = Search?.Trim();
        if (!string.IsNullOrEmpty(Search))
        {
            query = query.Where(record => record.Symbol.Contains(Search) || record.Operation.Contains(Search));
        }

        TotalCount = await query.CountAsync(cancellationToken);
        PageNumber = Math.Clamp(PageNumber, 1, TotalPages);
        Records = await query.OrderByDescending(record => record.CreatedUtc)
            .ThenByDescending(record => record.Id)
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync(cancellationToken);
        return Page();
    }
}

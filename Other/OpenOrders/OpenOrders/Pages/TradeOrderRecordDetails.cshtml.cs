using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;

namespace OpenOrders.Pages;

/// <summary>只读展示属于当前登录用户的单笔交易提交上下文。</summary>
/// <param name="database">交易记录数据库。</param>
[Authorize]
public sealed class TradeOrderRecordDetailsModel(OpenOrdersDbContext database) : PageModel
{
    /// <summary>通过用户归属校验后读取的记录。</summary>
    public TradeOrderRecord Record { get; private set; } = null!;

    /// <summary>返回列表时保留的原页码。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>返回列表时保留的筛选文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    /// <summary>根据编号和用户名共同查询，防止通过修改编号读取其他用户记录。</summary>
    /// <param name="id">交易记录的数据库编号。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>记录不存在或不属于当前用户时返回未找到，否则展示详情。</returns>
    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Challenge();
        }

        var record = await database.TradeOrderRecords.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id && item.UserName == userName, cancellationToken);
        if (record is null)
        {
            return NotFound();
        }

        Record = record;
        return Page();
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;

namespace OpenOrders.Pages;

/// <summary>提供需要登录才能访问的请求日志筛选和分页查询。</summary>
/// <param name="database">请求日志数据库。</param>
[Authorize]
public sealed class RequestLogsModel(OpenOrdersDbContext database) : PageModel
{
    /// <summary>当前页的日志，按请求发生顺序倒序排列。</summary>
    public List<RequestLog> Logs { get; private set; } = [];
    /// <summary>路径搜索文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }
    /// <summary>请求方法筛选，可留空。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Method { get; set; }
    /// <summary>仅显示状态码至少为 400 或存在异常的请求。</summary>
    [BindProperty(SupportsGet = true)]
    public bool ErrorsOnly { get; set; }
    /// <summary>当前页码，从一开始。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;
    /// <summary>符合筛选条件的日志数量。</summary>
    public int TotalCount { get; private set; }
    /// <summary>每页最多显示五十条，总页数至少为一。</summary>
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / 50.0));

    /// <summary>异步读取一页日志，不跟踪实体以减少查询开销。</summary>
    /// <param name="cancellationToken">客户端断开时的取消标记。</param>
    /// <returns>页面数据加载任务。</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var query = database.RequestLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            query = query.Where(log => log.Path.Contains(Search));
        }
        if (!string.IsNullOrWhiteSpace(Method))
        {
            query = query.Where(log => log.Method == Method);
        }
        if (ErrorsOnly)
        {
            query = query.Where(log => log.StatusCode >= 400 || log.ExceptionType != null);
        }
        TotalCount = await query.CountAsync(cancellationToken);
        PageNumber = Math.Clamp(PageNumber, 1, TotalPages);
        Logs = await query.OrderByDescending(log => log.Id)
            .Skip((PageNumber - 1) * 50).Take(50).ToListAsync(cancellationToken);
    }
}

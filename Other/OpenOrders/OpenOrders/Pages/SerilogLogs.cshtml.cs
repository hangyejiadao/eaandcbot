using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Data.Common;
using OpenOrders.Application.Common;
using OpenOrders.Domain.Common;
using OpenOrders.Logging;

namespace OpenOrders.Pages;

/// <summary>向已登录用户展示应用日志，验证筛选条件并提示查询故障。</summary>
/// <param name="queries">通过 EF Core 查询应用日志的服务。</param>
/// <param name="logger">记录查询故障的日志服务。</param>
[Authorize]
public sealed class SerilogLogsModel(SerilogQueryService queries, ILogger<SerilogLogsModel> logger) : PageModel
{
    /// <summary>上海起始日期；普通打开默认今天，指定 TraceId 时默认不限日期。</summary>
    [BindProperty(SupportsGet = true)]
    public DateOnly? StartDate { get; set; }
    /// <summary>上海结束日期且包含当日；指定 TraceId 时默认不限日期。</summary>
    [BindProperty(SupportsGet = true)]
    public DateOnly? EndDate { get; set; }
    /// <summary>精确 TraceId，空值查询全部请求。</summary>
    [BindProperty(SupportsGet = true)]
    public string? TraceId { get; set; }
    /// <summary>精确日志等级，空值查询全部。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Level { get; set; }
    /// <summary>消息、异常、属性和跟踪标识的搜索文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }
    /// <summary>是否仅查询包含异常的日志。</summary>
    [BindProperty(SupportsGet = true)]
    public bool ExceptionsOnly { get; set; }
    /// <summary>当前页码，从 1 开始。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;
    /// <summary>每页显示条数，默认 25，最大 100。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 25;
    /// <summary>包含总数和有效页码的日志查询结果。</summary>
    public PagedResult<SerilogEntry> Result { get; private set; } = new([], 1, 25, 0);

    /// <summary>校验筛选并读取当前页；数据库故障保留完整异常且提示用户。</summary>
    /// <param name="cancellationToken">页面请求取消标记。</param>
    /// <returns>页面加载任务。</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        if (!Request.Query.ContainsKey(nameof(StartDate))
            && !Request.Query.ContainsKey(nameof(EndDate))
            && string.IsNullOrWhiteSpace(TraceId))
        {
            DateOnly today = DateOnly.FromDateTime(ChinaTime.FromUtc(DateTime.UtcNow));
            StartDate = today;
            EndDate = today;
        }
        if (StartDate > EndDate)
        {
            ModelState.AddModelError(string.Empty, "开始日期不能晚于结束日期。");
        }
        if (!string.IsNullOrEmpty(Level) && !new[] { "Verbose", "Debug", "Information", "Warning", "Error", "Fatal" }.Contains(Level))
        {
            ModelState.AddModelError(nameof(Level), "请选择有效的日志等级。");
        }
        if (!ModelState.IsValid)
        {
            return;
        }
        try
        {
            Result = await queries.GetPageAsync(StartDate, EndDate, TraceId, Level, Search, ExceptionsOnly, PageNumber, PageSize, cancellationToken);
            PageNumber = Result.PageNumber;
            PageSize = Result.PageSize;
        }
        catch (Exception exception) when (exception is DbException or IOException)
        {
            logger.LogError(exception, "查询应用日志失败，跟踪标识 {TraceId}", HttpContext.TraceIdentifier);
            ModelState.AddModelError(string.Empty, "日志暂时无法读取，请稍后重试。");
        }
    }
}

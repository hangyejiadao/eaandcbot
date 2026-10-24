using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>通过独立 API 查询和管理当前用户的定时任务。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class ScheduledTasksModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>获取当前页的任务摘要。</summary>
    public IReadOnlyList<ScheduledTaskSummaryDto> Tasks { get; private set; } = [];

    /// <summary>获取所有用户均可查看的应用内置定时任务。</summary>
    public IReadOnlyList<SystemScheduledTaskDto> SystemTasks { get; private set; } = [];

    /// <summary>获取或设置从 1 开始的页码。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>获取或设置每页任务数。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 20;

    /// <summary>获取或设置翻页沿用的 UTC 查询快照。</summary>
    [BindProperty(SupportsGet = true)]
    public DateTimeOffset? SnapshotUtc { get; set; }

    /// <summary>获取当前筛选条件下的任务总数。</summary>
    public int TotalCount { get; private set; }

    /// <summary>获取总页数；空结果也返回一页。</summary>
    public int TotalPages { get; private set; } = 1;

    /// <summary>获取保留完整精度的查询快照参数。</summary>
    public string? SnapshotParameter => SnapshotUtc?.ToString("O", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>获取或设置操作完成后的页面提示。</summary>
    [TempData]
    public string? Notice { get; set; }

    /// <summary>从 API 读取当前用户的任务分页结果。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>任务列表页面；未登录时要求登录。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Challenge();
        }

        Response.Headers.CacheControl = "no-store";
        ScheduledTaskPageDto page = await api.GetScheduledTaskPageAsync(
            PageNumber,
            PageSize,
            SnapshotUtc,
            cancellationToken);
        Tasks = page.Tasks;
        SystemTasks = page.SystemTasks;
        PageNumber = page.PageNumber;
        PageSize = page.PageSize;
        SnapshotUtc = page.SnapshotUtc;
        TotalCount = page.TotalCount;
        TotalPages = page.TotalPages;
        return Page();
    }

    /// <summary>调用 API 立即执行系统日志保留清理任务。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>返回任务列表的重定向。</returns>
    public async Task<IActionResult> OnPostRunLogRetentionAsync(CancellationToken cancellationToken)
    {
        ScheduledTaskOperationDto result = await api.RunLogRetentionAsync(cancellationToken);
        Notice = result.Message;
        return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
    }

    /// <summary>转发 API 请求以读取单个任务的最近执行结果。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码的结果响应。</returns>
    public async Task<IActionResult> OnGetResultAsync(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        ApiResult result = await api.GetScheduledTaskResultAsync(id, cancellationToken);
        return result.ToContentResult();
    }

    /// <summary>调用 API 取消当前用户的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>返回任务列表的重定向。</returns>
    public async Task<IActionResult> OnPostCancelAsync(Guid id, CancellationToken cancellationToken)
    {
        ScheduledTaskOperationDto result = await api.CancelScheduledTaskAsync(id, cancellationToken);
        Notice = result.Message;
        return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
    }

    /// <summary>调用 API 立即执行当前用户的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>返回任务列表的重定向。</returns>
    public async Task<IActionResult> OnPostRunNowAsync(Guid id, CancellationToken cancellationToken)
    {
        ScheduledTaskOperationDto result = await api.RunScheduledTaskAsync(id, cancellationToken);
        Notice = result.Message;
        return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
    }

    /// <summary>调用 API 永久删除当前用户的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>返回任务列表的重定向。</returns>
    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        ScheduledTaskOperationDto result = await api.DeleteScheduledTaskAsync(id, cancellationToken);
        Notice = result.Message;
        return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
    }

    /// <summary>将 UTC 执行时间转换为任务指定时区。</summary>
    /// <param name="utc">数据库中的 UTC 时间。</param>
    /// <param name="timeZoneId">任务保存的 IANA 或 Windows 时区标识。</param>
    /// <returns>包含时区信息的时间文本，或没有时间时的占位文本。</returns>
    public string FormatTime(DateTime? utc, string timeZoneId)
    {
        if (utc == null)
        {
            return "—";
        }

        var value = DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc);
        try
        {
            TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(value, timeZone);
            return $"{local:yyyy-MM-dd HH:mm:ss} ({timeZoneId})";
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            return $"{value:yyyy-MM-dd HH:mm:ss} (UTC)";
        }
    }

    /// <summary>将调度状态值转换为用户可读的中文状态。</summary>
    /// <param name="status">调度服务保存的状态值。</param>
    /// <returns>中文状态；未知状态保留原值。</returns>
    public string StatusLabel(string status)
    {
        return status switch
        {
            "scheduled" => "等待执行",
            "disabled" => "已停用",
            "running" => "执行中",
            "completed" => "已完成",
            "failed" => "执行失败",
            "cancelled" => "已取消",
            _ => status
        };
    }
}
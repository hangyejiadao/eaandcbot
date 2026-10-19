using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using OpenOrders.Data;
using OpenOrders.Services;

namespace OpenOrders.Pages;

/// <summary>让已登录用户查看本人通过 AI 创建的后台任务，并立即执行、取消或永久删除任务。</summary>
/// <param name="scheduledTasks">负责查询、取消和删除任务的调度服务。</param>
[Authorize]
public sealed class ScheduledTasksModel(AiScheduledTaskService scheduledTasks) : PageModel
{
    /// <summary>当前页本人的任务摘要，按创建时间和唯一标识倒序；完整执行结果按需读取。</summary>
    public IReadOnlyList<AiScheduledTask> Tasks { get; private set; } = [];

    /// <summary>从一开始的任务页码，查询后限制在有效范围内。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>每页任务数，默认二十条，查询后限制在一到一百条。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = AiScheduledTaskService.DefaultPageSize;

    /// <summary>翻页沿用的 UTC 查询快照；刷新列表时重新生成以包含新任务。</summary>
    [BindProperty(SupportsGet = true)]
    public DateTimeOffset? SnapshotUtc { get; set; }

    /// <summary>当前用户在快照时间内创建的任务总数。</summary>
    public int TotalCount { get; private set; }

    /// <summary>总页数，空结果也显示为一页。</summary>
    public int TotalPages { get; private set; } = 1;

    /// <summary>保留完整 UTC 精度和偏移量的快照参数，供翻页和取消表单沿用。</summary>
    public string? SnapshotParameter => SnapshotUtc?.ToString("O", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>取消任务后在下一次页面请求中显示的操作反馈。</summary>
    [TempData]
    public string? Notice { get; set; }

    /// <summary>在数据库中分页读取当前用户的任务摘要，不缓存任务列表。</summary>
    /// <param name="cancellationToken">浏览器断开请求时的取消标记。</param>
    /// <returns>任务列表页面或登录挑战。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Challenge();
        }
        var result = await scheduledTasks.ListPageAsync(owner, PageNumber, PageSize, SnapshotUtc, cancellationToken);
        Tasks = result.Tasks;
        PageNumber = result.PageNumber;
        PageSize = result.PageSize;
        SnapshotUtc = result.SnapshotUtc;
        TotalCount = result.TotalCount;
        TotalPages = result.TotalPages;
        return Page();
    }

    /// <summary>验证所有权后按需读取单个任务的最近结果，避免列表传输全部长文本。</summary>
    /// <param name="id">需要读取结果的任务标识。</param>
    /// <param name="cancellationToken">浏览器断开请求时的取消标记。</param>
    /// <returns>本人任务的最近结果和错误，或未找到响应。</returns>
    public async Task<IActionResult> OnGetResultAsync(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Challenge();
        }
        if (id == Guid.Empty)
        {
            return BadRequest();
        }
        var task = await scheduledTasks.GetAsync(owner, id, cancellationToken);
        if (task == null)
        {
            return NotFound();
        }
        return new JsonResult(new { result = task.LastResult, error = task.LastError });
    }

    /// <summary>通过受防伪保护的表单取消本人任务，并返回原来的任务页和查询快照。</summary>
    /// <param name="id">需要取消的任务标识。</param>
    /// <param name="cancellationToken">浏览器断开请求时的取消标记。</param>
    /// <returns>刷新列表的重定向，或无效标识、所有权错误响应。</returns>
    public async Task<IActionResult> OnPostCancelAsync(Guid id, CancellationToken cancellationToken)
    {
        var owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Challenge();
        }
        if (id == Guid.Empty)
        {
            return BadRequest();
        }
        if (!await scheduledTasks.CancelAsync(owner, id, cancellationToken))
        {
            return NotFound();
        }
        Notice = "任务已取消后续执行。正在执行的操作不会被强行中断，可能仍会完成。";
        return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
    }

    /// <summary>验证当前用户后立即执行任务，并复用 TickerQ 作业的原子认领逻辑。</summary>
    /// <param name="id">要立即执行的任务编号。</param>
    /// <param name="cancellationToken">浏览器请求断开时的取消标记。</param>
    /// <returns>执行完成或任务已在执行时返回任务列表；无权限或编号无效时返回对应错误。</returns>
    public async Task<IActionResult> OnPostRunNowAsync(Guid id, CancellationToken cancellationToken)
    {
        var owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Challenge();
        }
        if (id == Guid.Empty)
        {
            return BadRequest();
        }
        var task = await scheduledTasks.GetAsync(owner, id, cancellationToken);
        if (task == null)
        {
            return NotFound();
        }
        if (!task.Enabled)
        {
            Notice = "任务已取消或已完成，不能立即执行。";
            return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
        }
        var scheduledTaskJobs = HttpContext.RequestServices.GetRequiredService<AiScheduledTaskJobs>();
        var executed = await scheduledTaskJobs.RunAsync(id, Guid.NewGuid(), cancellationToken);
        Notice = executed
            ? "任务已立即执行，结果已保存。"
            : "任务当前正在执行，未重复启动。";
        return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
    }

    /// <summary>验证当前用户后永久删除任务及其关联的 TickerQ 记录。</summary>
    /// <param name="id">要永久删除的任务编号。</param>
    /// <param name="cancellationToken">浏览器请求断开时的取消标记。</param>
    /// <returns>删除后返回任务列表；无权限或编号无效时返回对应错误。</returns>
    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Challenge();
        }
        if (id == Guid.Empty)
        {
            return BadRequest();
        }
        var task = await scheduledTasks.GetAsync(owner, id, cancellationToken);
        if (task == null)
        {
            return NotFound();
        }
        if (task.Status == "running")
        {
            Notice = "任务正在执行，完成后才能永久删除。";
            return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
        }
        if (!await scheduledTasks.DeleteAsync(owner, id, cancellationToken))
        {
            return NotFound();
        }
        Notice = "任务已永久删除。";
        return RedirectToPage(new { pageNumber = PageNumber, pageSize = PageSize, snapshotUtc = SnapshotParameter });
    }

    /// <summary>将 UTC 执行时间转换为任务指定时区，时区不可用时明确显示 UTC。</summary>
    /// <param name="utc">数据库中的 UTC 时间；未执行或没有下一次时间时可为空。</param>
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
            var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            var local = TimeZoneInfo.ConvertTimeFromUtc(value, timeZone);
            return $"{local:yyyy-MM-dd HH:mm:ss} ({timeZoneId})";
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            return $"{value:yyyy-MM-dd HH:mm:ss} (UTC)";
        }
    }

    /// <summary>将调度器的状态值转换为用户可读的中文状态。</summary>
    /// <param name="status">调度服务保存的状态值。</param>
    /// <returns>中文状态，未知状态保留原值以便诊断。</returns>
    public string StatusLabel(string status)
    {
        return status switch
        {
            "scheduled" => "等待执行",
            "running" => "执行中",
            "completed" => "已完成",
            "failed" => "执行失败",
            "cancelled" => "已取消",
            _ => status
        };
    }
}

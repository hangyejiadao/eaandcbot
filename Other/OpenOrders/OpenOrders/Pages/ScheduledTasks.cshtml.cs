using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Data;
using OpenOrders.Services;

namespace OpenOrders.Pages;

/// <summary>让已登录用户查看本人通过 AI 创建的后台任务，并取消后续执行。</summary>
/// <param name="scheduledTasks">负责查询和取消任务的调度服务。</param>
[Authorize]
public sealed class ScheduledTasksModel(AiScheduledTaskService scheduledTasks) : PageModel
{
    /// <summary>当前用户的任务，启用任务优先、最多一百条；完整执行结果按需读取。</summary>
    public IReadOnlyList<AiScheduledTask> Tasks { get; private set; } = [];

    /// <summary>取消任务后在下一次页面请求中显示的操作反馈。</summary>
    [TempData]
    public string? Notice { get; set; }

    /// <summary>异步读取当前用户的任务，不缓存包含用户指令的页面。</summary>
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
        Tasks = await scheduledTasks.ListAsync(owner, cancellationToken);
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

    /// <summary>通过受防伪保护的表单取消本人任务，并返回最新列表。</summary>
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
        return RedirectToPage();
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

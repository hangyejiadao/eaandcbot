using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>通过独立 API 增删改当前用户的定时微信消息任务，调度由内置 TickerQ 按 Cron 执行。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class ScheduledMessagesModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>获取当前用户的定时微信消息任务摘要。</summary>
    public IReadOnlyList<ScheduledTaskSummaryDto> Tasks { get; private set; } = [];

    /// <summary>获取当前用户的定时微信消息任务总数。</summary>
    public int TotalCount { get; private set; }

    /// <summary>获取当前表单错误说明；保存失败时在原页面显示并保留已填写内容。</summary>
    public string? FormError { get; private set; }

    /// <summary>获取或设置正在编辑的任务编号；为空时表单用于新增。</summary>
    [BindProperty(SupportsGet = true)]
    public Guid? EditId { get; set; }

    /// <summary>获取当前表单是否为编辑模式。</summary>
    public bool IsEditing => EditId.HasValue;

    /// <summary>获取或设置任务名称。</summary>
    [BindProperty]
    public string TaskName { get; set; } = string.Empty;

    /// <summary>获取或设置到点原样发送到微信的自定义文本。</summary>
    [BindProperty]
    public string MessageText { get; set; } = string.Empty;

    /// <summary>获取或设置五段 Cron 表达式。</summary>
    [BindProperty]
    public string Cron { get; set; } = string.Empty;

    /// <summary>获取或设置保存后是否启用。</summary>
    [BindProperty]
    public bool TaskEnabled { get; set; } = true;

    /// <summary>获取或设置操作成功后的页面提示。</summary>
    [TempData]
    public string? Notice { get; set; }

    /// <summary>获取或设置操作失败后的页面提示。</summary>
    [TempData]
    public string? Error { get; set; }

    /// <summary>读取消息任务列表；带编辑编号时同时读取该任务完整配置填充表单。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>配置页面；未登录时要求登录。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Challenge();
        }

        Response.Headers.CacheControl = "no-store";
        await LoadTasksAsync(cancellationToken);
        if (EditId.HasValue)
        {
            ScheduledMessageTaskDetailDto? detail = await api.GetScheduledMessageTaskDetailAsync(
                EditId.Value, cancellationToken);
            if (detail == null)
            {
                FormError = "要编辑的任务不存在或没有访问权限。";
                EditId = null;
            }
            else
            {
                TaskName = detail.Name;
                MessageText = detail.Message;
                Cron = detail.Cron ?? string.Empty;
                TaskEnabled = detail.Enabled;
            }
        }

        return Page();
    }

    /// <summary>新增或保存定时微信消息任务；失败时保留已填写内容并显示 API 返回的说明。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>成功时重定向回配置页，失败时返回当前表单。</returns>
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        var input = new ScheduledMessageTaskInputDto
        {
            Name = TaskName,
            Message = MessageText,
            Cron = Cron,
            Enabled = TaskEnabled
        };
        ApiResult result = EditId.HasValue
            ? await api.UpdateScheduledMessageTaskAsync(EditId.Value, input, cancellationToken)
            : await api.CreateScheduledMessageTaskAsync(input, cancellationToken);
        ScheduledMessageTaskOperationDto operation = ParseOperation(result);
        if (operation.Success)
        {
            Notice = operation.Message;
            return RedirectToPage();
        }

        FormError = operation.Message;
        await LoadTasksAsync(cancellationToken);
        return Page();
    }

    /// <summary>调用 API 立即执行当前用户的消息任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>返回配置页的重定向。</returns>
    public async Task<IActionResult> OnPostRunNowAsync(Guid id, CancellationToken cancellationToken)
    {
        ScheduledTaskOperationDto result = await api.RunScheduledTaskAsync(id, cancellationToken);
        Notice = result.Message;
        return RedirectToPage();
    }

    /// <summary>调用 API 取消当前用户的消息任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>返回配置页的重定向。</returns>
    public async Task<IActionResult> OnPostCancelAsync(Guid id, CancellationToken cancellationToken)
    {
        ScheduledTaskOperationDto result = await api.CancelScheduledTaskAsync(id, cancellationToken);
        Notice = result.Message;
        return RedirectToPage();
    }

    /// <summary>调用 API 永久删除当前用户的消息任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>返回配置页的重定向。</returns>
    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        ScheduledTaskOperationDto result = await api.DeleteScheduledTaskAsync(id, cancellationToken);
        Notice = result.Message;
        return RedirectToPage();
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

    /// <summary>读取第一页消息任务摘要，最多一百条。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>加载任务列表的异步操作。</returns>
    private async Task LoadTasksAsync(CancellationToken cancellationToken)
    {
        ScheduledTaskPageDto page = await api.GetScheduledMessageTaskPageAsync(
            1, AiScheduledTaskService.MaximumPageSize, null, cancellationToken);
        Tasks = page.Tasks;
        TotalCount = page.TotalCount;
    }

    /// <summary>解析 API 返回的操作反馈；内容不是预期 JSON 时给出通用失败说明。</summary>
    /// <param name="result">API 原始响应。</param>
    /// <returns>操作反馈。</returns>
    private static ScheduledMessageTaskOperationDto ParseOperation(ApiResult result)
    {
        try
        {
            return JsonSerializer.Deserialize<ScheduledMessageTaskOperationDto>(
                result.Content, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                ?? new ScheduledMessageTaskOperationDto(false, "保存失败，API 未返回有效结果。", null);
        }
        catch (JsonException)
        {
            return new ScheduledMessageTaskOperationDto(false, $"保存失败，API 返回 HTTP {result.StatusCode}。", null);
        }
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

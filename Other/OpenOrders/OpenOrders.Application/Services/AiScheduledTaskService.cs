using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BotSharp.Abstraction.Functions.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NCrontab;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.Utilities;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Application.Services;

/// <summary>校验用户定时任务，在同一数据库事务中保存业务任务、调度记录和对话回执。</summary>
/// <param name="database">任务、用户配置和对话共用的数据库。</param>
/// <param name="scheduler">提交后唤醒的 TickerQ 调度器。</param>
/// <param name="mcp">发现和调用当前用户已启用的 MCP 工具。</param>
/// <param name="protection">读取已有配置凭证的数据保护服务。</param>
/// <param name="clock">提供 UTC 当前时间，便于验证过期计划。</param>
/// <param name="logger">记录任务上下文、异常链和完整堆栈的日志。</param>
public sealed class AiScheduledTaskService(
    OpenOrdersDbContext database,
    ITickerQHostScheduler scheduler,
    McpClientService mcp,
    IDataProtectionProvider protection,
    TimeProvider clock,
    ILogger<AiScheduledTaskService> logger) : IAiScheduledTaskToolService
{
    /// <summary>应用内注册的固定 TickerQ 函数名称，禁止模型指定任意代码或函数。</summary>
    public const string FunctionName = nameof(AiScheduledTaskJobs);

    /// <summary>任务列表默认每页二十条，避免一次读取大量历史任务。</summary>
    public const int DefaultPageSize = 20;

    /// <summary>单次查询最多读取一百条任务摘要。</summary>
    public const int MaximumPageSize = 100;

    /// <summary>获取本轮独享的任务管理工具定义，调用方负责释放 JSON 文档。</summary>
    /// <returns>创建、查询和取消工具的定义。</returns>
    public IReadOnlyList<FunctionDef> GetToolDefinitions()
    {
        return AiScheduledTaskToolDefinitions.Create();
    }

    /// <summary>在已认证对话上下文中处理模型工具调用，参数错误以 JSON 返回供模型修正。</summary>
    /// <param name="owner">当前用户名。</param>
    /// <param name="conversationId">已持久化的原对话编号。</param>
    /// <param name="providerId">当前选择的模型配置编号。</param>
    /// <param name="skillId">当前选择的可选 Skill 编号。</param>
    /// <param name="name">固定工具名称。</param>
    /// <param name="arguments">工具 JSON 参数。</param>
    /// <param name="requestKey">本轮来源用户消息编号。</param>
    /// <param name="cancellationToken">本轮取消标记。</param>
    /// <returns>成功回执或不含凭证的错误 JSON。</returns>
    public async Task<string> ExecuteToolAsync(
        string owner, int conversationId, int providerId, int? skillId,
        string name, string arguments, string requestKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(owner) || !await database.AiConversations.AnyAsync(
            item => item.Id == conversationId && item.UserName == owner, cancellationToken))
        {
            return JsonSerializer.Serialize(new { success = false, error = "对话不存在或没有访问权限。" });
        }
        try
        {
            using var json = JsonDocument.Parse(string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);
            if (json.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("任务参数必须是 JSON 对象。");
            }
            switch (name)
            {
                case "create_scheduled_task":
                    return await CreateAsync(owner, conversationId, providerId, skillId, requestKey, json.RootElement, cancellationToken);
                case "list_scheduled_tasks":
                    var pageNumber = ReadPositiveInteger(json.RootElement, "pageNumber", 1, int.MaxValue);
                    var pageSize = ReadPositiveInteger(json.RootElement, "pageSize", DefaultPageSize, MaximumPageSize);
                    var snapshot = ReadString(json.RootElement, "snapshotUtc");
                    DateTimeOffset? snapshotUtc = null;
                    if (snapshot.Length > 0)
                    {
                        if (!DateTimeOffset.TryParseExact(snapshot, "O", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out var parsedSnapshot))
                        {
                            throw new ArgumentException("snapshotUtc 必须沿用上一页返回的完整 UTC 时间。");
                        }
                        snapshotUtc = parsedSnapshot;
                    }
                    var page = await ListPageAsync(owner, pageNumber, pageSize, snapshotUtc, cancellationToken);
                    return JsonSerializer.Serialize(new
                    {
                        success = true,
                        tasks = page.Tasks.Select(ToSummary),
                        pageNumber = page.PageNumber,
                        pageSize = page.PageSize,
                        totalCount = page.TotalCount,
                        totalPages = page.TotalPages,
                        hasPrevious = page.HasPrevious,
                        hasNext = page.HasNext,
                        snapshotUtc = page.SnapshotUtc.ToString("O", CultureInfo.InvariantCulture)
                    });
                case "cancel_scheduled_task":
                    if (!Guid.TryParse(ReadString(json.RootElement, "taskId"), out var taskId))
                    {
                        throw new ArgumentException("taskId 必须是任务 UUID。");
                    }
                    var cancelled = await CancelAsync(owner, taskId, cancellationToken);
                    return JsonSerializer.Serialize(new
                    {
                        success = cancelled,
                        taskId,
                        message = cancelled ? "任务已取消；已经开始的执行可能仍会完成。" : "任务不存在或没有访问权限。"
                    });
                default:
                    throw new ArgumentException("未知的定时任务工具。");
            }
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "定时任务工具参数 JSON 无法解析，用户={UserName}，函数={FunctionName}", owner, name);
            return JsonSerializer.Serialize(new { success = false, error = "任务参数不是有效的 JSON 或字段类型不正确。" });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "定时任务工具参数无效，用户={UserName}，函数={FunctionName}", owner, name);
            return JsonSerializer.Serialize(new { success = false, error = exception.Message });
        }
    }

    /// <summary>读取当前用户任务列表的第一页；需要继续查询时使用带分页元数据的查询方法。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">查询取消标记。</param>
    /// <returns>按创建时间和唯一标识倒序排列的第一页任务摘要。</returns>
    public async Task<IReadOnlyList<AiScheduledTask>> ListAsync(string owner, CancellationToken cancellationToken)
    {
        var page = await ListPageAsync(owner, 1, DefaultPageSize, null, cancellationToken);
        return page.Tasks;
    }

    /// <summary>在数据库中按本人和查询时间分页，使用不可变字段排序以避免任务状态变化引起跨页重复或漏项。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="pageNumber">从一开始的页码，超出范围时限制到有效页。</param>
    /// <param name="pageSize">每页数量，限制为一到一百条。</param>
    /// <param name="snapshotUtc">首次查询可省略；后续页沿用返回的快照时间，以排除翻页期间新建的任务。</param>
    /// <param name="cancellationToken">数据库查询取消标记。</param>
    /// <returns>不含完整指令、工具参数和执行结果的任务摘要及分页元数据。</returns>
    public async Task<AiScheduledTaskPage> ListPageAsync(
        string owner,
        int pageNumber,
        int pageSize,
        DateTimeOffset? snapshotUtc,
        CancellationToken cancellationToken,
        string? kind = null)
    {
        var now = clock.GetUtcNow();
        var snapshot = snapshotUtc.HasValue && snapshotUtc.Value <= now ? snapshotUtc.Value.ToUniversalTime() : now;
        var snapshotDate = snapshot.UtcDateTime;
        var size = Math.Clamp(pageSize, 1, MaximumPageSize);
        var query = database.AiScheduledTasks.AsNoTracking()
            .Where(item => item.UserName == owner && item.CreatedUtc <= snapshotDate
                && (kind == null || item.Kind == kind));
        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size));
        var number = Math.Clamp(pageNumber, 1, totalPages);
        var tasks = await query.OrderByDescending(item => item.CreatedUtc)
            .ThenByDescending(item => item.Id)
            .Skip((number - 1) * size)
            .Take(size)
            .Select(item => new AiScheduledTask
            {
                Id = item.Id,
                UserName = item.UserName,
                Name = item.Name,
                Kind = item.Kind,
                Delivery = item.Delivery,
                ConversationId = item.ConversationId,
                Schedule = item.Schedule,
                TimeZoneId = item.TimeZoneId,
                NextRunUtc = item.NextRunUtc,
                Enabled = item.Enabled,
                Status = item.Status,
                CreatedUtc = item.CreatedUtc,
                LastRunUtc = item.LastRunUtc,
                LastError = item.LastError
            })
            .ToListAsync(cancellationToken);
        return new AiScheduledTaskPage(tasks, number, size, totalCount, snapshot);
    }

    /// <summary>按任务编号和所有者读取一条任务及其最近结果。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="taskId">业务任务编号。</param>
    /// <param name="cancellationToken">查询取消标记。</param>
    /// <returns>本人任务；不存在或无权访问时返回 null。</returns>
    public async Task<AiScheduledTask?> GetAsync(string owner, Guid taskId, CancellationToken cancellationToken)
    {
        return await database.AiScheduledTasks.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == taskId && item.UserName == owner, cancellationToken);
    }

    /// <summary>原子禁止后续执行并撤销对应调度；已开始的执行可能仍会完成。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="taskId">待取消的本人任务编号。</param>
    /// <param name="cancellationToken">取消操作的请求标记。</param>
    /// <returns>任务属于当前用户时返回 true。</returns>
    public async Task<bool> CancelAsync(string owner, Guid taskId, CancellationToken cancellationToken)
    {
        var task = await database.AiScheduledTasks.SingleOrDefaultAsync(
            item => item.Id == taskId && item.UserName == owner, cancellationToken);
        if (task == null)
        {
            return false;
        }
        if (!task.Enabled)
        {
            return true;
        }
        task.Enabled = false;
        task.Status = "cancelled";
        task.NextRunUtc = null;
        var cron = await database.Set<CronTickerEntity>().FindAsync([taskId], cancellationToken);
        if (cron != null)
        {
            cron.IsEnabled = false;
        }
        var once = await database.Set<TimeTickerEntity>().FindAsync([taskId], cancellationToken);
        if (once != null)
        {
            database.Remove(once);
        }
        if (await database.AiConversations.AnyAsync(item => item.Id == task.ConversationId && item.UserName == owner, cancellationToken))
        {
            database.AiMessages.Add(new AiMessage
            {
                AiConversationId = task.ConversationId,
                Role = "assistant",
                Content = $"定时任务「{task.Name}」已取消。任务编号：`{task.Id}`。已经开始的执行可能仍会完成。"
            });
        }
        await database.SaveChangesAsync(cancellationToken);
        WakeScheduler(task.Id);
        return true;
    }

    /// <summary>永久删除当前用户的任务及其 TickerQ 调度记录。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="taskId">要永久删除的任务编号。</param>
    /// <param name="cancellationToken">删除操作的取消标记。</param>
    /// <returns>任务属于当前用户并已删除时返回 true；任务不存在或不属于当前用户时返回 false。</returns>
    public async Task<bool> DeleteAsync(string owner, Guid taskId, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var task = await database.AiScheduledTasks.SingleOrDefaultAsync(
            item => item.Id == taskId && item.UserName == owner, cancellationToken);
        if (task == null)
        {
            return false;
        }
        if (task.Status == "running")
        {
            return false;
        }
        var cron = await database.Set<CronTickerEntity>().FindAsync([taskId], cancellationToken);
        if (cron != null)
        {
            database.Remove(cron);
        }
        var once = await database.Set<TimeTickerEntity>().FindAsync([taskId], cancellationToken);
        if (once != null)
        {
            database.Remove(once);
        }
        database.Remove(task);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        WakeScheduler(taskId);
        return true;
    }

    /// <summary>删除原对话前批量取消关联的本人任务，防止失去结果入口的任务继续占用启用额度。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="conversationId">即将删除的原对话编号。</param>
    /// <param name="cancellationToken">取消操作标记。</param>
    /// <returns>批量取消任务。</returns>
    public async Task CancelConversationAsync(string owner, int conversationId, CancellationToken cancellationToken)
    {
        var tasks = await database.AiScheduledTasks.Where(item => item.UserName == owner
            && item.ConversationId == conversationId && item.Enabled).ToListAsync(cancellationToken);
        if (tasks.Count == 0)
        {
            return;
        }
        var ids = tasks.Select(item => item.Id).ToArray();
        foreach (var task in tasks)
        {
            task.Enabled = false;
            task.Status = "cancelled";
            task.NextRunUtc = null;
        }
        var crons = await database.Set<CronTickerEntity>().Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken);
        foreach (var cron in crons)
        {
            cron.IsEnabled = false;
        }
        var once = await database.Set<TimeTickerEntity>().Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken);
        database.RemoveRange(once);
        await database.SaveChangesAsync(cancellationToken);
        WakeScheduler(ids[0]);
    }

    /// <summary>单实例网站启动且调度器尚未运行时，将上次中断的执行标为结果未知，避免自动重复外部操作。</summary>
    /// <param name="cancellationToken">应用启动取消标记。</param>
    /// <returns>恢复中断任务业务状态的异步操作。</returns>
    public async Task RecoverInterruptedAsync(CancellationToken cancellationToken)
    {
        var interrupted = await database.AiScheduledTasks.Where(item => item.Status == "running").ToListAsync(cancellationToken);
        foreach (var task in interrupted)
        {
            task.Status = task.Enabled ? "failed" : "cancelled";
            task.LastError = "上次执行期间服务中断，结果未知，未自动重试；已经发送的外部操作可能已经生效。";
            task.LastFinishedUtc = clock.GetUtcNow().UtcDateTime;
            task.Enabled = task.Enabled && task.Schedule != null;
            task.NextRunUtc = task.Enabled ? NextOccurrence(task.Schedule!, clock.GetUtcNow().UtcDateTime) : null;
            if (await database.AiConversations.AnyAsync(
                item => item.Id == task.ConversationId && item.UserName == task.UserName, cancellationToken))
            {
                database.AiMessages.Add(new AiMessage
                {
                    AiConversationId = task.ConversationId,
                    Role = "error",
                    Content = $"定时任务「{task.Name}」（`{task.Id}`）：{task.LastError}"
                });
            }
        }
        if (interrupted.Count > 0)
        {
            await database.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>计算北京时间五段 Cron 的下一次 UTC 执行时间，拒绝秒级和配置占位符表达式。</summary>
    /// <param name="schedule">标准五段表达式，顺序为分、时、日、月、周。</param>
    /// <param name="afterUtc">排除在外的当前 UTC 时间。</param>
    /// <returns>下一次 UTC 时间；日期永远不会出现时返回 null。</returns>
    /// <exception cref="ArgumentException">表达式无效时抛出。</exception>
    public static DateTime? NextOccurrence(string schedule, DateTime afterUtc)
    {
        var parts = schedule.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var parsed = parts.Length == 5 ? CrontabSchedule.TryParse(string.Join(' ', parts)) : null;
        if (parsed == null)
        {
            throw new ArgumentException("cron 必须是有效的五段表达式，例如每天北京时间 9 点为 0 9 * * *。");
        }
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(afterUtc, DateTimeKind.Utc), zone);
        var next = parsed.GetNextOccurrence(local);
        return next == DateTime.MaxValue ? null : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(next, DateTimeKind.Unspecified), zone);
    }

    /// <summary>重新校验本人 MCP 配置和真实工具名称后执行，配置凭证不会复制到任务记录。</summary>
    /// <param name="task">已经认领的 MCP 类型任务。</param>
    /// <param name="cancellationToken">本次执行取消和超时标记。</param>
    /// <returns>MCP 返回的 JSON 文本。</returns>
    /// <exception cref="InvalidOperationException">配置、工具失效或工具明确返回失败时抛出。</exception>
    public async Task<string> CallMcpAsync(AiScheduledTask task, CancellationToken cancellationToken)
    {
        var configuration = await GetMcpAsync(task.UserName, task.McpConfigurationId, task.McpTool, cancellationToken);
        using var arguments = JsonDocument.Parse(task.McpArguments);
        var result = await mcp.CallToolAsync(configuration, ReadSecret(configuration), task.McpTool, arguments.RootElement, cancellationToken);
        if (result["isError"]?.GetValue<bool>() == true)
        {
            throw new InvalidOperationException("MCP 工具返回执行失败。");
        }
        return result.ToJsonString();
    }

    /// <summary>从配置界面创建按 Cron 循环执行的微信消息任务，投递目标取当前用户已启用的微信绑定私聊。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="name">任务名称，1 到 100 字。</param>
    /// <param name="message">到点原样发送到微信的自定义文本，1 到 16000 字。</param>
    /// <param name="cron">五段 Cron 表达式，按北京时间 Asia/Shanghai 执行。</param>
    /// <param name="cancellationToken">创建操作取消标记。</param>
    /// <returns>已经持久化并注册调度的消息任务。</returns>
    /// <exception cref="ArgumentException">名称、内容、Cron 无效、微信投递目标不可用或启用任务已达上限时抛出。</exception>
    public async Task<AiScheduledTask> CreateMessageTaskAsync(
        string owner, string name, string message, string cron, CancellationToken cancellationToken)
    {
        var (normalizedName, normalizedMessage, normalizedCron) = ValidateMessageTaskInput(name, message, cron);
        var target = await ResolveWeixinTargetAsync(owner, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var next = NextOccurrence(normalizedCron, now) ?? throw new ArgumentException("cron 在未来没有可执行时间。");
        var task = new AiScheduledTask
        {
            Id = Guid.NewGuid(), UserName = owner, ConversationId = 0,
            Delivery = "weixin", WeixinBotId = target.BotId, WeixinPeerId = target.PeerId,
            Name = normalizedName, Kind = "message", Prompt = normalizedMessage,
            CreatedUtc = now, Schedule = normalizedCron, TimeZoneId = "Asia/Shanghai", NextRunUtc = next,
            DeduplicationKey = Guid.NewGuid().ToString("N")
        };
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await database.AiScheduledTasks.CountAsync(item => item.UserName == owner && item.Enabled, cancellationToken) >= 100)
        {
            throw new ArgumentException("最多同时保留 100 个启用任务，请先取消不需要的任务。");
        }
        AddCronTicker(task);
        database.AiScheduledTasks.Add(task);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        WakeScheduler(task.Id);
        return task;
    }

    /// <summary>从配置界面修改本人微信消息任务的名称、内容、Cron 和启用状态，并按最新微信绑定刷新投递目标。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="taskId">待修改的消息任务编号。</param>
    /// <param name="name">新的任务名称，1 到 100 字。</param>
    /// <param name="message">新的消息文本，1 到 16000 字。</param>
    /// <param name="cron">新的五段 Cron 表达式，按北京时间执行。</param>
    /// <param name="enabled">修改后是否继续按计划投递。</param>
    /// <param name="cancellationToken">修改操作取消标记。</param>
    /// <returns>修改后的任务；任务不存在、不属于当前用户或不是消息任务时返回 null。</returns>
    /// <exception cref="ArgumentException">参数无效、任务正在执行或微信投递目标不可用时抛出。</exception>
    public async Task<AiScheduledTask?> UpdateMessageTaskAsync(
        string owner, Guid taskId, string name, string message, string cron, bool enabled,
        CancellationToken cancellationToken)
    {
        var (normalizedName, normalizedMessage, normalizedCron) = ValidateMessageTaskInput(name, message, cron);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var task = await database.AiScheduledTasks.SingleOrDefaultAsync(
            item => item.Id == taskId && item.UserName == owner && item.Kind == "message", cancellationToken);
        if (task == null)
        {
            return null;
        }
        if (task.Status == "running")
        {
            throw new ArgumentException("任务正在执行，请等待本次执行结束后再修改。");
        }
        var target = await ResolveWeixinTargetAsync(owner, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var next = NextOccurrence(normalizedCron, now) ?? throw new ArgumentException("cron 在未来没有可执行时间。");
        task.Name = normalizedName;
        task.Prompt = normalizedMessage;
        task.Schedule = normalizedCron;
        task.TimeZoneId = "Asia/Shanghai";
        task.Delivery = "weixin";
        task.WeixinBotId = target.BotId;
        task.WeixinPeerId = target.PeerId;
        task.Enabled = enabled;
        task.Status = enabled ? "scheduled" : "cancelled";
        task.NextRunUtc = enabled ? next : null;
        task.LastError = null;
        var oldCron = await database.Set<CronTickerEntity>().FindAsync([taskId], cancellationToken);
        if (oldCron != null)
        {
            database.Remove(oldCron);
        }
        var oldOnce = await database.Set<TimeTickerEntity>().FindAsync([taskId], cancellationToken);
        if (oldOnce != null)
        {
            database.Remove(oldOnce);
        }
        if (enabled)
        {
            AddCronTicker(task);
        }
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        WakeScheduler(task.Id);
        return task;
    }

    /// <summary>校验配置界面提交的消息任务参数并规范化 Cron 空格。</summary>
    /// <param name="name">原始任务名称。</param>
    /// <param name="message">原始消息文本。</param>
    /// <param name="cron">原始 Cron 表达式。</param>
    /// <returns>去除首尾空白后的名称、内容和 Cron。</returns>
    /// <exception cref="ArgumentException">任一字段为空或超长时抛出。</exception>
    private static (string Name, string Message, string Cron) ValidateMessageTaskInput(
        string? name, string? message, string? cron)
    {
        var normalizedName = (name ?? "").Trim();
        var normalizedMessage = (message ?? "").Trim();
        var rawCron = (cron ?? "").Trim();
        if (normalizedName.Length is < 1 or > 100)
        {
            throw new ArgumentException("任务名称为 1 到 100 字。");
        }
        if (normalizedMessage.Length is < 1 or > 16000)
        {
            throw new ArgumentException("消息内容为 1 到 16000 字，将按原文发送到微信。");
        }
        if (rawCron.Length == 0)
        {
            throw new ArgumentException("必须填写五段 Cron 表达式，例如每天北京时间 9 点为 0 9 * * *。");
        }
        var normalizedCron = string.Join(' ', rawCron.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return (normalizedName, normalizedMessage, normalizedCron);
    }

    /// <summary>解析当前用户可用于定时投递的微信私聊目标，要求绑定启用且已有带上下文凭据的私聊映射。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">查询取消标记。</param>
    /// <returns>机器人标识和扫码人私聊标识。</returns>
    /// <exception cref="ArgumentException">绑定未启用、缺少扫码人标识或尚无可用私聊上下文时抛出。</exception>
    private async Task<(string BotId, string PeerId)> ResolveWeixinTargetAsync(
        string owner, CancellationToken cancellationToken)
    {
        var account = await database.WeixinAccounts.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.Enabled, cancellationToken);
        if (account == null || string.IsNullOrWhiteSpace(account.AllowedUserId))
        {
            throw new ArgumentException("当前用户没有已启用的微信绑定，请先在微信接入页扫码登录并开启接收。");
        }
        var mapping = await database.WeixinConversations.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.BotId == account.BotId && item.PeerId == account.AllowedUserId,
            cancellationToken);
        if (mapping == null || string.IsNullOrWhiteSpace(mapping.ProtectedContextToken))
        {
            throw new ArgumentException("尚无可用的微信私聊上下文，请先从该微信账号向机器人发送一条文字消息。");
        }
        return (account.BotId, account.AllowedUserId);
    }

    /// <summary>为循环任务添加 TickerQ Cron 调度记录，表达式前补秒位以符合 TickerQ 的六段格式。</summary>
    /// <param name="task">已经计算下一次执行时间的循环任务。</param>
    private void AddCronTicker(AiScheduledTask task)
    {
        var request = TickerHelper.CreateTickerRequest(new AiScheduledTaskRequest(task.Id));
        database.Set<CronTickerEntity>().Add(new CronTickerEntity
        {
            Id = task.Id, Function = FunctionName, Description = task.Name,
            Expression = "0 " + task.Schedule, Request = request, Retries = 0, RetryIntervals = []
        });
    }

    /// <summary>完成参数及所有者校验后一次保存业务任务、TickerQ 记录和成功回执。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="conversationId">原对话编号。</param>
    /// <param name="providerId">当前模型配置编号。</param>
    /// <param name="skillId">当前可选 Skill 编号。</param>
    /// <param name="requestKey">来源用户消息编号。</param>
    /// <param name="input">模型提交的任务对象。</param>
    /// <param name="cancellationToken">创建操作取消标记。</param>
    /// <returns>包含任务编号、时间和状态的 JSON 回执。</returns>
    private async Task<string> CreateAsync(string owner, int conversationId, int providerId, int? skillId,
        string requestKey, JsonElement input, CancellationToken cancellationToken)
    {
        if (!int.TryParse(requestKey, out var sourceId) || !await database.AiMessages.AnyAsync(
            item => item.Id == sourceId && item.AiConversationId == conversationId && item.Role == "user", cancellationToken))
        {
            throw new ArgumentException("创建任务必须来自已保存的用户对话消息。");
        }
        var name = ReadString(input, "name").Trim();
        var kind = ReadString(input, "kind");
        if (name.Length is < 1 or > 100 || kind is not ("ai" or "mcp" or "message"))
        {
            throw new ArgumentException("任务名称为 1 到 100 字，kind 只能是 ai、mcp 或 message。");
        }
        var requestedDelivery = ReadString(input, "delivery").Trim().ToLowerInvariant();
        if (requestedDelivery is not ("" or "conversation" or "weixin"))
        {
            throw new ArgumentException("delivery 只能是 conversation 或 weixin。");
        }
        var weixinMapping = await database.WeixinConversations.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.ConversationId == conversationId, cancellationToken);
        var delivery = requestedDelivery.Length == 0 && weixinMapping != null ? "weixin"
            : requestedDelivery.Length == 0 ? "conversation" : requestedDelivery;
        if (delivery == "weixin")
        {
            if (weixinMapping == null || string.IsNullOrWhiteSpace(weixinMapping.BotId)
                || string.IsNullOrWhiteSpace(weixinMapping.PeerId))
            {
                throw new ArgumentException("当前对话没有可用的微信私聊目标，请从已绑定微信对话创建任务。");
            }
            if (!await database.WeixinAccounts.AnyAsync(item => item.UserName == owner
                && item.BotId == weixinMapping.BotId && item.Enabled, cancellationToken))
            {
                throw new ArgumentException("当前微信绑定未启用或登录已失效，请先恢复微信接收。");
            }
        }
        if (kind == "message" && delivery != "weixin")
        {
            throw new ArgumentException("定时消息任务只能投递到微信私聊（delivery=weixin），请从已绑定微信的对话创建，或显式指定 delivery=weixin。");
        }
        var now = clock.GetUtcNow().UtcDateTime;
        var cron = ReadString(input, "cron").Trim();
        var runAt = ReadString(input, "runAt").Trim();
        if (string.IsNullOrEmpty(cron) == string.IsNullOrEmpty(runAt))
        {
            throw new ArgumentException("runAt 与 cron 必须填写且只能填写其中一个。");
        }
        var zone = ReadString(input, "timeZoneId");
        zone = string.IsNullOrEmpty(zone) ? "Asia/Shanghai" : zone;
        if (zone != "Asia/Shanghai")
        {
            throw new ArgumentException("当前任务统一使用 Asia/Shanghai 时区；单次时间可通过 runAt 的明确偏移换算。");
        }
        DateTime next;
        if (cron.Length > 0)
        {
            cron = string.Join(' ', cron.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            next = NextOccurrence(cron, now) ?? throw new ArgumentException("cron 在未来没有可执行时间。");
        }
        else
        {
            if (!Regex.IsMatch(runAt, @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d{1,7})?)?(?:Z|[+-]\d{2}:\d{2})$", RegexOptions.IgnoreCase)
                || !DateTimeOffset.TryParse(runAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                throw new ArgumentException("runAt 必须是带明确时区偏移的 ISO8601 时间，例如 2026-10-20T09:00:00+08:00。");
            }
            next = date.UtcDateTime;
            if (next <= now)
            {
                throw new ArgumentException("单次任务执行时间必须在未来。");
            }
        }
        var task = new AiScheduledTask
        {
            Id = Guid.NewGuid(), UserName = owner, ConversationId = conversationId,
            Delivery = delivery,
            WeixinBotId = delivery == "weixin" ? weixinMapping!.BotId : null,
            WeixinPeerId = delivery == "weixin" ? weixinMapping!.PeerId : null,
            Name = name, Kind = kind, ProviderId = providerId, SkillId = skillId,
            CreatedUtc = now, Schedule = cron.Length > 0 ? cron : null, TimeZoneId = zone, NextRunUtc = next
        };
        if (kind == "ai")
        {
            task.Prompt = ReadString(input, "prompt").Trim();
            if (task.Prompt.Length is < 1 or > 16000)
            {
                throw new ArgumentException("AI 任务必须提供 1 到 16000 字的 prompt。");
            }
            if (!await database.AiConfigurations.AnyAsync(item => item.Id == providerId && item.UserName == owner
                && item.Kind == "provider" && item.Enabled, cancellationToken))
            {
                throw new ArgumentException("当前模型配置不可用。");
            }
            if (skillId.HasValue && !await database.AiConfigurations.AnyAsync(item => item.Id == skillId && item.UserName == owner
                && item.Kind == "skill" && item.Enabled, cancellationToken))
            {
                throw new ArgumentException("当前 Skill 配置不可用。");
            }
        }
        else if (kind == "message")
        {
            task.Prompt = ReadString(input, "prompt").Trim();
            if (task.Prompt.Length is < 1 or > 16000)
            {
                throw new ArgumentException("定时消息内容必须为 1 到 16000 字，将按原文发送到微信。");
            }
        }
        else
        {
            task.McpConfigurationId = input.TryGetProperty("mcpConfigurationId", out var configurationId)
                && configurationId.ValueKind == JsonValueKind.Number && configurationId.TryGetInt32(out var value) ? value : null;
            task.McpTool = ReadString(input, "mcpTool").Trim();
            if (input.TryGetProperty("mcpArguments", out var arguments))
            {
                if (arguments.ValueKind != JsonValueKind.Object)
                {
                    throw new ArgumentException("mcpArguments 必须是 JSON 对象。");
                }
                task.McpArguments = CanonicalJson(arguments);
            }
            if (task.McpArguments.Length > 16000 || task.McpTool.Length is < 1 or > 200)
            {
                throw new ArgumentException("MCP 工具名必须为 1 到 200 字，参数最多 16000 字。");
            }
            await GetMcpAsync(owner, task.McpConfigurationId, task.McpTool, cancellationToken);
        }
        var parameters = JsonSerializer.Serialize(new
        {
            task.Name, task.Kind, task.Prompt, task.ProviderId, task.SkillId,
            task.McpConfigurationId, task.McpTool, task.McpArguments, task.Schedule,
            RunAt = task.Schedule == null ? next.ToString("O", CultureInfo.InvariantCulture) : null, task.TimeZoneId,
            task.Delivery, task.WeixinBotId, task.WeixinPeerId
        });
        task.DeduplicationKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{owner}\n{conversationId}\n{requestKey}\n{parameters}")));
        // SQLite 写事务内完成幂等和启用数量检查，避免并发创建突破任务上限。
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var existing = await database.AiScheduledTasks.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.DeduplicationKey == task.DeduplicationKey, cancellationToken);
        if (existing != null)
        {
            return JsonSerializer.Serialize(new { success = true, reused = true, task = ToSummary(existing) });
        }
        if (await database.AiScheduledTasks.CountAsync(item => item.UserName == owner && item.Enabled, cancellationToken) >= 100)
        {
            throw new ArgumentException("最多同时保留 100 个启用任务，请先取消不需要的任务。");
        }
        var request = TickerHelper.CreateTickerRequest(new AiScheduledTaskRequest(task.Id));
        if (task.Schedule == null)
        {
            database.Set<TimeTickerEntity>().Add(new TimeTickerEntity
            {
                Id = task.Id, Function = FunctionName, Description = task.Name,
                ExecutionTime = next, Request = request, Retries = 0, RetryIntervals = []
            });
        }
        else
        {
            database.Set<CronTickerEntity>().Add(new CronTickerEntity
            {
                Id = task.Id, Function = FunctionName, Description = task.Name,
                Expression = "0 " + task.Schedule, Request = request, Retries = 0, RetryIntervals = []
            });
        }
        database.AiScheduledTasks.Add(task);
        database.AiMessages.Add(new AiMessage
        {
            AiConversationId = conversationId, Role = "assistant",
            Content = $"定时任务「{task.Name}」已创建。任务编号：`{task.Id}`。"
                + $"下次执行：{TimeZoneInfo.ConvertTimeFromUtc(next, TimeZoneInfo.FindSystemTimeZoneById(zone)):yyyy-MM-dd HH:mm:ss}（北京时间）。"
                + (task.Schedule == null ? "执行一次。" : $"循环计划：`{task.Schedule}`。")
                + (task.Delivery == "weixin" ? "执行结果将回复到绑定的微信私聊，同时保存在本对话和定时任务页面。"
                    : "执行结果将回到本对话，可在定时任务页面查看或取消。")
        });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        WakeScheduler(task.Id);
        return JsonSerializer.Serialize(new { success = true, reused = false, task = ToSummary(task) });
    }

    /// <summary>确认 MCP 配置仍属于当前用户且启用，并确认工具名称真实存在。</summary>
    /// <param name="owner">任务所属用户名。</param>
    /// <param name="configurationId">当前用户的 MCP 配置编号。</param>
    /// <param name="toolName">工具真实名称。</param>
    /// <param name="cancellationToken">发现操作取消标记。</param>
    /// <returns>已校验的 MCP 配置。</returns>
    /// <exception cref="ArgumentException">配置或工具不可用时抛出。</exception>
    private async Task<AiConfiguration> GetMcpAsync(string owner, int? configurationId, string toolName, CancellationToken cancellationToken)
    {
        var configuration = await database.AiConfigurations.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == configurationId && item.UserName == owner && item.Kind == "mcp" && item.Enabled, cancellationToken);
        if (configuration == null)
        {
            throw new ArgumentException("MCP 配置不存在、未启用或不属于当前用户。");
        }
        var discovered = await mcp.DiscoverAsync(configuration, ReadSecret(configuration), cancellationToken);
        if (!discovered.Tools.Any(item => item["name"]?.GetValue<string>() == toolName))
        {
            throw new ArgumentException("指定的 MCP 工具当前不可用，请使用工具的真实名称。");
        }
        return configuration;
    }

    /// <summary>从固定字段读取字符串，缺失或 null 时按未填写处理。</summary>
    /// <param name="input">工具参数对象。</param>
    /// <param name="name">字段名称。</param>
    /// <returns>字段字符串或空字符串。</returns>
    /// <exception cref="ArgumentException">字段类型错误时抛出。</exception>
    private static string ReadString(JsonElement input, string name)
    {
        if (!input.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return "";
        }
        return value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new ArgumentException($"{name} 必须是字符串。");
    }

    /// <summary>读取带默认值的正整数分页参数，拒绝非整数和超出允许范围的输入。</summary>
    /// <param name="input">已经验证为对象的工具参数。</param>
    /// <param name="name">分页参数名称。</param>
    /// <param name="defaultValue">未提交参数时使用的默认值。</param>
    /// <param name="maximum">允许的最大整数。</param>
    /// <returns>范围内的正整数。</returns>
    /// <exception cref="ArgumentException">参数不是正整数或超过最大值时抛出。</exception>
    private static int ReadPositiveInteger(JsonElement input, string name, int defaultValue, int maximum)
    {
        if (!input.TryGetProperty(name, out var value))
        {
            return defaultValue;
        }
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number)
            || number < 1 || number > maximum)
        {
            throw new ArgumentException($"{name} 必须是一到 {maximum} 的整数。");
        }
        return number;
    }

    /// <summary>按属性名排序 JSON，避免同轮参数仅改变属性顺序就创建重复任务。</summary>
    /// <param name="value">待规范化的 JSON 元素。</param>
    /// <returns>稳定序列化的 JSON 文本。</returns>
    private static string CanonicalJson(JsonElement value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteCanonical(writer, value);
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>递归按名称排序对象属性，保留数组顺序和 JSON 数据类型。</summary>
    /// <param name="writer">输出写入器。</param>
    /// <param name="value">当前 JSON 元素。</param>
    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject().OrderBy(item => item.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(property.Name);
                WriteCanonical(writer, property.Value);
            }
            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray())
            {
                WriteCanonical(writer, item);
            }
            writer.WriteEndArray();
        }
        else
        {
            value.WriteTo(writer);
        }
    }

    /// <summary>只读取执行时所需的原有配置凭证，不把凭证复制到任务表。</summary>
    /// <param name="configuration">已经校验所有者的配置。</param>
    /// <returns>本次操作使用的凭证。</returns>
    private string ReadSecret(AiConfiguration configuration)
    {
        var secret = configuration.Secret;
        if (secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            return protection.CreateProtector("OpenOrders.AiSecrets.v1").Unprotect(secret);
        }
        return secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? secret[7..].Trim() : secret.Trim();
    }

    /// <summary>返回工具可见的任务摘要，时间全部明确标为 UTC。</summary>
    /// <param name="task">业务任务。</param>
    /// <returns>不包含配置凭证或完整执行结果的摘要。</returns>
    private static object ToSummary(AiScheduledTask task)
    {
        return new
        {
            taskId = task.Id, name = task.Name, kind = task.Kind, status = task.Status,
            enabled = task.Enabled, delivery = task.Delivery, cron = task.Schedule, timeZoneId = task.TimeZoneId,
            nextRunUtc = task.NextRunUtc.HasValue ? DateTime.SpecifyKind(task.NextRunUtc.Value, DateTimeKind.Utc) : (DateTime?)null,
            conversationId = task.ConversationId
        };
    }

    /// <summary>提交成功后唤醒调度器；应用停止过程中的唤醒失败不撤销已经持久化的任务。</summary>
    /// <param name="taskId">用于诊断的业务任务编号。</param>
    private void WakeScheduler(Guid taskId)
    {
        try
        {
            scheduler.Restart();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            logger.LogError(exception, "任务已持久化，等待调度器恢复，任务编号={TaskId}", taskId);
        }
    }
}

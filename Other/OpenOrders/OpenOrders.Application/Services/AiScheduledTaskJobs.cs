using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.Utilities.Base;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Application.Services;

/// <summary>执行 TickerQ 已持久化的 AI、MCP 或微信消息任务；AI 任务与单轮对话共用十分钟超时上限，MCP 与消息任务每次执行最多 120 秒，不自动重试有副作用的操作。</summary>
/// <param name="database">当前执行范围的任务和对话数据库。</param>
/// <param name="tasks">任务校验、取消及 MCP 调用服务。</param>
/// <param name="weixinDelivery">向任务绑定微信私聊投递执行结果的服务。</param>
/// <param name="services">当前执行范围，用于按需解析对话服务，避免构造循环依赖。</param>
/// <param name="clock">UTC 时钟。</param>
/// <param name="logger">记录任务编号、完整异常链和堆栈的诊断日志。</param>
/// <param name="emailService">微信会话过期时把执行结果改发邮件的服务；未注册时不启用邮件兜底。</param>
public sealed class AiScheduledTaskJobs(
    OpenOrdersDbContext database,
    AiScheduledTaskService tasks,
    IServiceProvider services,
    TimeProvider clock,
    ILogger<AiScheduledTaskJobs> logger,
    WeixinScheduledDeliveryService? weixinDelivery = null,
    AiEmailService? emailService = null) : ITickerFunction<AiScheduledTaskRequest>
{
    /// <summary>由 TickerQ 触发，先检查所有权和取消状态，再原子认领任务并保存执行结果。</summary>
    /// <param name="context">携带业务任务编号和本次执行编号的调度上下文。</param>
    /// <param name="cancellationToken">宿主停止或调度取消标记。</param>
    /// <returns>本次执行任务。</returns>
    public async Task ExecuteAsync(TickerFunctionContext<AiScheduledTaskRequest> context, CancellationToken cancellationToken = default)
    {
        if (context.Request == null || context.Request.TaskId == Guid.Empty)
        {
            throw new InvalidOperationException("定时任务请求缺少业务任务编号。");
        }
        await RunAsync(context.Request.TaskId, context.Id, cancellationToken);
    }

    /// <summary>以唯一执行编号运行一次任务，跨调度重复请求和同任务重叠只执行一次。</summary>
    /// <param name="taskId">业务任务编号。</param>
    /// <param name="executionId">TickerQ 的单次任务或循环发生编号。</param>
    /// <param name="cancellationToken">宿主取消标记。</param>
    /// <returns>是否成功认领并完成本次执行；任务已取消、不存在或正在执行时返回 false。</returns>
    public async Task<bool> RunAsync(Guid taskId, Guid executionId, CancellationToken cancellationToken)
    {
        var task = await database.AiScheduledTasks.AsNoTracking().SingleOrDefaultAsync(item => item.Id == taskId, cancellationToken);
        if (task == null || !task.Enabled)
        {
            return false;
        }
        if (task.Kind != "message" && !await database.AiConversations.AnyAsync(
            item => item.Id == task.ConversationId && item.UserName == task.UserName, cancellationToken))
        {
            await tasks.CancelAsync(task.UserName, task.Id, cancellationToken);
            return false;
        }
        var now = clock.GetUtcNow().UtcDateTime;
        var expiredLease = now.AddMinutes(-5);
        var claimed = await database.AiScheduledTasks.Where(item => item.Id == taskId && item.Enabled
            && item.LastExecutionId != executionId && (item.Status != "running" || item.LastRunUtc < expiredLease))
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.Status, "running")
                .SetProperty(item => item.LastRunUtc, now)
                .SetProperty(item => item.LastResult, (string?)null)
                .SetProperty(item => item.LastError, (string?)null)
                .SetProperty(item => item.LastFinishedUtc, (DateTime?)null)
                .SetProperty(item => item.LastExecutionId, executionId), cancellationToken);
        if (claimed == 0)
        {
            return false;
        }
        string? result = null;
        string? error = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // AI 任务要等模型多轮调用（含工具调用）返回，与对话侧共用十分钟上限；其余任务维持 120 秒，避免慢模型被误杀。
        timeout.CancelAfter(task.Kind == "ai" ? AiTimeouts.Chat : TimeSpan.FromSeconds(120));
        try
        {
            if (task.Kind == "ai")
            {
                var chat = services.GetRequiredService<BotSharpChatService>();
                // 后台执行没有实时输出端，传入空的增量回调只为走流式模型请求：连接持续有数据流动，不易被网关按空闲连接掐断；
                // 流式实现内部会汇总全部增量（含工具调用）并返回完整回复，任务结果与之前一致。
                var response = await chat.ChatAsync(task.UserName, task.ConversationId, task.ProviderId, task.SkillId,
                    task.Prompt, timeout.Token, allowScheduling: false,
                    onDelta: static (_, _) => ValueTask.CompletedTask);
                result = response.Reply;
                error = response.Error;
            }
            else if (task.Kind == "mcp")
            {
                result = await tasks.CallMcpAsync(task, timeout.Token);
            }
            else if (task.Kind == "message")
            {
                result = task.Prompt;
            }
            else
            {
                error = "任务类型无效。";
            }
        }
        catch (OperationCanceledException exception)
        {
            logger.LogError(exception, "定时任务执行超时或取消，任务编号={TaskId}", taskId);
            error = "定时任务执行超时或服务已停止，未自动重试；已经发送的外部操作可能已经生效。";
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "定时任务执行失败，任务编号={TaskId}", taskId);
            error = "定时任务执行失败，请检查模型、Skill 或 MCP 配置以及服务连接。未自动重试。";
        }
        if (task.Delivery == "weixin")
        {
            var deliveryText = error ?? result ?? "定时任务已执行，但没有返回文本。";
            if (weixinDelivery == null)
            {
                error = "任务需要微信投递服务，但当前运行环境未注册该服务。";
            }
            else
            {
                using var deliveryTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                deliveryTimeout.CancelAfter(TimeSpan.FromSeconds(20));
                var deliveryMessage = task.Kind == "message" && error == null
                    ? deliveryText
                    : $"定时任务「{task.Name}」{(error == null ? "执行完成" : "执行失败")}：\n\n{deliveryText}";
                try
                {
                    await weixinDelivery.SendAsync(task, executionId, deliveryMessage, deliveryTimeout.Token);
                }
                catch (WeixinSessionExpiredException exception)
                {
                    logger.LogError(exception, "定时任务微信会话已过期，任务编号={TaskId}，尝试改发邮件兜底", taskId);
                    var fallback = await TryEmailFallbackAsync(
                        task, executionId, deliveryMessage, error == null, cancellationToken);
                    if (fallback is { Success: true })
                    {
                        var note = $"（微信会话已过期，本次结果已改发邮件至 {fallback.ToAddress}）";
                        if (error == null)
                        {
                            result = result == null ? note : $"{result}\n\n{note}";
                        }
                        else
                        {
                            error = $"{error}\n\n{note}";
                        }
                    }
                    else
                    {
                        var deliveryError = fallback == null
                            ? exception.Message
                            : $"{exception.Message}\n\n已尝试改发邮件，但邮件未发送成功：{fallback.Message}";
                        error = error == null ? deliveryError : $"{error}\n\n{deliveryError}";
                    }
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "定时任务微信投递未确认，任务编号={TaskId}", taskId);
                    var deliveryError = exception is InvalidOperationException
                        ? exception.Message
                        : "任务结果已生成，但微信回复未确认，请检查微信绑定状态。";
                    error = error == null ? deliveryError : $"{error}\n\n{deliveryError}";
                }
            }
        }
        else if (task.Delivery != "conversation")
        {
            error = "任务投递位置无效。";
        }
        var finishedUtc = clock.GetUtcNow().UtcDateTime;
        var next = task.Schedule == null ? null : AiScheduledTaskService.NextOccurrence(task.Schedule, finishedUtc);
        var status = error != null ? "failed" : task.Schedule == null ? "completed" : "scheduled";
        var savedResult = Limit(result, 64000);
        using var saveTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await database.AiScheduledTasks.Where(item => item.Id == taskId && item.LastExecutionId == executionId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.Status, item => item.Enabled ? status : "cancelled")
                .SetProperty(item => item.LastResult, savedResult)
                .SetProperty(item => item.LastError, error)
                .SetProperty(item => item.LastFinishedUtc, finishedUtc)
                .SetProperty(item => item.NextRunUtc, item => item.Enabled ? next : null)
                .SetProperty(item => item.Enabled, item => item.Enabled && item.Schedule != null), saveTimeout.Token);
        if ((task.Kind is "mcp" or "message" || error != null) && await database.AiConversations.AnyAsync(
            item => item.Id == task.ConversationId && item.UserName == task.UserName, saveTimeout.Token))
        {
            database.AiMessages.Add(new AiMessage
            {
                AiConversationId = task.ConversationId,
                Role = error == null ? "assistant" : "error",
                Content = $"定时任务「{task.Name}」（`{task.Id}`）{(error == null ? "执行完成" : "执行失败")}：\n\n{error ?? savedResult}"
            });
            try
            {
                await database.SaveChangesAsync(saveTimeout.Token);
            }
            catch (DbUpdateException)
            {
                // 执行期间对话被删除时，结果仍保留在任务表，不重试外部副作用。
                logger.LogError("定时任务结果已保存，无法写回原对话，任务编号={TaskId}", taskId);
            }
        }
        return true;
    }

    /// <summary>微信会话过期后的邮件兜底：任务所属用户配置了已启用的邮件配置时，把本次投递文本改发到配置的固定收件邮箱。</summary>
    /// <param name="task">已认领的定时任务（提供所属用户、名称与来源对话）。</param>
    /// <param name="executionId">本次执行编号，用于生成邮件去重键，避免同一轮重复发送。</param>
    /// <param name="deliveryMessage">原本要发往微信的完整投递文本。</param>
    /// <param name="taskSucceeded">任务本身是否执行成功（决定邮件主题中的结果措辞）。</param>
    /// <param name="cancellationToken">宿主取消标记。</param>
    /// <returns>邮件发送结果；邮件服务未注册或用户未配置可用邮箱时返回 null，调用方据此按微信失败处理。</returns>
    private async Task<AiEmailResult?> TryEmailFallbackAsync(
        AiScheduledTask task, Guid executionId, string deliveryMessage, bool taskSucceeded,
        CancellationToken cancellationToken)
    {
        if (emailService == null)
        {
            return null;
        }
        var configurationId = await database.AiConfigurations.AsNoTracking()
            .Where(item => item.UserName == task.UserName && item.Kind == "email" && item.Enabled && item.Secret != "")
            .OrderBy(item => item.Id)
            .Select(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (configurationId == 0)
        {
            return null;
        }
        var subject = BuildFallbackSubject(task.Name, taskSucceeded);
        var body = $"微信私聊会话已过期，定时任务「{task.Name}」的本次结果改由邮件发送。\n\n{deliveryMessage}";
        if (body.Length > 63000)
        {
            body = body[..63000] + "\n（内容过长，已截断。）";
        }
        var conversationId = 0;
        if (task.ConversationId != 0 && await database.AiConversations.AnyAsync(
            item => item.Id == task.ConversationId && item.UserName == task.UserName, cancellationToken))
        {
            conversationId = task.ConversationId;
        }
        using var emailTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        emailTimeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            return await emailService.SendAsync(
                task.UserName, configurationId, subject, body,
                $"scheduled-weixin-fallback-{task.Id:N}-{executionId:N}", conversationId, emailTimeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "定时任务微信会话过期后改发邮件失败，任务编号={TaskId}", task.Id);
            return new AiEmailResult(false, Guid.Empty, string.Empty, "邮件发送出现异常，请检查邮件配置。");
        }
    }

    /// <summary>生成兜底邮件主题：去除控制字符并限制长度，满足邮件发送的主题校验。</summary>
    /// <param name="taskName">任务名称（用户可控输入）。</param>
    /// <param name="taskSucceeded">任务本身是否执行成功。</param>
    /// <returns>不含控制字符且不超过 190 字的主题。</returns>
    private static string BuildFallbackSubject(string taskName, bool taskSucceeded)
    {
        var raw = $"定时任务「{taskName}」{(taskSucceeded ? "执行完成" : "执行失败")}（微信会话已过期，改发邮件）";
        var cleaned = new string(raw.Select(character => char.IsControl(character) ? ' ' : character).ToArray()).Trim();
        return cleaned.Length <= 190 ? cleaned : cleaned[..190];
    }

    /// <summary>限制单次结果存储大小，并明确告知文本已截断。</summary>
    /// <param name="value">原始结果文本。</param>
    /// <param name="maximum">允许保存的最大字符数。</param>
    /// <returns>原始文本、带截断提示的文本或 null。</returns>
    private static string? Limit(string? value, int maximum)
    {
        const string suffix = "\n（结果过长，已截断。）";
        return value == null || value.Length <= maximum ? value : value[..(maximum - suffix.Length)] + suffix;
    }
}

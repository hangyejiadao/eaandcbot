using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.Utilities.Base;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Application.Services;

/// <summary>执行 TickerQ 已持久化的 AI、MCP 或微信消息任务；每次执行最多 120 秒，不自动重试有副作用的操作。</summary>
/// <param name="database">当前执行范围的任务和对话数据库。</param>
/// <param name="tasks">任务校验、取消及 MCP 调用服务。</param>
/// <param name="weixinDelivery">向任务绑定微信私聊投递执行结果的服务。</param>
/// <param name="services">当前执行范围，用于按需解析对话服务，避免构造循环依赖。</param>
/// <param name="clock">UTC 时钟。</param>
/// <param name="logger">记录任务编号、完整异常链和堆栈的诊断日志。</param>
public sealed class AiScheduledTaskJobs(
    OpenOrdersDbContext database,
    AiScheduledTaskService tasks,
    IServiceProvider services,
    TimeProvider clock,
    ILogger<AiScheduledTaskJobs> logger,
    WeixinScheduledDeliveryService? weixinDelivery = null) : ITickerFunction<AiScheduledTaskRequest>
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
        timeout.CancelAfter(TimeSpan.FromSeconds(120));
        try
        {
            if (task.Kind == "ai")
            {
                var chat = services.GetRequiredService<BotSharpChatService>();
                var response = await chat.ChatAsync(task.UserName, task.ConversationId, task.ProviderId, task.SkillId,
                    task.Prompt, timeout.Token, allowScheduling: false);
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
                try
                {
                    var deliveryMessage = task.Kind == "message" && error == null
                        ? deliveryText
                        : $"定时任务「{task.Name}」{(error == null ? "执行完成" : "执行失败")}：\n\n{deliveryText}";
                    await weixinDelivery.SendAsync(task, executionId, deliveryMessage, deliveryTimeout.Token);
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

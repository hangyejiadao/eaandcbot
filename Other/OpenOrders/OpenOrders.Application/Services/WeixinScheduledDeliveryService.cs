using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>向已绑定微信私聊投递后台任务结果，凭证和上下文只在当前执行作用域解密。</summary>
/// <param name="database">当前用户的微信绑定及会话映射数据库。</param>
/// <param name="protocol">执行微信发送请求的协议客户端。</param>
/// <param name="protection">解密微信登录和上下文凭据的数据保护服务。</param>
/// <param name="logger">记录上下文凭证被确认失效及清理结果的诊断日志。</param>
public sealed class WeixinScheduledDeliveryService(
    OpenOrdersDbContext database,
    WeixinProtocolClient protocol,
    IDataProtectionProvider protection,
    ILogger<WeixinScheduledDeliveryService> logger)
{
    /// <summary>向任务创建时绑定的微信私聊发送一轮结果，使用最近收到消息的上下文凭据。</summary>
    /// <param name="task">已经校验并认领的微信投递任务。</param>
    /// <param name="executionId">本次 TickerQ 执行编号，用于生成稳定的发送客户端编号。</param>
    /// <param name="text">需要发送的结果文本。</param>
    /// <param name="cancellationToken">执行取消标记。</param>
    /// <returns>所有文字分段均得到微信接口确认后的异步操作。</returns>
    /// <exception cref="InvalidOperationException">绑定、会话映射不可用，或上下文凭证已被微信确认失效时抛出；确认失效时本地保存的凭证会被清除。</exception>
    public async Task SendAsync(AiScheduledTask task, Guid executionId, string text,
        CancellationToken cancellationToken)
    {
        if (task.Delivery != "weixin" || string.IsNullOrWhiteSpace(task.WeixinBotId)
            || string.IsNullOrWhiteSpace(task.WeixinPeerId))
        {
            throw new InvalidOperationException("任务没有完整的微信投递目标。");
        }
        var account = await database.WeixinAccounts.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == task.UserName && item.BotId == task.WeixinBotId && item.Enabled,
            cancellationToken);
        if (account == null)
        {
            throw new InvalidOperationException("微信绑定不存在、已暂停或登录已失效。");
        }
        var mapping = await database.WeixinConversations.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == task.UserName && item.BotId == task.WeixinBotId
                && item.PeerId == task.WeixinPeerId,
            cancellationToken);
        if (mapping == null || string.IsNullOrWhiteSpace(mapping.ProtectedContextToken))
        {
            throw new InvalidOperationException("微信私聊上下文不存在，请先从该微信对话发送一条消息。");
        }
        var token = protection.CreateProtector("OpenOrders.WeixinTokens.v1").Unprotect(account.ProtectedToken);
        var contextToken = protection.CreateProtector("OpenOrders.WeixinContextTokens.v1")
            .Unprotect(mapping.ProtectedContextToken);
        var message = string.IsNullOrWhiteSpace(text) ? "定时任务已执行，但没有返回文本。" : text;
        var part = 0;
        try
        {
            foreach (var chunk in WeixinMessageService.SplitReply(message))
            {
                await protocol.SendTextAsync(account.BaseUrl, token, task.WeixinPeerId, contextToken,
                    $"openorders-scheduled-{task.Id:N}-{executionId:N}-{part++}", chunk, cancellationToken);
            }
        }
        catch (WeixinProtocolException exception) when (WeixinContextInvalidation.IsConfirmedDead(exception))
        {
            logger.LogError(exception, "微信上下文凭证已被确认失效，清除本地保存的上下文，任务编号={TaskId}", task.Id);
            using var clearTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await WeixinContextInvalidation.ClearAsync(
                database, task.UserName, task.WeixinBotId, task.WeixinPeerId, clearTimeout.Token);
            throw new InvalidOperationException(WeixinContextInvalidation.UserMessage, exception);
        }
    }
}

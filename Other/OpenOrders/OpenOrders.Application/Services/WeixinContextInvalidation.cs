using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>识别并清理已被微信确认失效的私聊上下文凭证，使状态查询和界面不再误报存在可用上下文。</summary>
public static class WeixinContextInvalidation
{
    /// <summary>上下文已失效的用户提示，供各投递入口统一文案。</summary>
    public const string UserMessage = "微信会话上下文已失效：保存的凭证已被微信拒绝，通常是太久没有在该微信对话中收到新消息。请在微信中向机器人发送任意一条消息，收到新消息后即可恢复发送。";

    /// <summary>判断协议异常是否表示已保存上下文凭证被微信确认失效。</summary>
    /// <param name="exception">协议层最终抛出的异常；发送方已先带凭证发送、再移除凭证重试，两次均被判为上下文失败时该标记为真。</param>
    /// <returns>应清除本地保存的上下文凭证时为 true；限流等其他 -2 错误为 false。</returns>
    public static bool IsConfirmedDead(WeixinProtocolException exception)
    {
        return exception.Code == -2 && exception.RetryWithoutContextToken;
    }

    /// <summary>清空指定私聊映射保存的上下文凭证；下一次收到该私聊的微信消息时会自动写入新凭证。</summary>
    /// <param name="database">微信会话映射数据库。</param>
    /// <param name="userName">网站用户名。</param>
    /// <param name="botId">机器人标识。</param>
    /// <param name="peerId">扫码人私聊标识。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>清除完成的任务。</returns>
    public static async Task ClearAsync(
        OpenOrdersDbContext database,
        string userName,
        string botId,
        string peerId,
        CancellationToken cancellationToken)
    {
        await database.WeixinConversations
            .Where(item => item.UserName == userName && item.BotId == botId && item.PeerId == peerId)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(item => item.ProtectedContextToken, "")
                    .SetProperty(item => item.ContextUpdatedUtc, (DateTime?)null),
                cancellationToken);
    }
}

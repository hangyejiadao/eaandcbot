using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>按账号轮询微信文字，持久化去重记录后调用本人 AI，并只回复来源私聊。</summary>
/// <param name="database">本轮独立作用域的绑定、消息及对话数据库。</param>
/// <param name="protocol">不自动重试发送的微信协议客户端。</param>
/// <param name="chat">复用网站模型、Skill、邮件和 MCP 的对话服务。</param>
/// <param name="protection">微信登录凭证的解密服务。</param>
/// <param name="logger">仅记录本地消息编号与异常类型的诊断日志。</param>
public sealed class WeixinMessageService(OpenOrdersDbContext database, WeixinProtocolClient protocol,
    BotSharpChatService chat, IDataProtectionProvider protection, ILogger<WeixinMessageService> logger)
{
    /// <summary>处理一个长轮询批次，完成所有消息后才提交下一游标。</summary>
    /// <param name="owner">接收任务所属网站用户。</param>
    /// <param name="generation">启动任务时的绑定版本，过期任务不能继续操作。</param>
    /// <param name="cancellationToken">暂停、换配置或宿主停止时的取消标记。</param>
    /// <returns>单批次的接收及处理任务。</returns>
    public async Task PollOnceAsync(string owner, Guid generation, CancellationToken cancellationToken)
    {
        var account = await database.WeixinAccounts.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.Generation == generation && item.Enabled, cancellationToken);
        if (account == null)
        {
            return;
        }
        var token = protection.CreateProtector("OpenOrders.WeixinTokens.v1").Unprotect(account.ProtectedToken);
        JsonElement batch;
        try
        {
            batch = await protocol.GetUpdatesAsync(account.BaseUrl, token, account.Cursor, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // 长轮询等待超时不代表 token 失效；沿用原游标继续等待。
            return;
        }
        await EnsureCurrentAsync(account, cancellationToken);
        if (batch.TryGetProperty("msgs", out var messages) && messages.ValueKind == JsonValueKind.Array)
        {
            foreach (var message in messages.EnumerateArray())
            {
                await ProcessMessageAsync(account, token, message, cancellationToken);
            }
        }
        var cursor = WeixinProtocolClient.ReadString(batch, "get_updates_buf");
        if (cursor.Length > 262144)
        {
            throw new InvalidOperationException("微信游标长度无效。");
        }
        await database.WeixinAccounts.Where(item => item.UserName == owner && item.Generation == generation && item.Enabled)
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.Cursor, item => cursor == "" ? item.Cursor : cursor)
                .SetProperty(item => item.Status, "connected")
                .SetProperty(item => item.LastError, (string?)null)
                .SetProperty(item => item.LastPollUtc, DateTime.UtcNow), cancellationToken);
    }

    /// <summary>校验绑定仍有效；用户暂停或解绑后旧任务不能再发送回复。</summary>
    /// <param name="account">该接收任务开始时读取的账号版本。</param>
    /// <param name="cancellationToken">任务取消标记。</param>
    /// <returns>版本校验任务。</returns>
    private async Task EnsureCurrentAsync(WeixinAccount account, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!await database.WeixinAccounts.AnyAsync(item => item.UserName == account.UserName
            && item.Generation == account.Generation && item.Enabled, cancellationToken))
        {
            throw new OperationCanceledException("微信绑定已变更，旧接收任务已停止。", cancellationToken);
        }
    }

    /// <summary>只处理扫码人的完整文字消息，认领消息后不因重放再次运行有副作用的 AI 工具。</summary>
    /// <param name="account">已校验的账号、网站用户及模型选择。</param>
    /// <param name="token">只在当前作用域使用的解密登录凭证。</param>
    /// <param name="message">微信返回的单条消息。</param>
    /// <param name="cancellationToken">暂停、解绑或宿主停止时的取消标记。</param>
    /// <returns>消息认领、AI 执行及来源私聊回复任务。</returns>
    private async Task ProcessMessageAsync(WeixinAccount account, string token, JsonElement message, CancellationToken cancellationToken)
    {
        var peer = WeixinProtocolClient.ReadString(message, "from_user_id");
        var target = WeixinProtocolClient.ReadString(message, "to_user_id");
        var id = WeixinProtocolClient.ReadString(message, "message_id");
        var context = WeixinProtocolClient.ReadString(message, "context_token");
        if (!string.Equals(peer, account.AllowedUserId, StringComparison.Ordinal)
            || (!string.IsNullOrEmpty(target) && target != account.BotId)
            || ReadNumber(message, "message_type") != 1 || ReadNumber(message, "message_state") != 2
            || string.IsNullOrWhiteSpace(id) || id.Length > 256 || string.IsNullOrWhiteSpace(context) || context.Length > 8192
            || !message.TryGetProperty("item_list", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return;
        }
        var texts = new List<string>();
        foreach (var item in items.EnumerateArray())
        {
            if (ReadNumber(item, "type") == 1 && item.TryGetProperty("text_item", out var textItem))
            {
                texts.Add(WeixinProtocolClient.ReadString(textItem, "text"));
            }
        }
        var text = string.Join("\n", texts).Trim();
        if (text.Length == 0 || await database.WeixinInboxMessages.AnyAsync(item => item.BotId == account.BotId
            && item.RemoteMessageId == id, cancellationToken))
        {
            return;
        }
        await EnsureCurrentAsync(account, cancellationToken);
        var inbox = new WeixinInboxMessage { UserName = account.UserName, BotId = account.BotId, RemoteMessageId = id };
        database.WeixinInboxMessages.Add(inbox);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            database.Entry(inbox).State = EntityState.Detached;
            if (await database.WeixinInboxMessages.AnyAsync(item => item.BotId == account.BotId && item.RemoteMessageId == id,
                cancellationToken))
            {
                return;
            }
            throw;
        }
        try
        {
            var reset = text.Equals("/new", StringComparison.OrdinalIgnoreCase);
            var conversationId = await GetConversationAsync(account, peer, reset, context, cancellationToken);
            var reply = text.Length > 16000 ? "消息最多支持 16000 字符，请缩短后重新发送。"
                : reset ? "已开始新的微信 AI 对话。" : "";
            var aiFailed = false;
            if (reply.Length == 0)
            {
                await EnsureCurrentAsync(account, cancellationToken);
                var result = await chat.ChatAsync(account.UserName, conversationId, account.ProviderId,
                    account.SkillId, text, cancellationToken, modelName: account.Model);
                reply = result.Reply ?? result.Error ?? "AI 暂未返回回复，请在网站中检查模型配置。";
                aiFailed = result.Error != null;
            }
            var part = 0;
            foreach (var chunk in SplitReply(reply))
            {
                await EnsureCurrentAsync(account, cancellationToken);
                await protocol.SendTextAsync(account.BaseUrl, token, peer, context,
                    $"openorders-{inbox.Id:N}-{part++}", chunk, cancellationToken);
            }
            await SaveResultAsync(inbox.Id, aiFailed ? "failed" : "replied", aiFailed ? "AI 执行失败，错误说明已回复微信。" : null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException
            or WeixinProtocolException or JsonException or InvalidOperationException or ArgumentException or CryptographicException or DbUpdateException)
        {
            logger.LogError(exception, "微信消息处理未完成，本地消息={MessageId}", inbox.Id);
            await SaveResultAsync(inbox.Id, "unconfirmed", "处理或回复未获确认，未自动重复执行；请在网站查看 AI 历史。");
            if (exception is WeixinProtocolException { Code: -14 } || cancellationToken.IsCancellationRequested)
            {
                throw;
            }
        }
    }

    /// <summary>读取当前扫码人的独立会话；旧会话已删除或收到 /new 时创建新会话。</summary>
    /// <param name="account">已校验的网站用户及微信机器人。</param>
    /// <param name="peer">已校验的扫码人标识。</param>
    /// <param name="reset">是否明确要求新开对话。</param>
    /// <param name="contextToken">本条微信来信提供的上下文凭据，用于后续定时任务回复。</param>
    /// <param name="cancellationToken">任务取消标记。</param>
    /// <returns>属于同一网站用户的持久化 AI 会话编号。</returns>
    private async Task<int> GetConversationAsync(WeixinAccount account, string peer, bool reset, string contextToken,
        CancellationToken cancellationToken)
    {
        var mapping = await database.WeixinConversations.SingleOrDefaultAsync(item => item.UserName == account.UserName
            && item.BotId == account.BotId && item.PeerId == peer, cancellationToken);
        if (!reset && mapping != null && await database.AiConversations.AnyAsync(item => item.Id == mapping.ConversationId
            && item.UserName == account.UserName, cancellationToken))
        {
            mapping.ProtectedContextToken = protection.CreateProtector("OpenOrders.WeixinContextTokens.v1").Protect(contextToken);
            mapping.ContextUpdatedUtc = DateTime.UtcNow;
            await database.SaveChangesAsync(cancellationToken);
            return mapping.ConversationId;
        }
        var conversation = new AiConversation { UserName = account.UserName, Title = "微信对话" };
        database.AiConversations.Add(conversation);
        await database.SaveChangesAsync(cancellationToken);
        if (mapping == null)
        {
            mapping = new WeixinConversation { UserName = account.UserName, BotId = account.BotId, PeerId = peer };
            database.WeixinConversations.Add(mapping);
        }
        mapping.ConversationId = conversation.Id;
        mapping.ProtectedContextToken = protection.CreateProtector("OpenOrders.WeixinContextTokens.v1").Protect(contextToken);
        mapping.ContextUpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        return conversation.Id;
    }

    /// <summary>即使来源请求被取消，也尽量保存消息回执，防止恢复后再次执行。</summary>
    /// <param name="id">已经认领的本地消息编号。</param>
    /// <param name="status">最终处理状态。</param>
    /// <param name="error">不含消息正文或凭证的说明。</param>
    /// <returns>有十秒上限的独立保存任务。</returns>
    private async Task SaveResultAsync(Guid id, string status, string? error)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await database.WeixinInboxMessages.Where(item => item.Id == id).ExecuteUpdateAsync(update => update
            .SetProperty(item => item.Status, status).SetProperty(item => item.Error, error), timeout.Token);
    }

    /// <summary>读取固定协议中的数字字段，缺失或类型不符时返回零。</summary>
    /// <param name="json">远程 JSON 对象。</param>
    /// <param name="name">固定属性名称。</param>
    /// <returns>数字字段或零。</returns>
    private static int ReadNumber(JsonElement json, string name)
    {
        return json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;
    }

    /// <summary>按 UTF-8 字节分段且不切断 Unicode 字符，超长回复提示到网站查看完整内容。</summary>
    /// <param name="reply">完整的 AI 回复。</param>
    /// <returns>每段不超过约 2800 字节、总计最多约 28000 字节的文字。</returns>
    public static IReadOnlyList<string> SplitReply(string reply)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var bytes = 0;
        var total = 0;
        foreach (var rune in reply.EnumerateRunes())
        {
            if (total + rune.Utf8SequenceLength > 27600)
            {
                parts.Add(current.ToString());
                parts.Add("（回复过长，完整内容请在网站 AI 历史中查看。）");
                return parts.Where(item => item.Length > 0).ToList();
            }
            if (bytes + rune.Utf8SequenceLength > 2800)
            {
                parts.Add(current.ToString());
                current.Clear();
                bytes = 0;
            }
            current.Append(rune.ToString());
            bytes += rune.Utf8SequenceLength;
            total += rune.Utf8SequenceLength;
        }
        if (current.Length > 0)
        {
            parts.Add(current.ToString());
        }
        return parts;
    }
}

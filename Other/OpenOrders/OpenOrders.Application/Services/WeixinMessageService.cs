using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>按账号轮询微信消息（文字、图片与文件），持久化去重记录后调用本人 AI，并只回复来源私聊。</summary>
/// <param name="database">本轮独立作用域的绑定、消息及对话数据库。</param>
/// <param name="protocol">不自动重试发送的微信协议客户端。</param>
/// <param name="chat">复用网站模型、Skill、邮件和 MCP 的对话服务。</param>
/// <param name="protection">微信登录凭证的解密服务。</param>
/// <param name="logger">仅记录本地消息编号与异常类型的诊断日志。</param>
/// <param name="attachments">可选的对话附件暂存服务；为空时图片与文件消息只回复未启用说明。</param>
/// <param name="media">可选的微信媒体下载与解密服务；为空时图片与文件消息只回复未启用说明。</param>
/// <param name="probe">可选的多模态探针服务；账号模型从未检测时在带附件对话前自动判定一次。</param>
public sealed class WeixinMessageService(OpenOrdersDbContext database, WeixinProtocolClient protocol,
    BotSharpChatService chat, IDataProtectionProvider protection, ILogger<WeixinMessageService> logger,
    AiChatAttachmentService? attachments = null, WeixinMediaService? media = null,
    AiModelMultimodalProbeService? probe = null)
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
        var mediaResults = new List<WeixinMediaParseResult>();
        var hasUnsupportedMedia = false;
        foreach (var item in items.EnumerateArray())
        {
            int itemType = ReadNumber(item, "type");
            if (itemType == 1 && item.TryGetProperty("text_item", out var textItem))
            {
                texts.Add(WeixinProtocolClient.ReadString(textItem, "text"));
            }
            else if (itemType is 2 or 4)
            {
                mediaResults.Add(WeixinMediaService.ParseItem(item));
            }
            else if (WeixinMediaService.IsUnsupportedMediaType(itemType))
            {
                hasUnsupportedMedia = true;
            }
        }
        var text = string.Join("\n", texts).Trim();
        if ((text.Length == 0 && mediaResults.Count == 0 && !hasUnsupportedMedia)
            || await database.WeixinInboxMessages.AnyAsync(item => item.BotId == account.BotId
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
            var reply = "";
            var aiFailed = false;
            if (reset)
            {
                reply = "已开始新的微信 AI 对话。";
            }
            else if (mediaResults.Count == 0 && hasUnsupportedMedia && text.Length == 0)
            {
                reply = "暂不支持语音/视频消息，可以发图片或文件。";
            }
            else if (text.Length > 16000)
            {
                reply = "消息最多支持 16000 字符，请缩短后重新发送。";
            }
            else if (mediaResults.Count > 0)
            {
                (reply, aiFailed) = await ReplyWithMediaAsync(
                    account, conversationId, text, mediaResults, cancellationToken);
            }
            else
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

    /// <summary>下载并暂存一条消息的图片与文件附件，再随文字一起调用对话服务；单个附件失败只影响该附件并在回复中注明。</summary>
    /// <param name="account">已校验的账号、网站用户及模型选择。</param>
    /// <param name="conversationId">本条消息所属的持久化会话编号。</param>
    /// <param name="text">消息中的文字部分；为空时使用默认查看附件的提示。</param>
    /// <param name="mediaResults">按出现顺序解析出的媒体项，包含不可下载项的原因。</param>
    /// <param name="cancellationToken">暂停、解绑或宿主停止时的取消标记。</param>
    /// <returns>回复文本及 AI 是否失败；附件整体失败时回复原因且不标记 AI 失败。</returns>
    private async Task<(string Reply, bool AiFailed)> ReplyWithMediaAsync(
        WeixinAccount account,
        int conversationId,
        string text,
        IReadOnlyList<WeixinMediaParseResult> mediaResults,
        CancellationToken cancellationToken)
    {
        await EnsureCurrentAsync(account, cancellationToken);
        if (mediaResults.Any(item => item.Reference != null))
        {
            string? gate = await EnsureAttachmentModelAsync(account, cancellationToken);
            if (gate != null)
            {
                return (gate, false);
            }
        }

        var stagedIds = new List<string>();
        var failures = new List<string>();
        foreach (var candidate in mediaResults.Take(AiChatAttachmentService.MaximumAttachmentsPerMessage))
        {
            if (candidate.Reference == null)
            {
                logger.LogWarning(
                    "微信附件缺少可下载的媒体引用，字段形状={Shape}",
                    candidate.Shape);
                failures.Add(candidate.Problem ?? "附件缺少下载信息，没能取下来。");
                continue;
            }

            try
            {
                if (attachments == null || media == null)
                {
                    throw new WeixinMediaException("附件功能未启用，暂时无法接收附件。");
                }

                byte[] bytes = await media.DownloadAsync(candidate.Reference, cancellationToken);
                using var stream = new MemoryStream(bytes);
                string fileName = candidate.Reference.FileName
                    ?? (candidate.Reference.ItemType == 2 ? "weixin-image.png" : "weixin-file");
                var staged = await attachments.StageAsync(account.UserName, fileName, stream, cancellationToken);
                stagedIds.Add(staged.Id);
            }
            catch (Exception exception) when (exception is WeixinMediaException or ArgumentException
                or HttpRequestException or CryptographicException or IOException)
            {
                logger.LogError(exception, "微信附件下载或暂存失败，项类型={ItemType}", candidate.Reference.ItemType);
                failures.Add(exception is WeixinMediaException or ArgumentException
                    ? exception.Message
                    : "附件下载失败，请稍后重试。");
            }
        }

        int extra = mediaResults.Count - AiChatAttachmentService.MaximumAttachmentsPerMessage;
        string extraNote = extra > 0
            ? $"（一次最多处理 {AiChatAttachmentService.MaximumAttachmentsPerMessage} 个附件，已忽略多出的 {extra} 个。）"
            : "";
        if (stagedIds.Count == 0)
        {
            string reason = failures.Count > 0 ? failures[0] : "附件没能取下来。";
            string countNote = failures.Count > 1 ? $"（共 {failures.Count} 个附件未能处理）" : "";
            return ($"附件没取下来：{reason}{countNote}{extraNote}", false);
        }

        var chatText = text.Length == 0 ? "请查看我发的附件。" : text;
        var result = await chat.ChatAsync(account.UserName, conversationId, account.ProviderId,
            account.SkillId, chatText, cancellationToken, modelName: account.Model, attachmentIds: stagedIds);
        var reply = result.Reply ?? result.Error ?? "AI 暂未返回回复，请在网站中检查模型配置。";
        if (failures.Count > 0)
        {
            reply += $"\n（另有 {failures.Count} 个附件未能处理：{failures[0]}）";
        }

        return (reply + extraNote, result.Error != null);
    }

    /// <summary>确保账号所选模型可接收附件：已开启直接放行，已确认不支持时返回说明，从未检测时先用探针判定并落库。</summary>
    /// <param name="account">已校验的账号、网站用户及模型选择。</param>
    /// <param name="cancellationToken">暂停、解绑或宿主停止时的取消标记，探针另有三十秒上限。</param>
    /// <returns>需要直接回复用户的说明；可继续带附件对话或应交由对话服务既有规则处理时为空。</returns>
    private async Task<string?> EnsureAttachmentModelAsync(WeixinAccount account, CancellationToken cancellationToken)
    {
        if (probe == null)
        {
            return null;
        }

        var configuration = await database.AiConfigurations
            .Include(item => item.ProviderModels)
            .SingleOrDefaultAsync(item => item.Id == account.ProviderId
                && item.UserName == account.UserName && item.Kind == "provider", cancellationToken);
        if (configuration == null)
        {
            return null;
        }

        string modelName = string.IsNullOrWhiteSpace(account.Model)
            ? configuration.Model.Trim()
            : account.Model.Trim();
        var row = configuration.ProviderModels.FirstOrDefault(item =>
            string.Equals(item.Name, modelName, StringComparison.OrdinalIgnoreCase));
        if (row is { Multimodal: true })
        {
            return null;
        }

        const string notSupported = "当前模型不支持图片和文件附件，请在网站将微信使用的模型切换为多模态模型，或在配置管理中对该模型点“自动检测”后再试。";
        if (row is { MultimodalCheckedUtc: not null })
        {
            return notSupported;
        }

        if (row == null && configuration.ProviderModels.Count > 0)
        {
            return null;
        }

        Uri endpoint;
        try
        {
            endpoint = BotSharpChatService.NormalizeEndpoint(configuration.Url);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "微信附件多模态检测的模型地址无效，配置编号={ProviderId}", account.ProviderId);
            return null;
        }

        string apiKey;
        try
        {
            apiKey = ReadAiSecret(configuration);
        }
        catch (CryptographicException exception)
        {
            logger.LogError(exception, "微信附件多模态检测无法解密模型凭证，配置编号={ProviderId}", account.ProviderId);
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var result = await probe.ProbeAsync(endpoint, modelName, apiKey, timeout.Token);
        if (result.Outcome == AiMultimodalProbeOutcome.Failed)
        {
            return null;
        }

        bool supported = result.Outcome == AiMultimodalProbeOutcome.Supported;
        row ??= new AiProviderModel { AiConfigurationId = configuration.Id, Name = modelName };
        if (!configuration.ProviderModels.Contains(row))
        {
            configuration.ProviderModels.Add(row);
        }

        row.Multimodal = supported;
        row.MultimodalCheckedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        return supported ? null : notSupported;
    }

    /// <summary>读取模型配置的凭证，兼容数据保护密文和历史明文，规则与对话服务保持一致。</summary>
    /// <param name="configuration">账号所选的大模型配置。</param>
    /// <returns>可用于探针请求的明文凭证。</returns>
    private string ReadAiSecret(AiConfiguration configuration)
    {
        var secret = configuration.Secret;
        if (secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            return protection.CreateProtector("OpenOrders.AiSecrets.v1").Unprotect(secret);
        }

        return secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? secret[7..].Trim() : secret.Trim();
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

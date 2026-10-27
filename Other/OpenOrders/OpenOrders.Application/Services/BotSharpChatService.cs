using System.ClientModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BotSharp.Abstraction.Agents.Models;
using BotSharp.Abstraction.Conversations.Models;
using BotSharp.Abstraction.Files.Models;
using BotSharp.Abstraction.Functions.Models;
using BotSharp.Abstraction.MLTasks.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>将现有用户配置、SQLite 历史、MCP 工具及后台任务管理接入 BotSharp 原生代理及模型提供器。</summary>
/// <param name="database">现有会话和配置数据库。</param>
/// <param name="protection">现有密钥保护服务，兼容已保存的凭证。</param>
/// <param name="mcp">现有 HTTP、SSE 和标准输入输出 MCP 客户端。</param>
/// <param name="completion">基于官方提供器的 BotSharp 对话实现。</param>
/// <param name="providers">当前请求独享的模型配置集合，不与其他用户共享。</param>
/// <param name="logger">仅记录操作上下文的诊断日志。</param>
/// <param name="scheduledTasks">可选的本地后台任务工具，使用独立接口避免与任务执行器循环依赖。</param>
/// <param name="email">可选的本人邮件配置和发送服务，普通对话及后台执行均可使用。</param>
/// <param name="skills">可选的本地 Skill 配置管理工具，网站与微信的普通对话均可使用。</param>
/// <param name="chatAttachments">可选的对话附件存储服务；为空时不接受任何附件。</param>
/// <param name="chatRuns">可选的在途对话取消登记；为空时不支持从其他请求取消本轮。</param>
public sealed class BotSharpChatService(
    OpenOrdersDbContext database,
    IDataProtectionProvider protection,
    McpClientService mcp,
    BotSharpCompletionProvider completion,
    List<LlmProviderSetting> providers,
    ILogger<BotSharpChatService> logger,
    IAiScheduledTaskToolService? scheduledTasks = null,
    AiEmailService? email = null,
    IAiSkillToolService? skills = null,
    AiChatAttachmentService? chatAttachments = null,
    AiChatRunRegistry? chatRuns = null)
{
    /// <summary>执行一轮对话，以本轮注册工具说明后台能力，并保留会话编号、用户隔离及成功或错误消息。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="conversationId">会话编号，零表示新建。</param>
    /// <param name="providerId">当前用户启用的模型配置编号。</param>
    /// <param name="skillId">可选的当前用户指令配置编号。</param>
    /// <param name="message">最多 16000 字符的用户输入。</param>
    /// <param name="cancellationToken">请求断开取消标记，总处理时间另限制为十分钟。</param>
    /// <param name="allowScheduling">普通对话默认允许管理后台任务；定时执行必须传入 false 防止递归创建或取消任务。</param>
    /// <param name="onDelta">可选的模型文字增量回调；为空时使用原有非流式模型请求。</param>
    /// <param name="onProgress">可选的执行步骤状态回调，只包含可安全展示的脱敏信息。</param>
    /// <param name="modelName">可选的项目内模型名称；为空时使用项目默认模型。</param>
    /// <param name="attachmentIds">可选的已暂存附件标识；仅所选模型开启多模态时接受，正文为空时必须提供附件。</param>
    /// <param name="runId">可选的本轮运行标识；提供后本轮登记到取消注册表，本人可按标识或会话编号取消。</param>
    /// <returns>兼容现有前端的对话结果。</returns>
    public async Task<BotSharpChatResult> ChatAsync(
        string owner,
        int conversationId,
        int providerId,
        int? skillId,
        string message,
        CancellationToken cancellationToken,
        bool allowScheduling = true,
        Func<string, CancellationToken, ValueTask>? onDelta = null,
        Func<BotSharpChatProgress, CancellationToken, ValueTask>? onProgress = null,
        string? modelName = null,
        IReadOnlyList<string>? attachmentIds = null,
        string? runId = null)
    {
        if (string.IsNullOrWhiteSpace(owner))
        {
            return new(401, 0, null, "请先登录。");
        }
        message ??= string.Empty;
        bool hasAttachments = attachmentIds is { Count: > 0 };
        if ((string.IsNullOrWhiteSpace(message) && !hasAttachments) || message.Length > 16000)
        {
            return new(400, 0, null, "请输入消息，最多 16000 字。");
        }
        var provider = await database.AiConfigurations
            .Include(item => item.ProviderModels)
            .SingleOrDefaultAsync(
                item => item.Id == providerId && item.UserName == owner && item.Kind == "provider" && item.Enabled,
                cancellationToken);
        if (provider == null)
        {
            return new(400, 0, null, "请先配置并选择已启用的大模型服务。");
        }
        string selectedModel = string.IsNullOrWhiteSpace(modelName)
            ? provider.Model.Trim()
            : modelName.Trim();
        bool modelAvailable = provider.ProviderModels.Count == 0
            ? string.Equals(provider.Model, selectedModel, StringComparison.OrdinalIgnoreCase)
            : provider.ProviderModels.Any(item =>
                string.Equals(item.Name, selectedModel, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(selectedModel) || !modelAvailable)
        {
            return new(400, 0, null, "所选模型已不可用，请刷新页面后重新选择。");
        }
        var conversation = conversationId == 0
            ? new AiConversation
            {
                UserName = owner,
                Title = string.IsNullOrWhiteSpace(message) ? "新对话" : message[..Math.Min(40, message.Length)]
            }
            : await database.AiConversations.SingleOrDefaultAsync(
                item => item.Id == conversationId && item.UserName == owner, cancellationToken);
        if (conversation == null)
        {
            return new(404, 0, null, "对话不存在。");
        }
        var instruction = string.Empty;
        if (skillId.HasValue)
        {
            var skill = await database.AiConfigurations.SingleOrDefaultAsync(
                item => item.Id == skillId && item.UserName == owner && item.Kind == "skill" && item.Enabled,
                cancellationToken);
            if (skill == null)
            {
                return new(400, conversation.Id, null, "所选 Skill 不可用。");
            }
            instruction = skill.Content;
        }
        AiProviderModel? selectedModelRow = provider.ProviderModels.FirstOrDefault(item =>
            string.Equals(item.Name, selectedModel, StringComparison.OrdinalIgnoreCase));
        bool multimodal = selectedModelRow?.Multimodal ?? false;
        IReadOnlyList<AiStagedAttachment> stagedAttachments = [];
        if (hasAttachments)
        {
            if (chatAttachments == null)
            {
                return new(400, conversation.Id, null, "附件服务未启用，无法发送附件。");
            }
            if (!multimodal)
            {
                return new(400, conversation.Id, null, "当前模型未开启多模态支持，无法发送附件。请在配置管理中为该模型勾选“支持多模态”，或改选多模态模型。");
            }
            try
            {
                stagedAttachments = await chatAttachments.PeekAsync(owner, attachmentIds!, cancellationToken);
            }
            catch (ArgumentException exception)
            {
                logger.LogError(exception, "BotSharp 对话附件校验失败，配置编号={ProviderId}", providerId);
                return new(400, conversation.Id, null, exception.Message);
            }
        }
        CancellationTokenSource? runCancel = chatRuns?.BeginRun(owner, runId);
        if (runCancel != null && conversation.Id > 0)
        {
            chatRuns!.AttachConversation(owner, conversation.Id, runCancel);
        }
        using var timeout = runCancel == null
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, runCancel.Token);
        timeout.CancelAfter(AiTimeouts.Chat);
        var tools = new Dictionary<string, BotSharpMcpTool>(StringComparer.Ordinal);
        IReadOnlyList<FunctionDef> localTools = [];
        IReadOnlyList<FunctionDef> emailTools = [];
        IReadOnlyList<FunctionDef> skillTools = [];
        AiMessage? sourceMessage = null;
        List<AiMessageAttachment> messageAttachments = [];
        try
        {
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("prepare", "system", "running", "正在准备对话", "正在校验模型与会话配置"),
                timeout.Token);
            if (conversation.Id == 0)
            {
                database.AiConversations.Add(conversation);
            }
            sourceMessage = new AiMessage { Role = "user", Content = message };
            conversation.Messages.Add(sourceMessage);
            await database.SaveChangesAsync(timeout.Token);
            if (runCancel != null && conversation.Id > 0)
            {
                // 新会话此时才有编号，补登记会话键，之后可按会话编号取消本轮。
                chatRuns!.AttachConversation(owner, conversation.Id, runCancel);
            }
            if (stagedAttachments.Count > 0)
            {
                var claimed = await chatAttachments!.ClaimAsync(owner, attachmentIds!, sourceMessage.Id, timeout.Token);
                foreach (var claimedItem in claimed)
                {
                    var row = new AiMessageAttachment
                    {
                        AiMessageId = sourceMessage.Id,
                        FileName = claimedItem.FileName,
                        ContentType = claimedItem.ContentType,
                        Size = claimedItem.Size,
                        StoragePath = claimedItem.StoragePath,
                        ExtractedText = claimedItem.ExtractedText
                    };
                    database.AiMessageAttachments.Add(row);
                    messageAttachments.Add(row);
                }
                await database.SaveChangesAsync(timeout.Token);
            }

            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("prepare", "system", "completed", "用户消息已保存", "正在准备模型上下文"),
                timeout.Token);
            var model = new LlmModelSetting
            {
                Id = selectedModel,
                Name = selectedModel,
                ApiKey = ReadSecret(provider),
                Endpoint = NormalizeEndpoint(provider.Url).AbsoluteUri,
                MultiModal = multimodal
            };
            if (string.IsNullOrEmpty(model.ApiKey))
            {
                model.ApiKey = "not-required";
            }
            providers.Clear();
            providers.Add(new LlmProviderSetting { Provider = "openai", Models = [model] });
            var agent = new Agent
            {
                Id = "openorders-assistant",
                Name = "OpenOrders BotSharp 助手",
                Disabled = false,
                Instruction = instruction,
                LlmConfig = new AgentLlmConfig { Provider = "openai", Model = model.Name }
            };
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("tools", "tool", "running", "正在检查可用工具", "正在发现 MCP、邮件和后台任务能力"),
                timeout.Token);
            await LoadToolsAsync(owner, agent, tools, timeout.Token);
            if (email != null)
            {
                emailTools = AiEmailService.GetToolDefinitions();
                agent.Functions.AddRange(emailTools);
                agent.Instruction += "\n用户要求邮件投递时，先调用 list_email_configurations 读取本人已启用的邮件配置，"
                    + "再调用 send_email 发送完整内容；不要根据历史对话断言当前没有邮件工具。"
                    + "邮箱授权码仅由服务器保管，不索取、不输出。只按用户明确的邮件要求调用发送工具。"
                    + "工具返回 success=true 仅表示 SMTP 已接受，不能声称收件箱已经送达；失败或未确认时如实说明。"
                    + "创建邮件日报定时任务时，将生成正文、读取邮件配置和实际调用 send_email 的要求完整写入 ai 任务的 prompt。";
            }
            if (allowScheduling && scheduledTasks != null)
            {
                localTools = scheduledTasks.GetToolDefinitions();
                agent.Functions.AddRange(localTools);
                var now = DateTimeOffset.UtcNow;
                agent.Instruction += $"\n当前 UTC 时间：{now:O}；北京时间：{now.ToOffset(TimeSpan.FromHours(8)):O}。"
                    + "本轮已提供 create_scheduled_task、list_scheduled_tasks 和 cancel_scheduled_task，"
                    + "由网站内置 TickerQ 调度器持久化执行，与 MCP 工具是否启用无关。"
                    + "后台任务能力以本轮工具列表和实际调用结果为准，不要根据历史对话中没有调度器的说法拒绝调用。"
                    + "用户未说明时区时，定时任务使用 Asia/Shanghai；周期任务固定按北京时间执行，其他时区必须先换算。"
                    + "单次任务 runAt 必须带明确的时区偏移。用户要求后台执行时必须调用本地定时任务工具；"
                    + "每五分钟执行使用 cron=\"*/5 * * * *\"；需要届时分析行情时创建 ai 任务，并完整保留用户的数据来源和仅分析限制。"
                    + "用户要求把定时结果直接运行并回复微信时，创建任务时设置 delivery=\"weixin\"；来自微信的当前对话未填写 delivery 时服务端也会自动绑定该微信私聊。"
                    + "任务种类 ai 执行 AI 指令，mcp 执行已经启用的 MCP 工具。"
                    + "只在工具返回 success=true 后确认任务创建或取消，返回失败时说明原因。"
                    + "网站进程保持运行时才会执行；没有真实回执时不能承诺已创建，也不能编造任务编号。"
                    + "MCP 函数描述包含服务配置编号与真实工具名称，创建 mcp 任务时使用这些真实值。";
            }
            if (allowScheduling && skills != null)
            {
                skillTools = skills.GetToolDefinitions();
                agent.Functions.AddRange(skillTools);
                agent.Instruction += "\n本轮已提供 create_skill、list_skills、update_skill 和 delete_skill 管理当前用户自己的 Skill"
                    + "（在对话中作为系统提示词的可复用指令配置，与网站配置管理共用同一份数据）。"
                    + "用户要求新建、查看、修改或删除 Skill 时调用这些工具；创建前可先调用 list_skills 避免同名，"
                    + "新建 Skill 默认启用。只在工具返回 success=true 后确认操作成功，失败时说明原因。"
                    + "Skill 内容是用户确认的提示词全文，不要在回复中大段复述。";
            }
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("tools", "tool", "completed", "工具环境已就绪", $"共 {tools.Count + localTools.Count + emailTools.Count + skillTools.Count} 个可用工具"),
                timeout.Token);
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("history", "system", "running", "正在读取对话历史", "准备最近的上下文消息"),
                timeout.Token);
            var history = await database.AiMessages.AsNoTracking()
                .Where(item => item.AiConversationId == conversation.Id && item.Id != sourceMessage.Id
                    && (item.Role == "user" || item.Role == "assistant"))
                .OrderByDescending(item => item.Id).Take(40).ToListAsync(timeout.Token);
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("history", "system", "completed", "对话上下文已加载", $"已读取 {history.Count} 条历史消息"),
                timeout.Token);
            var dialogMessageIds = history.Select(item => item.Id).Append(sourceMessage.Id).ToList();
            var attachmentsByMessage = (await database.AiMessageAttachments.AsNoTracking()
                    .Where(item => dialogMessageIds.Contains(item.AiMessageId))
                    .ToListAsync(timeout.Token))
                .GroupBy(item => item.AiMessageId)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<AiMessageAttachment>)group.ToList());
            var dialogs = new List<RoleDialogModel>();
            foreach (var historyMessage in history.AsEnumerable().Reverse())
            {
                dialogs.Add(await BuildDialogAsync(
                    historyMessage,
                    attachmentsByMessage.GetValueOrDefault(historyMessage.Id),
                    multimodal,
                    timeout.Token));
            }
            dialogs.Add(await BuildDialogAsync(sourceMessage, messageAttachments, multimodal, timeout.Token));
            var reply = await completion.ReplyAsync(
                agent,
                dialogs,
                model,
                async (callId, name, arguments, token) => await CallToolAsync(
                    tools,
                    localTools,
                    emailTools,
                    skillTools,
                    owner,
                    conversation.Id,
                    providerId,
                    skillId,
                    sourceMessage.Id.ToString(CultureInfo.InvariantCulture),
                    callId,
                    name,
                    arguments,
                    onProgress,
                    token),
                timeout.Token,
                onDelta,
                onProgress);
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("save", "save", "running", "正在保存回复", "将完整回答写入当前会话"),
                timeout.Token);
            conversation.Messages.Add(new AiMessage { Role = "assistant", Content = reply });
            await database.SaveChangesAsync(CancellationToken.None);
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress("save", "save", "completed", "回复已保存", "可以继续提问或切换历史会话"),
                timeout.Token);
            return new(200, conversation.Id, reply, null);
        }
        catch (OperationCanceledException exception)
        {
            if (runCancel?.IsCancellationRequested == true)
            {
                logger.LogError(exception, "BotSharp 对话被用户取消，配置编号={ProviderId}", providerId);
                return await SaveCancelledAsync(conversation, message, sourceMessage);
            }
            logger.LogError(exception, "BotSharp 对话超时或取消，配置编号={ProviderId}", providerId);
            return await SaveErrorAsync(conversation, message, sourceMessage, "请求超时或已取消，请重试。", 504);
        }
        catch (CryptographicException exception)
        {
            logger.LogError(exception, "BotSharp 凭证解密失败，配置编号={ProviderId}", providerId);
            return await SaveErrorAsync(conversation, message, sourceMessage, "保存的凭证无法解密，请在配置管理中重新输入并保存。", 502);
        }
        catch (ClientResultException exception)
        {
            logger.LogError(exception, "BotSharp 模型请求失败，配置编号={ProviderId}，HTTP 状态码={Status}", providerId, exception.Status);
            return await SaveErrorAsync(conversation, message, sourceMessage, $"模型服务返回 HTTP {exception.Status}，请检查模型地址、名称和凭证。", 502);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException or ArgumentException)
        {
            logger.LogError(exception, "BotSharp 对话失败，配置编号={ProviderId}", providerId);
            return await SaveErrorAsync(conversation, message, sourceMessage, "BotSharp 对话失败，请检查模型和 MCP 配置后重试。", 502);
        }
        finally
        {
            foreach (var function in tools.Values)
            {
                function.Definition.Parameters?.Properties?.Dispose();
            }
            foreach (var function in localTools)
            {
                function.Parameters?.Properties?.Dispose();
            }
            foreach (var function in emailTools)
            {
                function.Parameters?.Properties?.Dispose();
            }
            providers.Clear();
            if (runCancel != null)
            {
                chatRuns!.EndRun(owner, conversation.Id, runId, runCancel);
                runCancel.Dispose();
            }
        }
    }

    /// <summary>将原有根地址、版本地址和完整对话地址统一为官方客户端需要的基础地址。</summary>
    /// <param name="url">现有模型服务配置地址。</param>
    /// <returns>以斜线结尾的 HTTP 或 HTTPS 基础地址。</returns>
    /// <exception cref="ArgumentException">地址包含凭证、查询、片段或不支持的协议时抛出。</exception>
    public static Uri NormalizeEndpoint(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != "http" && uri.Scheme != "https")
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException("模型地址必须是无凭证和查询参数的 HTTP/HTTPS 地址。", nameof(url));
        }
        var endpoint = uri.AbsoluteUri.TrimEnd('/');
        if (endpoint.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            endpoint = endpoint[..^"/chat/completions".Length];
        }
        else if (endpoint.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
        {
            endpoint = endpoint[..^"/models".Length];
        }
        else if (!endpoint.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            endpoint += "/v1";
        }
        return new Uri(endpoint + "/");
    }

    /// <summary>把一条已保存消息转换为模型对话，文本附件正文并入正文，图片附件按多模态文件附加。</summary>
    /// <param name="message">已保存的用户或助手消息。</param>
    /// <param name="attachments">这条消息的附件元数据；没有附件时为空。</param>
    /// <param name="includeFiles">当前所选模型是否开启多模态；未开启时图片附件不进入请求。</param>
    /// <param name="cancellationToken">读取图片内容的取消标记。</param>
    /// <returns>可交给 BotSharp 完成提供器的对话条目。</returns>
    private async Task<RoleDialogModel> BuildDialogAsync(
        AiMessage message,
        IReadOnlyList<AiMessageAttachment>? attachments,
        bool includeFiles,
        CancellationToken cancellationToken)
    {
        string content = message.Content;
        if (attachments is { Count: > 0 })
        {
            var builder = new StringBuilder(content);
            foreach (var attachment in attachments)
            {
                if (!string.IsNullOrWhiteSpace(attachment.ExtractedText))
                {
                    builder.Append($"\n\n【附件 {attachment.FileName} 的内容】\n{attachment.ExtractedText}");
                }
                else if (attachment.ContentType == "application/pdf")
                {
                    builder.Append($"\n\n【附件：{attachment.FileName}（PDF 文档，未提取正文）】");
                }
            }
            content = builder.ToString();
        }

        var dialog = new RoleDialogModel(message.Role, content);
        if (includeFiles && chatAttachments != null && message.Role == "user" && attachments is { Count: > 0 })
        {
            var files = new List<BotSharpFile>();
            foreach (var attachment in attachments.Where(item =>
                item.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)))
            {
                string? data = await chatAttachments.BuildImageDataAsync(attachment.StoragePath, cancellationToken);
                if (data != null)
                {
                    files.Add(new BotSharpFile { FileData = data });
                }
            }
            if (files.Count > 0)
            {
                dialog.Files = files;
            }
        }

        return dialog;
    }

    /// <summary>发现当前用户启用的 MCP 工具，并生成不冲突的 BotSharp 函数别名。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="agent">待附加工具定义的代理。</param>
    /// <param name="tools">别名到真实 MCP 工具及所属服务的映射。</param>
    /// <param name="cancellationToken">本轮取消标记。</param>
    /// <returns>工具发现任务。</returns>
    private async Task LoadToolsAsync(string owner, Agent agent, Dictionary<string, BotSharpMcpTool> tools, CancellationToken cancellationToken)
    {
        var configurations = await database.AiConfigurations.AsNoTracking()
            .Where(item => item.UserName == owner && item.Kind == "mcp" && item.Enabled)
            .OrderBy(item => item.Id).ToListAsync(cancellationToken);
        foreach (var configuration in configurations)
        {
            try
            {
                var secret = ReadSecret(configuration);
                var discovered = await mcp.DiscoverAsync(configuration, secret, cancellationToken);
                foreach (var tool in discovered.Tools)
                {
                    var name = tool["name"]?.GetValue<string>();
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }
                    var alias = $"mcp_{configuration.Id}_{tools.Count}";
                    var parameters = JsonSerializer.Deserialize<FunctionParametersDef>(
                        tool["inputSchema"]?.ToJsonString() ?? "{\"type\":\"object\",\"properties\":{}}")
                        ?? new FunctionParametersDef();
                    parameters.Properties ??= JsonDocument.Parse("{}");
                    var definition = new FunctionDef
                    {
                        Name = alias,
                        Description = $"{configuration.Name}（服务配置编号 {configuration.Id}） / {name}（真实工具名称）: {tool["description"]?.GetValue<string>()}",
                        Parameters = parameters
                    };
                    tools.Add(alias, new BotSharpMcpTool(configuration, secret, name, definition));
                    agent.Functions.Add(definition);
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException or CryptographicException or ArgumentException)
            {
                logger.LogError(
                    exception,
                    "BotSharp 跳过不可用的 MCP 配置，配置编号={ConfigurationId}",
                    configuration.Id);
            }
        }
    }

    /// <summary>报告流式执行步骤；非流式调用没有回调时直接完成。</summary>
    /// <param name="onProgress">可选的步骤状态回调。</param>
    /// <param name="progress">待报告的安全步骤信息。</param>
    /// <param name="cancellationToken">状态写回取消标记。</param>
    /// <returns>状态写回任务。</returns>
    private static ValueTask ReportProgressAsync(
        Func<BotSharpChatProgress, CancellationToken, ValueTask>? onProgress,
        BotSharpChatProgress progress,
        CancellationToken cancellationToken)
    {
        return onProgress == null ? ValueTask.CompletedTask : onProgress(progress, cancellationToken);
    }

    /// <summary>只执行本轮已经发现并授权的工具，并实时报告不含参数的调用状态。</summary>
    /// <param name="tools">当前用户本轮可用的工具映射。</param>
    /// <param name="localTools">仅普通用户对话允许使用的本地任务工具，后台执行时为空。</param>
    /// <param name="emailTools">本轮允许使用的邮件工具，后台执行仍可投递用户要求的日报。</param>
    /// <param name="owner">已经认证的当前用户。</param>
    /// <param name="conversationId">已经持久化的原始会话编号。</param>
    /// <param name="providerId">已经校验的模型配置编号。</param>
    /// <param name="skillId">已经校验的可选指令配置编号。</param>
    /// <param name="requestKey">已持久化的本轮用户消息编号，用于任务创建及邮件发送去重。</param>
    /// <param name="callId">模型返回的稳定工具调用标识。</param>
    /// <param name="name">模型返回的函数别名。</param>
    /// <param name="arguments">模型返回的 JSON 参数，不写入流式状态。</param>
    /// <param name="onProgress">可选的执行步骤状态回调。</param>
    /// <param name="cancellationToken">本轮取消标记。</param>
    /// <returns>邮件提交回执、本地任务管理、Skill 管理或实际 MCP 工具返回的 JSON 文本。</returns>
    private async Task<string> CallToolAsync(
        Dictionary<string, BotSharpMcpTool> tools,
        IReadOnlyList<FunctionDef> localTools,
        IReadOnlyList<FunctionDef> emailTools,
        IReadOnlyList<FunctionDef> skillTools,
        string owner,
        int conversationId,
        int providerId,
        int? skillId,
        string requestKey,
        string callId,
        string name,
        string arguments,
        Func<BotSharpChatProgress, CancellationToken, ValueTask>? onProgress,
        CancellationToken cancellationToken)
    {
        string displayName = DescribeTool(name, tools);
        string progressId = string.IsNullOrWhiteSpace(callId) ? $"tool-{Guid.NewGuid():N}" : $"tool-{callId}";
        await ReportProgressAsync(
            onProgress,
            new BotSharpChatProgress(progressId, "tool", "running", $"正在调用 {displayName}", "工具执行中，请稍候"),
            cancellationToken);
        string result;
        if (email != null && emailTools.Any(tool => tool.Name == name))
        {
            result = await email.ExecuteToolAsync(owner, conversationId, requestKey, name, arguments, cancellationToken);
        }
        else if (scheduledTasks != null && localTools.Any(tool => tool.Name == name))
        {
            result = await scheduledTasks.ExecuteToolAsync(
                owner,
                conversationId,
                providerId,
                skillId,
                name,
                arguments,
                requestKey,
                cancellationToken);
        }
        else if (skills != null && skillTools.Any(tool => tool.Name == name))
        {
            result = await skills.ExecuteToolAsync(
                owner,
                conversationId,
                name,
                arguments,
                cancellationToken);
        }
        else
        {
            if (!tools.TryGetValue(name, out BotSharpMcpTool? tool))
            {
                throw new InvalidOperationException("模型请求了本轮不可用的工具。");
            }
            using var json = JsonDocument.Parse(string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);
            var mcpResult = await mcp.CallToolAsync(tool.Configuration, tool.Secret, tool.Name, json.RootElement, cancellationToken);
            result = mcpResult.ToString();
        }
        await ReportProgressAsync(
            onProgress,
            new BotSharpChatProgress(progressId, "tool", "completed", $"{displayName} 已完成", "工具结果已返回模型"),
            cancellationToken);
        return result;
    }

    /// <summary>把内部工具别名转换为不包含凭证的展示名称。</summary>
    /// <param name="name">模型返回的函数别名。</param>
    /// <param name="tools">当前用户本轮可用的 MCP 工具映射。</param>
    /// <returns>适合在聊天界面展示的工具名称。</returns>
    private static string DescribeTool(string name, IReadOnlyDictionary<string, BotSharpMcpTool> tools)
    {
        if (tools.TryGetValue(name, out BotSharpMcpTool? tool))
        {
            return $"{tool.Configuration.Name} / {tool.Name}";
        }
        return name switch
        {
            "send_email" => "发送邮件",
            "list_email_configurations" => "读取邮件配置",
            "create_scheduled_task" => "创建定时任务",
            "list_scheduled_tasks" => "读取定时任务",
            "cancel_scheduled_task" => "取消定时任务",
            _ => name
        };
    }
    /// <summary>兼容原有数据保护密文和历史明文凭证，不将明文写入日志。</summary>
    /// <param name="configuration">当前用户的模型或 MCP 配置。</param>
    /// <returns>可用于本次请求的凭证。</returns>
    private string ReadSecret(AiConfiguration configuration)
    {
        var secret = configuration.Secret;
        if (secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            return protection.CreateProtector("OpenOrders.AiSecrets.v1").Unprotect(secret);
        }
        return secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? secret[7..].Trim() : secret.Trim();
    }

    /// <summary>保存失败轮次，确保前端可以继续打开包含错误信息的会话。</summary>
    /// <param name="conversation">当前用户已校验的会话。</param>
    /// <param name="message">用户输入。</param>
    /// <param name="sourceMessage">本轮已经添加的来源消息，避免前置持久化后重复保存用户输入。</param>
    /// <param name="error">不含凭证和原始响应正文的错误说明。</param>
    /// <param name="status">返回给前端的 HTTP 状态码。</param>
    /// <returns>失败结果及已保存的会话编号。</returns>
    private async Task<BotSharpChatResult> SaveErrorAsync(
        AiConversation conversation,
        string message,
        AiMessage? sourceMessage,
        string error,
        int status)
    {
        if (conversation.Id == 0)
        {
            database.AiConversations.Add(conversation);
        }
        if (sourceMessage == null)
        {
            conversation.Messages.Add(new AiMessage { Role = "user", Content = message });
        }
        conversation.Messages.Add(new AiMessage { Role = "error", Content = error });
        await database.SaveChangesAsync(CancellationToken.None);
        return new(status, conversation.Id, null, error);
    }

    /// <summary>保存被用户主动取消的轮次，只留一条助手侧取消记录，不写错误消息也不保留未完成的回复。</summary>
    /// <param name="conversation">当前用户已校验的会话。</param>
    /// <param name="message">用户输入。</param>
    /// <param name="sourceMessage">本轮已经添加的来源消息，避免前置持久化后重复保存用户输入。</param>
    /// <returns>带取消标志的对话结果，状态码为成功以便前端按取消而非失败收尾。</returns>
    private async Task<BotSharpChatResult> SaveCancelledAsync(
        AiConversation conversation,
        string message,
        AiMessage? sourceMessage)
    {
        if (conversation.Id == 0)
        {
            database.AiConversations.Add(conversation);
        }
        if (sourceMessage == null)
        {
            conversation.Messages.Add(new AiMessage { Role = "user", Content = message });
        }
        conversation.Messages.Add(new AiMessage { Role = "assistant", Content = "已取消生成。" });
        await database.SaveChangesAsync(CancellationToken.None);
        return new(200, conversation.Id, null, null, Cancelled: true);
    }

    /// <summary>保存单轮工具映射，不跨请求共享敏感凭证。</summary>
    /// <param name="Configuration">所属 MCP 配置。</param>
    /// <param name="Secret">仅本轮使用的凭证。</param>
    /// <param name="Name">实际 MCP 工具名称。</param>
    /// <param name="Definition">提供给 BotSharp 的函数定义。</param>
    private sealed record BotSharpMcpTool(AiConfiguration Configuration, string Secret, string Name, FunctionDef Definition);
}

/// <summary>描述一轮对话的 HTTP 结果与原有前端兼容的数据。</summary>
/// <param name="StatusCode">HTTP 状态码。</param>
/// <param name="ConversationId">已保存的会话编号，未创建时为零。</param>
/// <param name="Reply">成功时的回复。</param>
/// <param name="Error">失败时的错误说明。</param>
/// <param name="Cancelled">本轮是否被用户主动取消；取消时回复与错误均为空，会话中只留取消记录。</param>
public sealed record BotSharpChatResult(int StatusCode, int ConversationId, string? Reply, string? Error, bool Cancelled = false);

using System.ClientModel;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供当前用户的 AI 配置、会话、邮件、MCP 测试和 BotSharp 对话接口。</summary>
/// <param name="db">AI 配置、会话和后台任务共用的数据库。</param>
/// <param name="clients">模型和 MCP 测试使用的 HTTP 客户端工厂。</param>
/// <param name="protection">AI 凭证加解密服务。</param>
/// <param name="logger">AI 配置和 MCP 诊断日志。</param>
/// <param name="mcpClient">可选的 MCP 发现与调用服务。</param>
/// <param name="botSharpChat">可选的 BotSharp 对话服务。</param>
/// <param name="scheduledTasks">可选的会话后台任务取消服务。</param>
/// <param name="emailService">可选的 SMTP 配置保存与测试发送服务。</param>
/// <param name="chatAttachments">可选的对话附件存储服务。</param>
/// <param name="multimodalProbe">可选的多模态自动检测探针服务。</param>
/// <param name="chatRuns">可选的在途对话取消登记，供取消接口触发本人正在生成的轮次。</param>
[ApiController]
[Authorize]
[Route("api/ai-assistant")]
public sealed class AiAssistantController(
    OpenOrdersDbContext db,
    IHttpClientFactory clients,
    IDataProtectionProvider protection,
    ILogger<AiAssistantController> logger,
    McpClientService? mcpClient = null,
    BotSharpChatService? botSharpChat = null,
    AiScheduledTaskService? scheduledTasks = null,
    AiEmailService? emailService = null,
    AiChatAttachmentService? chatAttachments = null,
    AiModelMultimodalProbeService? multimodalProbe = null,
    AiChatRunRegistry? chatRuns = null) : ControllerBase
{
    /// <summary>获取当前认证用户名，禁止由请求正文覆盖。</summary>
    private string Owner => User.Identity!.Name!;

    /// <summary>获取当前用户的 AI 凭证保护器。</summary>
    private IDataProtector Protector => protection.CreateProtector("OpenOrders.AiSecrets.v1");

    /// <summary>读取本人 AI 配置和非敏感会话摘要。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>配置、会话和安全密钥状态。</returns>
    [HttpGet("state")]
    public async Task<IActionResult> GetState(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var configurations = await db.AiConfigurations
            .AsNoTracking()
            .Include(item => item.ProviderModels)
            .Where(item => item.UserName == Owner)
            .ToListAsync(cancellationToken);
        return Ok(new
        {
            configurations = configurations.Select(item => new
            {
                item.Id,
                item.Kind,
                item.Type,
                item.Name,
                item.Url,
                item.Model,
                models = item.ProviderModels.Count > 0
                    ? item.ProviderModels.Select(model => model.Name).OrderBy(name => name).ToArray()
                    : string.IsNullOrWhiteSpace(item.Model) ? [] : new[] { item.Model },
                multimodalModels = item.ProviderModels
                    .Where(model => model.Multimodal)
                    .Select(model => model.Name)
                    .OrderBy(name => name)
                    .ToArray(),
                modelMultimodal = item.ProviderModels
                    .Select(model => new
                    {
                        name = model.Name,
                        multimodal = model.Multimodal,
                        checkedUtc = model.MultimodalCheckedUtc
                    })
                    .OrderBy(entry => entry.name)
                    .ToArray(),
                item.Content,
                item.Enabled,
                hasSecret = item.Secret != "",
                secret = item.Kind == "email" ? "" : ReadSecret(item)
            }).ToList(),
            conversations = await db.AiConversations
                .AsNoTracking()
                .Where(item => item.UserName == Owner)
                .OrderByDescending(item => item.Id)
                .Select(item => new { item.Id, item.Title })
                .ToListAsync(cancellationToken)
        });
    }

    /// <summary>读取当前用户指定会话的消息。</summary>
    /// <param name="id">会话标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>消息列表；会话不存在或不属于当前用户时返回未找到。</returns>
    [HttpGet("messages/{id:int}")]
    public async Task<IActionResult> GetMessages(int id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        bool exists = await db.AiConversations
            .AsNoTracking()
            .AnyAsync(item => item.Id == id && item.UserName == Owner, cancellationToken);
        if (!exists)
        {
            return NotFound();
        }

        var messages = await db.AiMessages
            .AsNoTracking()
            .Where(item => item.AiConversationId == id)
            .OrderBy(item => item.Id)
            .Select(item => new { item.Id, item.Role, item.Content })
            .ToListAsync(cancellationToken);
        var messageIds = messages.Select(item => item.Id).ToList();
        var attachments = await db.AiMessageAttachments
            .AsNoTracking()
            .Where(item => messageIds.Contains(item.AiMessageId))
            .OrderBy(item => item.Id)
            .Select(item => new
            {
                item.Id,
                item.AiMessageId,
                item.FileName,
                item.ContentType,
                item.Size,
                IsImage = item.ContentType.StartsWith("image/")
            })
            .ToListAsync(cancellationToken);
        return Ok(messages.Select(item => new
        {
            item.Role,
            item.Content,
            attachments = attachments
                .Where(attachment => attachment.AiMessageId == item.Id)
                .Select(attachment => new
                {
                    attachment.Id,
                    attachment.FileName,
                    attachment.ContentType,
                    attachment.Size,
                    attachment.IsImage
                })
                .ToList()
        }).ToList());
    }

    /// <summary>暂存一个对话附件，内容类型只按文件内容识别，等待随下一条消息认领。</summary>
    /// <param name="input">multipart/form-data 中名为 file 的附件。</param>
    /// <param name="cancellationToken">取消读取及写入的标记。</param>
    /// <returns>暂存标识和元数据；类型不受支持返回 400，过大返回 413。</returns>
    [HttpPost("attachments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AiChatAttachmentService.MaximumFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = AiChatAttachmentService.MaximumFileBytes + 64 * 1024)]
    public async Task<IActionResult> StageAttachment(
        [FromForm] ChatAttachmentUploadRequest input,
        CancellationToken cancellationToken)
    {
        AiChatAttachmentService service = chatAttachments
            ?? HttpContext.RequestServices.GetRequiredService<AiChatAttachmentService>();
        IFormFile? file = input.File;
        if (file == null || file.Length == 0)
        {
            return Error("请选择要添加的附件。");
        }

        if (file.Length > AiChatAttachmentService.MaximumFileBytes)
        {
            return Error($"附件不能超过 {AiChatAttachmentService.MaximumFileBytes / 1024 / 1024} MB。", StatusCodes.Status413PayloadTooLarge);
        }

        try
        {
            await using Stream stream = file.OpenReadStream();
            AiStagedAttachment staged = await service.StageAsync(Owner, file.FileName, stream, cancellationToken);
            return Ok(new
            {
                id = staged.Id,
                fileName = staged.FileName,
                contentType = staged.ContentType,
                size = staged.Size,
                isImage = staged.IsImage
            });
        }
        catch (AiAttachmentSizeException exception)
        {
            logger.LogError(exception, "AI 对话附件超过大小上限，文件名={FileName}", file.FileName);
            return Error(exception.Message, StatusCodes.Status413PayloadTooLarge);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "AI 对话附件校验失败，文件名={FileName}", file.FileName);
            return Error(exception.Message);
        }
    }

    /// <summary>读取当前用户自己会话中的一个附件内容，供历史消息展示图片和下载文件。</summary>
    /// <param name="id">附件记录编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>附件内容流；不存在或不属于当前用户时返回未找到。</returns>
    [HttpGet("attachments/{id:int}")]
    public async Task<IActionResult> DownloadAttachment(int id, CancellationToken cancellationToken)
    {
        AiChatAttachmentService service = chatAttachments
            ?? HttpContext.RequestServices.GetRequiredService<AiChatAttachmentService>();
        var attachment = await db.AiMessageAttachments
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (attachment == null)
        {
            return NotFound();
        }

        int? conversationId = await db.AiMessages
            .AsNoTracking()
            .Where(item => item.Id == attachment.AiMessageId)
            .Select(item => (int?)item.AiConversationId)
            .SingleOrDefaultAsync(cancellationToken);
        bool owned = conversationId.HasValue && await db.AiConversations
            .AsNoTracking()
            .AnyAsync(item => item.Id == conversationId.Value && item.UserName == Owner, cancellationToken);
        if (!owned)
        {
            return NotFound();
        }

        FileStream? stream = service.OpenRead(attachment.StoragePath);
        if (stream == null)
        {
            return NotFound();
        }

        Response.Headers.ContentDisposition = $"inline; filename*=UTF-8''{Uri.EscapeDataString(attachment.FileName)}";
        return File(stream, attachment.ContentType);
    }

    /// <summary>保存当前用户的模型、MCP 或 Skill 配置。</summary>
    /// <param name="input">配置输入。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存后的配置编号或安全参数错误。</returns>
    [HttpPost("config")]
    public async Task<IActionResult> SaveConfiguration(
        [FromBody] ConfigurationInput input,
        CancellationToken cancellationToken)
    {
        if (!new[] { "provider", "mcp", "skill" }.Contains(input.Kind)
            || string.IsNullOrWhiteSpace(input.Name)
            || input.Name.Length > 100)
        {
            return Error("请填写名称（最多 100 字）。");
        }

        string mcpType = string.IsNullOrWhiteSpace(input.Type)
            ? "http"
            : input.Type.Trim().ToLowerInvariant();
        if (input.Kind == "mcp" && !new[] { "http", "sse", "stdio" }.Contains(mcpType))
        {
            return Error("MCP 类型只能是 http、sse 或 stdio。");
        }

        if (input.Kind != "skill"
            && mcpType != "stdio"
            && (!Uri.TryCreate(input.Url, UriKind.Absolute, out Uri? uri)
                || (uri.Scheme != "http" && uri.Scheme != "https")
                || !string.IsNullOrEmpty(uri.UserInfo)
                || !string.IsNullOrEmpty(uri.Fragment)))
        {
            return Error("请输入有效的 HTTP/HTTPS 地址，不能包含用户名、密码或片段。");
        }

        string[] selectedModels = [];
        if (input.Kind == "provider")
        {
            IEnumerable<string> requestedModels = input.Models
                ?? (string.IsNullOrWhiteSpace(input.Model) ? [] : [input.Model]);
            selectedModels = requestedModels
                .Where(model => !string.IsNullOrWhiteSpace(model))
                .Select(model => model.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (selectedModels.Length == 0 || selectedModels.Any(model => model.Length > 200))
            {
                return Error("请至少选择一个模型，单个模型名称最多 200 字。");
            }
        }

        if ((input.Content?.Length ?? 0) > 32000 || (input.ApiKey?.Length ?? 0) > 4000)
        {
            return Error("配置内容过长。");
        }

        if (input.Kind == "provider")
        {
            string providerUrl = input.Url?.Trim() ?? "";
            bool duplicateUrl = await db.AiConfigurations.AnyAsync(
                item => item.UserName == Owner
                    && item.Kind == "provider"
                    && item.Id != input.Id
                    && item.Url == providerUrl,
                cancellationToken);
            if (duplicateUrl)
            {
                return Error("该大模型请求地址已存在，请直接编辑对应地址项目。");
            }
        }

        AiConfiguration? item = input.Id == 0
            ? new AiConfiguration { UserName = Owner }
            : await db.AiConfigurations
                .Include(existing => existing.ProviderModels)
                .SingleOrDefaultAsync(
                    existing => existing.Id == input.Id && existing.UserName == Owner,
                    cancellationToken);
        if (item == null || (input.Id != 0 && item.Kind != input.Kind))
        {
            return NotFound();
        }

        string? previousDefaultModel = item.Model;
        item.Kind = input.Kind;
        item.Type = input.Kind == "mcp" ? mcpType : "http";
        item.Name = input.Name.Trim();
        item.Url = input.Url?.Trim() ?? "";
        item.Content = input.Content ?? "";
        item.Enabled = input.Enabled;
        if (input.Kind == "provider")
        {
            string requestedDefault = input.DefaultModel?.Trim() ?? "";
            item.Model = selectedModels.FirstOrDefault(model =>
                    string.Equals(model, requestedDefault, StringComparison.OrdinalIgnoreCase))
                ?? selectedModels.FirstOrDefault(model =>
                    string.Equals(model, previousDefaultModel, StringComparison.OrdinalIgnoreCase))
                ?? selectedModels[0];

            // 保存前先记录已有模型的多模态开关，保存时被人工切换的模型要写入确认时间。
            var previousMultimodal = item.ProviderModels
                .ToDictionary(model => model.Name, model => model.Multimodal, StringComparer.OrdinalIgnoreCase);
            var desiredModels = selectedModels.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var existingModels = item.ProviderModels
                .GroupBy(model => model.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
            foreach (AiProviderModel existing in item.ProviderModels
                .Where(model => !desiredModels.Contains(model.Name))
                .ToList())
            {
                db.Remove(existing);
            }
            var multimodalModels = (input.MultimodalModels ?? [])
                .Where(model => !string.IsNullOrWhiteSpace(model))
                .Select(model => model.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string model in selectedModels)
            {
                if (!existingModels.ContainsKey(model))
                {
                    item.ProviderModels.Add(new AiProviderModel
                    {
                        Name = model,
                        Multimodal = multimodalModels.Contains(model)
                    });
                }
            }
            foreach (AiProviderModel existing in item.ProviderModels)
            {
                bool updated = multimodalModels.Contains(existing.Name);
                if (previousMultimodal.TryGetValue(existing.Name, out bool previous) && previous != updated)
                {
                    // 人工切换开关视为已确认，记录时间后对话页不再自动检测该模型。
                    existing.MultimodalCheckedUtc = DateTime.UtcNow;
                }

                existing.Multimodal = updated;
            }
        }
        else
        {
            item.Model = input.Model?.Trim() ?? "";
        }
        if (input.ClearSecret)
        {
            item.Secret = "";
        }

        if (!string.IsNullOrWhiteSpace(input.ApiKey))
        {
            item.Secret = Protector.Protect(input.ApiKey.Trim());
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (input.Kind == "provider" && input.Enabled)
        {
            // 唯一过滤索引会立即校验，因此必须先单独停用其他项目，再保存当前启用项目。
            await db.AiConfigurations
                .Where(existing => existing.UserName == Owner
                    && existing.Kind == "provider"
                    && existing.Id != item.Id
                    && existing.Enabled)
                .ExecuteUpdateAsync(update => update.SetProperty(existing => existing.Enabled, false),
                    cancellationToken);
        }
        if (input.Id == 0)
        {
            db.Add(item);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(new { item.Id });
    }

    /// <summary>测试当前表单的模型配置，允许保存前测试，不创建会话或修改配置。</summary>
    /// <param name="input">当前 URL、模型、新密钥及可选的本人已保存配置编号。</param>
    /// <param name="cancellationToken">请求取消标记，与三十秒测试时限共同生效。</param>
    /// <returns>连接成功及耗时，或不包含凭证和上游正文的错误。</returns>
    [HttpPost("provider/test")]
    public async Task<IActionResult> TestProvider(
        [FromBody] ProviderTestInput input,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (input.Id < 0
            || string.IsNullOrWhiteSpace(input.Model)
            || input.Model.Length > 200
            || string.IsNullOrWhiteSpace(input.Url)
            || input.Url.Length > 2048
            || (input.ApiKey?.Length ?? 0) > 4000)
        {
            return Error("请填写有效的模型地址和名称，模型名称最多 200 字、密钥最多 4000 字。");
        }

        Uri endpoint;
        try
        {
            endpoint = BotSharpChatService.NormalizeEndpoint(input.Url.Trim());
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "模型地址无效，配置编号={ProviderId}", input.Id);
            return Error("模型地址必须是无用户名、密码、查询参数或片段的 HTTP/HTTPS 地址。");
        }

        AiConfiguration? saved = null;
        if (input.Id != 0)
        {
            saved = await db.AiConfigurations.AsNoTracking().SingleOrDefaultAsync(
                item => item.Id == input.Id && item.UserName == Owner && item.Kind == "provider",
                cancellationToken);
            if (saved == null)
            {
                return NotFound();
            }
        }

        string apiKey = input.ApiKey?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(apiKey) && !input.ClearSecret && saved != null
            && !TryReadSecret(saved, out apiKey))
        {
            return Error("保存的凭证无法解密，请重新输入密钥后测试。");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var elapsed = Stopwatch.StartNew();
        try
        {
            var service = new AiProviderTestService(clients);
            await service.TestAsync(endpoint, input.Model.Trim(), apiKey, timeout.Token);
            return Ok(new
            {
                success = true,
                message = "连接成功，模型已正常响应。",
                elapsedMilliseconds = elapsed.ElapsedMilliseconds
            });
        }
        catch (OperationCanceledException exception)
        {
            logger.LogError(exception, "模型连接测试超时或取消，配置编号={ProviderId}", input.Id);
            return Error("模型测试超时或已取消，请检查服务状态后重试。", StatusCodes.Status504GatewayTimeout);
        }
        catch (ClientResultException exception)
        {
            logger.LogError(exception, "模型连接测试失败，配置编号={ProviderId}，HTTP 状态码={Status}", input.Id, exception.Status);
            string hint = exception.Status switch
            {
                401 or 403 => "请检查密钥和模型访问权限。",
                404 => "请检查服务 URL 和模型名称。",
                429 => "请求受限或余额不足，请检查服务额度后重试。",
                _ => "请检查服务地址、模型名称和服务状态。"
            };
            return Error($"模型服务返回 HTTP {exception.Status}，{hint}", StatusCodes.Status502BadGateway);
        }
        catch (Exception exception) when (exception is HttpRequestException
            or JsonException
            or InvalidOperationException
            or ArgumentException)
        {
            logger.LogError(exception, "模型连接测试失败，配置编号={ProviderId}", input.Id);
            return Error("模型连接失败或未返回有效文本，请检查服务地址、模型名称和响应格式。", StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>按表单中的服务地址和密钥读取兼容 OpenAI 的可用模型列表，不保存配置。</summary>
    /// <param name="input">服务地址、可选的已保存配置编号和表单密钥。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>去重排序后的模型编号或安全错误说明。</returns>
    [HttpPost("provider/models")]
    public async Task<IActionResult> ListProviderModels(
        [FromBody] ProviderModelsInput input,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (input.Id < 0
            || string.IsNullOrWhiteSpace(input.Url)
            || input.Url.Length > 2048
            || (input.ApiKey?.Length ?? 0) > 4000)
        {
            return Error("请填写有效的模型地址，密钥最多 4000 字。");
        }

        Uri endpoint;
        try
        {
            endpoint = BotSharpChatService.NormalizeEndpoint(input.Url.Trim());
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "模型地址无效，配置编号={ProviderId}", input.Id);
            return Error("模型地址必须是无用户名、密码、查询参数或片段的 HTTP/HTTPS 地址。");
        }

        AiConfiguration? saved = null;
        if (input.Id != 0)
        {
            saved = await db.AiConfigurations.AsNoTracking().SingleOrDefaultAsync(
                item => item.Id == input.Id && item.UserName == Owner && item.Kind == "provider",
                cancellationToken);
            if (saved == null)
            {
                return NotFound();
            }
        }

        string apiKey = input.ApiKey?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(apiKey) && !input.ClearSecret && saved != null
            && !TryReadSecret(saved, out apiKey))
        {
            return Error("保存的凭证无法解密，请重新输入密钥后加载模型。");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var service = new AiProviderTestService(clients);
            IReadOnlyList<string> models = await service.ListModelsAsync(endpoint, apiKey, timeout.Token);
            return Ok(new { success = true, models });
        }
        catch (OperationCanceledException exception)
        {
            logger.LogError(exception, "模型列表读取超时或取消，配置编号={ProviderId}", input.Id);
            return Error("读取模型列表超时或已取消，请检查服务状态后重试。", StatusCodes.Status504GatewayTimeout);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "模型列表读取失败，配置编号={ProviderId}，HTTP 状态码={Status}",
                input.Id, exception.StatusCode);
            string hint = exception.StatusCode switch
            {
                System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden => "请检查密钥和模型列表访问权限。",
                System.Net.HttpStatusCode.NotFound => "服务地址不支持 /models 接口，请检查 URL。",
                System.Net.HttpStatusCode.TooManyRequests => "请求受限，请稍后重试。",
                _ => "请检查服务地址、密钥和服务状态。"
            };
            return Error($"模型列表接口返回 HTTP {(int?)exception.StatusCode ?? 0}，{hint}",
                StatusCodes.Status502BadGateway);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException)
        {
            logger.LogError(exception, "模型列表响应无效，配置编号={ProviderId}", input.Id);
            return Error("模型列表接口未返回有效模型，请检查服务兼容性和响应格式。", StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>用一张小测试图检测当前用户某个已保存模型是否支持多模态，并持久化判定结果和检测时间。</summary>
    /// <param name="input">本人已保存的大模型配置编号和要检测的模型名称。</param>
    /// <param name="cancellationToken">请求取消标记，与三十秒检测时限共同生效。</param>
    /// <returns>支持或不支持的判定及检测时间；无法判定返回 400 和原因，且不修改已保存的开关。</returns>
    [HttpPost("provider/probe-multimodal")]
    public async Task<IActionResult> ProbeMultimodal(
        [FromBody] MultimodalProbeInput input,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (input.ProviderId <= 0 || string.IsNullOrWhiteSpace(input.Model) || input.Model.Length > 200)
        {
            return Error("请选择要检测的已保存模型，模型名称最多 200 字。");
        }

        AiConfiguration? configuration = await db.AiConfigurations
            .Include(item => item.ProviderModels)
            .SingleOrDefaultAsync(
                item => item.Id == input.ProviderId && item.UserName == Owner && item.Kind == "provider",
                cancellationToken);
        if (configuration == null)
        {
            return NotFound();
        }

        string modelName = input.Model.Trim();
        bool modelKnown = configuration.ProviderModels.Count == 0
            ? string.Equals(configuration.Model, modelName, StringComparison.OrdinalIgnoreCase)
            : configuration.ProviderModels.Any(item =>
                string.Equals(item.Name, modelName, StringComparison.OrdinalIgnoreCase));
        if (!modelKnown)
        {
            return Error("所选模型不属于该配置，请刷新页面后重新选择。");
        }

        Uri endpoint;
        try
        {
            endpoint = BotSharpChatService.NormalizeEndpoint(configuration.Url);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "多模态检测的模型地址无效，配置编号={ProviderId}", input.ProviderId);
            return Error("模型地址必须是无用户名、密码、查询参数或片段的 HTTP/HTTPS 地址。");
        }

        if (!TryReadSecret(configuration, out string apiKey))
        {
            return Error("保存的凭证无法解密，请在配置管理中重新输入并保存。");
        }

        AiModelMultimodalProbeService service = multimodalProbe
            ?? HttpContext.RequestServices.GetRequiredService<AiModelMultimodalProbeService>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        AiMultimodalProbeResult result = await service.ProbeAsync(endpoint, modelName, apiKey, timeout.Token);
        if (result.Outcome == AiMultimodalProbeOutcome.Failed)
        {
            logger.LogError(
                "多模态自动检测无法判定，配置编号={ProviderId}，模型={Model}，原因={Reason}",
                input.ProviderId,
                modelName,
                result.FailureReason);
            return Error(result.FailureReason ?? "自动检测失败，请稍后重试或手动设置多模态开关。");
        }

        bool supported = result.Outcome == AiMultimodalProbeOutcome.Supported;
        AiProviderModel? row = configuration.ProviderModels.FirstOrDefault(item =>
            string.Equals(item.Name, modelName, StringComparison.OrdinalIgnoreCase));
        if (row == null)
        {
            row = new AiProviderModel { AiConfigurationId = configuration.Id, Name = modelName };
            configuration.ProviderModels.Add(row);
        }

        row.Multimodal = supported;
        row.MultimodalCheckedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(new { supported, checkedUtc = row.MultimodalCheckedUtc });
    }

    /// <summary>保存当前用户的 SMTP 配置，授权码只在服务端加密存储。</summary>
    /// <param name="input">SMTP 参数和可选新授权码。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存后的配置编号或安全参数错误。</returns>
    [HttpPost("email")]
    public async Task<IActionResult> SaveEmail(
        [FromBody] AiEmailSaveInput input,
        CancellationToken cancellationToken)
    {
        try
        {
            AiEmailService service = emailService ?? HttpContext.RequestServices.GetRequiredService<AiEmailService>();
            int id = await service.SaveAsync(Owner, input, cancellationToken);
            return Ok(new { id });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "保存邮件配置失败，配置编号={ConfigurationId}", input.Id);
            return Error(exception.Message);
        }
    }

    /// <summary>向当前用户邮件配置中的固定收件地址发送 UTF-8 测试邮件。</summary>
    /// <param name="input">已保存且启用的邮件配置编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>SMTP 提交回执。</returns>
    [HttpPost("email/test")]
    public async Task<IActionResult> TestEmail(
        [FromBody] ItemInput input,
        CancellationToken cancellationToken)
    {
        try
        {
            AiEmailService service = emailService ?? HttpContext.RequestServices.GetRequiredService<AiEmailService>();
            var result = await service.SendAsync(
                Owner,
                input.Id,
                "OpenOrders 邮件配置测试",
                "这是一封来自 OpenOrders AI 助手的测试邮件。\n\n中文主题、正文与换行显示正常，说明邮件编码正确。",
                Guid.NewGuid().ToString("N"),
                0,
                cancellationToken);
            return StatusCode(
                result.Success ? StatusCodes.Status200OK : StatusCodes.Status502BadGateway,
                new { success = result.Success, message = result.Message, toAddress = result.ToAddress });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "发送测试邮件失败，配置编号={ConfigurationId}", input.Id);
            return Error(exception.Message);
        }
    }

    /// <summary>删除当前用户的配置或会话，并在删除会话前取消关联后台任务。</summary>
    /// <param name="input">待删除项目和类型。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>删除回执；项目不存在或不属于当前用户时返回未找到。</returns>
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(
        [FromBody] ItemInput input,
        CancellationToken cancellationToken)
    {
        if (input.Kind == "conversation")
        {
            AiConversation? conversation = await db.AiConversations.SingleOrDefaultAsync(
                item => item.Id == input.Id && item.UserName == Owner,
                cancellationToken);
            if (conversation == null)
            {
                return NotFound();
            }

            if (scheduledTasks != null)
            {
                await scheduledTasks.CancelConversationAsync(Owner, conversation.Id, cancellationToken);
            }

            var attachmentPaths = await db.AiMessageAttachments
                .AsNoTracking()
                .Where(attachment => db.AiMessages.Any(message =>
                    message.AiConversationId == conversation.Id && message.Id == attachment.AiMessageId))
                .Select(attachment => attachment.StoragePath)
                .ToListAsync(cancellationToken);
            db.Remove(conversation);
            await db.SaveChangesAsync(cancellationToken);
            if (chatAttachments != null)
            {
                foreach (string path in attachmentPaths)
                {
                    chatAttachments.DeleteFile(path);
                }
            }

            return Ok(new { success = true });
        }
        else
        {
            AiConfiguration? item = await db.AiConfigurations.SingleOrDefaultAsync(
                existing => existing.Id == input.Id && existing.UserName == Owner,
                cancellationToken);
            if (item == null)
            {
                return NotFound();
            }

            db.Remove(item);
        }

        await db.SaveChangesAsync(cancellationToken);
        return Ok(new { success = true });
    }

    /// <summary>使用当前用户已启用的 MCP 配置执行一次工具发现。</summary>
    /// <param name="input">MCP 配置编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>协议版本和工具列表；失败时返回脱敏错误。</returns>
    [HttpPost("mcp/test")]
    public async Task<IActionResult> TestMcp(
        [FromBody] ItemInput input,
        CancellationToken cancellationToken)
    {
        AiConfiguration? config = await db.AiConfigurations.SingleOrDefaultAsync(
            item => item.Id == input.Id && item.UserName == Owner && item.Kind == "mcp" && item.Enabled,
            cancellationToken);
        if (config == null)
        {
            return Error("请先保存并启用 MCP 配置。");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(200));
        try
        {
            if (!TryReadSecret(config, out string token))
            {
                throw new InvalidOperationException("MCP Token 无法读取，请重新保存 Bearer Token");
            }

            McpClientService service = mcpClient ?? new McpClientService(clients);
            var result = await service.DiscoverAsync(config, token, timeout.Token);
            return Ok(new
            {
                type = string.IsNullOrWhiteSpace(config.Type) ? "http" : config.Type,
                protocolVersion = result.ProtocolVersion,
                tools = result.Tools,
                hasMore = false
            });
        }
        catch (OperationCanceledException exception)
        {
            logger.LogError(exception, "MCP 连接测试超时或取消，配置编号={ConfigurationId}", input.Id);
            return Error("MCP 连接超时或已取消。", StatusCodes.Status504GatewayTimeout);
        }
        catch (Exception exception) when (exception is HttpRequestException
            or JsonException
            or InvalidOperationException
            or KeyNotFoundException
            or System.Security.Cryptography.CryptographicException
            or ArgumentException)
        {
            logger.LogError(exception, "MCP 连接测试失败，配置编号={ConfigurationId}", input.Id);
            return Error($"MCP {config.Type} 连接失败：{exception.Message}", StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>执行当前用户的 BotSharp 对话。</summary>
    /// <param name="input">会话、模型、Skill 和用户消息。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>成功回复或可在历史会话中查看的安全错误。</returns>
    [HttpPost("chat")]
    public async Task<IActionResult> Chat(
        [FromBody] ChatInput? input,
        CancellationToken cancellationToken)
    {
        if (input == null || !ModelState.IsValid)
        {
            const string message = "聊天参数无效，请刷新页面并重新选择模型。";
            HttpContext.Features.Set(new HandledRequestError("AiChatValidation", message));
            return Error(message);
        }

        BotSharpChatService service = botSharpChat
            ?? HttpContext.RequestServices.GetRequiredService<BotSharpChatService>();
        var result = await service.ChatAsync(
            Owner,
            input.ConversationId,
            input.ProviderId,
            input.SkillId,
            input.Message,
            cancellationToken,
            modelName: input.Model,
            attachmentIds: input.AttachmentIds,
            runId: input.RunId);
        if (result.Cancelled)
        {
            return Ok(new { conversationId = result.ConversationId, cancelled = true });
        }
        if (result.Error != null)
        {
            HttpContext.Features.Set(new HandledRequestError("AiChatError", result.Error));
            return StatusCode(
                result.StatusCode,
                new { error = result.Error, conversationId = result.ConversationId });
        }

        return Ok(new { conversationId = result.ConversationId, reply = result.Reply });
    }

    /// <summary>取消当前用户自己正在生成的一轮对话；没有在途轮次时返回未取消而不是报错。</summary>
    /// <param name="input">会话编号和可选的运行标识，任一命中本人的在途轮次即可。</param>
    /// <returns>是否触发了某个在途轮次的取消。</returns>
    [HttpPost("chat/cancel")]
    public IActionResult CancelChat([FromBody] ChatCancelInput input)
    {
        AiChatRunRegistry registry = chatRuns
            ?? HttpContext.RequestServices.GetRequiredService<AiChatRunRegistry>();
        bool cancelled = registry.Cancel(Owner, input.ConversationId, input.RunId);
        return Ok(new { cancelled });
    }

    /// <summary>通过同源 WebSocket 接收对话请求，并实时推送执行步骤、文字增量及最终结果；一轮生成期间并发接收取消消息。</summary>
    /// <param name="cancellationToken">浏览器关闭或服务停止时取消对话的标记。</param>
    /// <returns>WebSocket 会话结束后的任务。</returns>
    [HttpGet("chat/ws")]
    public async Task ChatWebSocket(CancellationToken cancellationToken)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsJsonAsync(new { error = "该地址仅接受 WebSocket 连接。" }, cancellationToken);
            return;
        }
        string? origin = Request.Headers.Origin.ToString();
        if (!IsSameOriginWebSocket(origin))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            await Response.WriteAsJsonAsync(new { error = "WebSocket 来源校验失败。" }, cancellationToken);
            return;
        }

        using WebSocket socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        var sendLock = new SemaphoreSlim(1, 1);

        async Task SendLockedAsync(object payload, CancellationToken token)
        {
            await sendLock.WaitAsync(token);
            try
            {
                await SendWebSocketJsonAsync(socket, payload, token);
            }
            finally
            {
                sendLock.Release();
            }
        }

        AiChatRunRegistry registry = chatRuns
            ?? HttpContext.RequestServices.GetRequiredService<AiChatRunRegistry>();
        await SendLockedAsync(new { type = "ready" }, cancellationToken);
        byte[] buffer = new byte[8192];
        Task<BotSharpChatResult>? activeRun = null;
        Task<string?>? receiveTask = null;
        bool closeWithViolation = false;
        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            receiveTask ??= ReceiveWebSocketTextAsync(socket, buffer, cancellationToken);
            Task completed = activeRun == null
                ? await Task.WhenAny(receiveTask)
                : await Task.WhenAny(receiveTask, activeRun);
            if (activeRun != null && ReferenceEquals(completed, activeRun))
            {
                BotSharpChatResult result;
                try
                {
                    result = await activeRun;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (WebSocketException exception)
                {
                    logger.LogWarning(exception, "AI WebSocket 连接已断开");
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "AI WebSocket 对话失败");
                    HttpContext.Features.Set(new HandledRequestError("AiChatWebSocketError", "WebSocket 对话失败，请重试。"));
                    await SendLockedAsync(
                        new { type = "error", message = "WebSocket 对话失败，请重试。", conversationId = 0, statusCode = StatusCodes.Status500InternalServerError },
                        CancellationToken.None);
                    activeRun = null;
                    continue;
                }
                activeRun = null;
                if (result.Cancelled)
                {
                    await SendLockedAsync(
                        new { type = "cancelled", conversationId = result.ConversationId },
                        cancellationToken);
                }
                else if (result.Error != null)
                {
                    HttpContext.Features.Set(new HandledRequestError("AiChatError", result.Error));
                    await SendLockedAsync(
                        new
                        {
                            type = "error",
                            message = result.Error,
                            conversationId = result.ConversationId,
                            statusCode = result.StatusCode
                        },
                        cancellationToken);
                }
                else
                {
                    await SendLockedAsync(
                        new { type = "done", conversationId = result.ConversationId, reply = result.Reply },
                        cancellationToken);
                }
                continue;
            }

            string? payload;
            try
            {
                payload = await receiveTask;
            }
            catch (InvalidOperationException exception)
            {
                await SendLockedAsync(
                    new { type = "error", message = exception.Message, conversationId = 0, statusCode = StatusCodes.Status400BadRequest },
                    cancellationToken);
                closeWithViolation = true;
                break;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            receiveTask = null;
            if (payload == null)
            {
                break;
            }

            if (TryReadCancelMessage(payload, out int cancelConversationId, out string? cancelRunId))
            {
                registry.Cancel(Owner, cancelConversationId, cancelRunId);
                continue;
            }
            if (activeRun != null)
            {
                // 同一连接同一时刻只执行一轮，其他消息忽略，等本轮结束后再处理新请求。
                continue;
            }

            ChatInput? input;
            try
            {
                input = JsonSerializer.Deserialize<ChatInput>(payload, JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                await SendLockedAsync(
                    new { type = "error", message = "聊天参数不是有效 JSON。", conversationId = 0, statusCode = StatusCodes.Status400BadRequest },
                    cancellationToken);
                continue;
            }
            if (input == null)
            {
                await SendLockedAsync(
                    new { type = "error", message = "聊天参数无效，请刷新页面后重试。", conversationId = 0, statusCode = StatusCodes.Status400BadRequest },
                    cancellationToken);
                continue;
            }

            BotSharpChatService service = botSharpChat
                ?? HttpContext.RequestServices.GetRequiredService<BotSharpChatService>();
            ChatInput chat = input;
            activeRun = service.ChatAsync(
                Owner,
                chat.ConversationId,
                chat.ProviderId,
                chat.SkillId,
                chat.Message,
                cancellationToken,
                modelName: chat.Model,
                attachmentIds: chat.AttachmentIds,
                runId: chat.RunId,
                onDelta: async (text, token) => await SendLockedAsync(new { type = "delta", text }, token),
                onProgress: async (progress, token) => await SendLockedAsync(new
                {
                    type = "activity",
                    id = progress.Id,
                    kind = progress.Kind,
                    status = progress.Status,
                    title = progress.Title,
                    detail = progress.Detail
                }, token));
        }

        await CloseWebSocketAsync(
            socket,
            closeWithViolation ? WebSocketCloseStatus.PolicyViolation : WebSocketCloseStatus.NormalClosure,
            closeWithViolation ? "消息格式无效" : "会话结束");
    }

    /// <summary>判断一条 WebSocket 文本是否为取消当前轮次的消息，并读出可选的会话编号与运行标识。</summary>
    /// <param name="payload">客户端发送的原始文本。</param>
    /// <param name="conversationId">取消消息携带的会话编号；未携带时为零。</param>
    /// <param name="runId">取消消息携带的运行标识；未携带时为空。</param>
    /// <returns>消息类型为 cancel 时返回 true；普通对话消息或无效 JSON 返回 false。</returns>
    private static bool TryReadCancelMessage(string payload, out int conversationId, out string? runId)
    {
        conversationId = 0;
        runId = null;
        try
        {
            using var document = JsonDocument.Parse(payload);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("type", out JsonElement type)
                || type.GetString() != "cancel")
            {
                return false;
            }
            if (root.TryGetProperty("conversationId", out JsonElement id)
                && id.ValueKind == JsonValueKind.Number)
            {
                id.TryGetInt32(out conversationId);
            }
            if (root.TryGetProperty("runId", out JsonElement run)
                && run.ValueKind == JsonValueKind.String)
            {
                runId = run.GetString();
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>校验浏览器的 Origin 与当前请求主机一致，阻止跨站页面复用登录 Cookie 建立连接。</summary>
    /// <param name="origin">浏览器发送的 Origin 请求头。</param>
    /// <returns>协议和主机均匹配时返回真。</returns>
    private bool IsSameOriginWebSocket(string? origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }
        return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && string.Equals(uri.Authority, Request.Host.Value, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>接收一条完整的 WebSocket 文本消息，拒绝二进制消息和超过 64 KiB 的正文。</summary>
    /// <param name="socket">当前已连接 WebSocket。</param>
    /// <param name="buffer">复用的接收缓冲区。</param>
    /// <param name="cancellationToken">连接取消标记。</param>
    /// <returns>完整文本；客户端关闭连接时为空。</returns>
    /// <exception cref="InvalidOperationException">收到二进制消息或消息过大时抛出。</exception>
    private static async Task<string?> ReceiveWebSocketTextAsync(
        WebSocket socket,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream();
        while (true)
        {
            ValueWebSocketReceiveResult result = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }
            if (result.MessageType != WebSocketMessageType.Text)
            {
                throw new InvalidOperationException("WebSocket 只接受文本 JSON 消息。");
            }
            if (stream.Length + result.Count > 65536)
            {
                throw new InvalidOperationException("WebSocket 消息超过 64 KiB。");
            }
            stream.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
    }

    /// <summary>把一个 JSON 对象作为单条 WebSocket 文本消息发送。</summary>
    /// <param name="socket">当前已连接 WebSocket。</param>
    /// <param name="payload">待序列化的服务端事件。</param>
    /// <param name="cancellationToken">发送取消标记。</param>
    /// <returns>发送任务。</returns>
    private static async Task SendWebSocketJsonAsync(
        WebSocket socket,
        object payload,
        CancellationToken cancellationToken)
    {
        if (socket.State != WebSocketState.Open)
        {
            return;
        }
        string json = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, cancellationToken);
    }

    /// <summary>在连接仍可写时发送正常关闭帧；已经中止的连接直接忽略。</summary>
    /// <param name="socket">当前 WebSocket。</param>
    /// <param name="status">关闭状态。</param>
    /// <param name="description">关闭说明。</param>
    /// <returns>关闭任务。</returns>
    private static async Task CloseWebSocketAsync(WebSocket socket, WebSocketCloseStatus status, string description)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }
        try
        {
            await socket.CloseAsync(status, description, CancellationToken.None);
        }
        catch (WebSocketException)
        {
            socket.Abort();
        }
    }
    /// <summary>读取并解密保存的 AI 凭证；密钥环不兼容时返回空并记录安全诊断。</summary>
    /// <param name="configuration">待读取凭证的配置。</param>
    /// <returns>可用凭证；无法解密时返回空字符串。</returns>
    private string ReadSecret(AiConfiguration configuration)
    {
        return TryReadSecret(configuration, out string secret) ? secret : string.Empty;
    }

    /// <summary>尝试读取并解密保存的 AI 凭证。</summary>
    /// <param name="configuration">待读取凭证的配置。</param>
    /// <param name="secret">成功时输出明文凭证，否则输出空字符串。</param>
    /// <returns>凭证为空或成功解密时返回 true。</returns>
    private bool TryReadSecret(AiConfiguration configuration, out string secret)
    {
        secret = string.Empty;
        if (string.IsNullOrEmpty(configuration.Secret))
        {
            return true;
        }

        if (!configuration.Secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            secret = configuration.Secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? configuration.Secret[7..].Trim()
                : configuration.Secret.Trim();
            return !string.IsNullOrEmpty(secret);
        }

        try
        {
            secret = Protector.Unprotect(configuration.Secret);
            return true;
        }
        catch (System.Security.Cryptography.CryptographicException exception)
        {
            logger.LogError(
                exception,
                "MCP secret is not decryptable server={Server} url={Url}; the credential must be entered again",
                configuration.Name,
                configuration.Url);
            secret = string.Empty;
            return false;
        }
    }

    /// <summary>创建带状态码的安全 JSON 错误响应。</summary>
    /// <param name="message">可展示给用户的安全错误说明。</param>
    /// <param name="status">HTTP 状态码。</param>
    /// <returns>包含错误说明的对象结果。</returns>
    private ObjectResult Error(string message, int status = StatusCodes.Status400BadRequest)
    {
        return StatusCode(status, new { error = message });
    }
}

/// <summary>表示 AI 配置保存请求。</summary>
/// <param name="Id">配置编号；零表示新建。</param>
/// <param name="Kind">配置类型。</param>
/// <param name="Type">MCP 传输类型。</param>
/// <param name="Name">配置名称。</param>
/// <param name="Url">服务地址。</param>
/// <param name="Model">模型名称。</param>
/// <param name="Content">附加配置内容。</param>
/// <param name="ApiKey">可选的新凭证。</param>
/// <param name="ClearSecret">是否清除已有凭证。</param>
/// <param name="Enabled">是否启用配置。</param>
/// <param name="Models">模型配置的多选模型；未提供时回退到 Model。</param>
/// <param name="DefaultModel">项目的默认模型；必须属于 Models，否则保留原默认值或选择第一项。</param>
/// <param name="MultimodalModels">在 Models 中支持多模态输入的模型名称；未提供时全部视为不支持。</param>
public sealed record ConfigurationInput(
    int Id,
    string Kind,
    string? Type,
    string Name,
    string? Url,
    string? Model,
    string? Content,
    string? ApiKey,
    bool ClearSecret,
    bool Enabled,
    string[]? Models = null,
    string? DefaultModel = null,
    string[]? MultimodalModels = null);

/// <summary>表示带类型和编号的 AI 项目操作请求。</summary>
/// <param name="Id">项目编号。</param>
/// <param name="Kind">项目类型。</param>
public sealed record ItemInput(int Id, string Kind);

/// <summary>表示不保存配置、不写入聊天历史的模型连接测试输入。</summary>
/// <param name="Id">本人已保存的模型配置编号；零表示测试新配置。</param>
/// <param name="Url">当前表单中的模型地址。</param>
/// <param name="Model">当前表单中的模型名称。</param>
/// <param name="ApiKey">可选的新密钥；留空且未清除时使用本人已保存的密钥。</param>
/// <param name="ClearSecret">是否在本次测试中忽略已保存密钥，与保存规则一致。</param>
public sealed record ProviderTestInput(int Id, string? Url, string? Model, string? ApiKey, bool ClearSecret);

/// <summary>表示按服务地址读取可用模型列表的请求。</summary>
/// <param name="Id">本人已保存的模型配置编号；零表示使用表单中的新配置。</param>
/// <param name="Url">当前表单中的模型服务地址。</param>
/// <param name="ApiKey">可选的新密钥；留空且未清除时使用本人已保存的密钥。</param>
/// <param name="ClearSecret">是否忽略已保存密钥并使用空密钥读取。</param>
public sealed record ProviderModelsInput(int Id, string? Url, string? ApiKey, bool ClearSecret);

/// <summary>表示多模态自动检测请求。</summary>
/// <param name="ProviderId">本人已保存的大模型配置编号。</param>
/// <param name="Model">要检测的模型名称，必须属于该配置。</param>
public sealed record MultimodalProbeInput(int ProviderId, string? Model);

/// <summary>表示 BotSharp 对话请求。</summary>
/// <param name="ConversationId">会话编号；零表示新会话。</param>
/// <param name="ProviderId">模型配置编号。</param>
/// <param name="SkillId">可选 Skill 配置编号。</param>
/// <param name="Message">用户消息。</param>
/// <param name="Model">用户从已启用大模型项目中选择的模型；空值使用项目默认模型。</param>
/// <param name="AttachmentIds">可选的已暂存附件标识；仅多模态模型接受。</param>
/// <param name="RunId">可选的本轮运行标识；取消时前端据此定位正在生成的轮次。</param>
public sealed record ChatInput(
    int ConversationId,
    int ProviderId,
    int? SkillId,
    string Message,
    string? Model = null,
    string[]? AttachmentIds = null,
    string? RunId = null);

/// <summary>表示取消一轮正在生成对话的请求。</summary>
/// <param name="ConversationId">目标会话编号；为零时只按运行标识定位。</param>
/// <param name="RunId">可选的运行标识；会话尚未创建时靠它定位本轮。</param>
public sealed record ChatCancelInput(int ConversationId, string? RunId);

/// <summary>对话附件上传表单，在 Swagger 中展示文件选择器。</summary>
public sealed class ChatAttachmentUploadRequest
{
    /// <summary>获取或设置需要暂存的单个附件文件。</summary>
    public IFormFile? File { get; set; }
}

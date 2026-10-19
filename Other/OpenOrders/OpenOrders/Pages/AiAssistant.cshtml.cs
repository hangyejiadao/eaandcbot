using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;
using OpenOrders.Services;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace OpenOrders.Pages;

/// <summary>提供当前用户的 AI 配置、历史会话和 BotSharp 对话入口。</summary>
/// <param name="db">应用配置和会话数据库。</param>
/// <param name="clients">MCP 测试使用的 HTTP 客户端工厂。</param>
/// <param name="protection">既有凭证加解密服务。</param>
/// <param name="logger">页面诊断日志。</param>
/// <param name="mcpClient">MCP 服务，兼容已有测试构造方式。</param>
/// <param name="botSharpChat">BotSharp 对话服务，由应用容器注入。</param>
/// <param name="scheduledTasks">删除对话时取消其后台任务，兼容未启用调度器的测试构造。</param>
[Authorize]
public sealed class AiAssistantModel(
    OpenOrdersDbContext db,
    IHttpClientFactory clients,
    IDataProtectionProvider protection,
    ILogger<AiAssistantModel> logger,
    McpClientService? mcpClient = null,
    BotSharpChatService? botSharpChat = null,
    AiScheduledTaskService? scheduledTasks = null) : PageModel
{
    private string Owner => User.Identity!.Name!;
    private IDataProtector Protector => protection.CreateProtector("OpenOrders.AiSecrets.v1");
    private JsonResult Error(string message, int status = 400) => new(new { error = message }) { StatusCode = status };

    private string ReadSecret(AiConfiguration configuration)
    {
        return TryReadSecret(configuration, out var secret) ? secret : string.Empty;
    }

    /// <summary>Reads a stored MCP secret while reporting key-ring incompatibility clearly.</summary>
    /// <param name="configuration">The MCP configuration.</param>
    /// <param name="secret">The decrypted secret when available.</param>
    /// <returns>True when the secret was decrypted successfully.</returns>
    private bool TryReadSecret(AiConfiguration configuration, out string secret)
    {
        secret = string.Empty;
        if (string.IsNullOrEmpty(configuration.Secret)) return true;
        // Allow operator supplied Bearer tokens to be stored as plain text. The
        // encrypted values produced by ASP.NET Data Protection start with CfDJ8.
        // This also makes old installations usable after their key ring changes.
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
            logger.LogWarning(exception, "MCP secret is not decryptable server={Server} url={Url}; the credential must be entered again", configuration.Name, configuration.Url);
            secret = string.Empty;
            return false;
        }
    }

    public async Task<IActionResult> OnGetStateAsync()
    {
        Response.Headers.CacheControl = "no-store";
        var configurations = await db.AiConfigurations.Where(x => x.UserName == Owner).ToListAsync();
        return new JsonResult(new {
            configurations = configurations.Select(x => new { x.Id, x.Kind, x.Type, x.Name, x.Url, x.Model, x.Content, x.Enabled, hasSecret = x.Secret != "", secret = ReadSecret(x) }).ToList(),
            conversations = await db.AiConversations.Where(x => x.UserName == Owner).OrderByDescending(x => x.Id)
                .Select(x => new { x.Id, x.Title }).ToListAsync()
        });
    }

    public async Task<IActionResult> OnGetMessagesAsync(int id)
    {
        Response.Headers.CacheControl = "no-store";
        if (!await db.AiConversations.AnyAsync(x => x.Id == id && x.UserName == Owner)) return NotFound();
        return new JsonResult(await db.AiMessages.Where(x => x.AiConversationId == id).OrderBy(x => x.Id)
            .Select(x => new { x.Role, x.Content }).ToListAsync());
    }

    public sealed record ConfigurationInput(int Id, string Kind, string? Type, string Name, string? Url, string? Model, string? Content, string? ApiKey, bool ClearSecret, bool Enabled);
    public async Task<IActionResult> OnPostSaveAsync([FromBody] ConfigurationInput input)
    {
        if (!new[] { "provider", "mcp", "skill" }.Contains(input.Kind) || string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 100)
            return Error("请填写名称（最多 100 字）。");
        var mcpType = string.IsNullOrWhiteSpace(input.Type) ? "http" : input.Type.Trim().ToLowerInvariant();
        if (input.Kind == "mcp" && !new[] { "http", "sse", "stdio" }.Contains(mcpType)) return Error("MCP 类型只能是 http、sse 或 stdio。");
        if (input.Kind != "skill" && mcpType != "stdio" && (!Uri.TryCreate(input.Url, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https") || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment)))
            return Error("请输入有效的 HTTP/HTTPS 地址，不能包含用户名、密码或片段。");
        if (input.Kind == "provider" && string.IsNullOrWhiteSpace(input.Model)) return Error("请填写模型名称。");
        if ((input.Content?.Length ?? 0) > 32000 || (input.ApiKey?.Length ?? 0) > 4000) return Error("配置内容过长。");
        var item = input.Id == 0 ? new AiConfiguration { UserName = Owner } : await db.AiConfigurations.SingleOrDefaultAsync(x => x.Id == input.Id && x.UserName == Owner);
        if (item == null) return NotFound();
        item.Kind = input.Kind; item.Type = input.Kind == "mcp" ? mcpType : "http"; item.Name = input.Name.Trim(); item.Url = input.Url?.Trim() ?? "";
        item.Model = input.Model?.Trim() ?? ""; item.Content = input.Content ?? ""; item.Enabled = input.Enabled;
        if (input.ClearSecret) item.Secret = "";
        if (!string.IsNullOrWhiteSpace(input.ApiKey)) item.Secret = Protector.Protect(input.ApiKey.Trim());
        if (input.Id == 0) db.Add(item);
        await db.SaveChangesAsync();
        return new JsonResult(new { item.Id });
    }

    /// <summary>删除本人配置或对话；删除对话前先取消关联后台任务，防止任务失去结果入口。</summary>
    /// <param name="input">当前用户要删除的类型和编号。</param>
    /// <returns>删除回执，目标不存在或不属于本人时返回未找到。</returns>
    public async Task<IActionResult> OnPostDeleteAsync([FromBody] DeleteInput input)
    {
        if (input.Kind == "conversation")
        {
            var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == input.Id && x.UserName == Owner);
            if (conversation == null)
            {
                return NotFound();
            }
            if (scheduledTasks != null)
            {
                await scheduledTasks.CancelConversationAsync(Owner, conversation.Id, HttpContext.RequestAborted);
            }
            db.Remove(conversation);
        }
        else
        {
            var item = await db.AiConfigurations.SingleOrDefaultAsync(x => x.Id == input.Id && x.UserName == Owner);
            if (item == null)
            {
                return NotFound();
            }
            db.Remove(item);
        }
        await db.SaveChangesAsync();
        return new JsonResult(new { success = true });
    }
    public sealed record DeleteInput(int Id, string Kind);
    public async Task<IActionResult> OnPostTestMcpAsync([FromBody] DeleteInput input)
    {
        var config = await db.AiConfigurations.SingleOrDefaultAsync(x => x.Id == input.Id && x.UserName == Owner && x.Kind == "mcp" && x.Enabled);
        if (config == null) return Error("请先保存并启用 MCP 配置。");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(200));
        try
        {
            if (!TryReadSecret(config, out string token)) throw new InvalidOperationException("MCP Token 无法读取，请重新保存 Bearer Token");
            var result = await (mcpClient ?? new McpClientService(clients)).DiscoverAsync(config, token, timeout.Token);
            return new JsonResult(new { type = string.IsNullOrWhiteSpace(config.Type) ? "http" : config.Type, protocolVersion = result.ProtocolVersion, tools = result.Tools, hasMore = false });
        }
        catch (OperationCanceledException) { return Error("MCP 连接超时或已取消。", 504); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or System.Security.Cryptography.CryptographicException or ArgumentException)
        { return Error($"MCP {config.Type} 连接失败：{ex.Message}", 502); }
    }
    public sealed record ChatInput(int ConversationId, int ProviderId, int? SkillId, string Message);

    /// <summary>使用 BotSharp 执行当前登录用户的对话，保留既有前端协议。</summary>
    /// <param name="input">会话、模型、指令和用户输入。</param>
    /// <returns>成功回复或可在历史会话中查看的错误信息。</returns>
    public async Task<IActionResult> OnPostChatAsync([FromBody] ChatInput input)
    {
        var service = botSharpChat ?? HttpContext.RequestServices.GetRequiredService<BotSharpChatService>();
        var result = await service.ChatAsync(Owner, input.ConversationId, input.ProviderId,
            input.SkillId, input.Message, HttpContext.RequestAborted);
        if (result.Error != null)
        {
            return new JsonResult(new { error = result.Error, conversationId = result.ConversationId })
            {
                StatusCode = result.StatusCode
            };
        }
        return new JsonResult(new { conversationId = result.ConversationId, reply = result.Reply });
    }
}

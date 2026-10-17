using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Data;

namespace OpenOrders.Pages;

[Authorize]
public sealed class AiAssistantModel(OpenOrdersDbContext db, IHttpClientFactory clients, IDataProtectionProvider protection, ILogger<AiAssistantModel> logger) : PageModel
{
    private string Owner => User.Identity!.Name!;
    private IDataProtector Protector => protection.CreateProtector("OpenOrders.AiSecrets.v1");
    private JsonResult Error(string message, int status = 400) => new(new { error = message }) { StatusCode = status };

    /// <summary>Returns a safe diagnostic summary of a bearer token without logging its value.</summary>
    /// <param name="token">The bearer token.</param>
    /// <returns>The token presence, length, and short SHA-256 fingerprint.</returns>
    private static string SecretSummary(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return "missing";
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return $"present(length={token.Length},sha256={Convert.ToHexString(digest)[..12]})";
    }

    /// <summary>Writes a safe MCP request diagnostic entry.</summary>
    /// <param name="serverName">The configured server name.</param>
    /// <param name="url">The MCP endpoint.</param>
    /// <param name="method">The JSON-RPC method.</param>
    /// <param name="version">The MCP protocol version.</param>
    /// <param name="token">The bearer token, summarized before logging.</param>
    private void LogMcpRequest(string serverName, string url, string method, string version, string token)
    {
        logger.LogInformation("MCP request server={Server} method={Method} url={Url} protocol={Protocol} authorization={Authorization}", serverName, method, url, version, SecretSummary(token));
    }

    private async Task<IActionResult> ChatErrorAsync(AiConversation conversation, string userMessage, string message, int status, Exception? exception = null)
    {
        if (exception is null)
            logger.LogError("AI 对话失败：{Message}", message);
        else
            logger.LogError(exception, "AI 对话失败：{Message}", message);

        if (conversation.Id == 0)
            db.Add(conversation);
        conversation.Messages.Add(new AiMessage { Role = "user", Content = userMessage });
        conversation.Messages.Add(new AiMessage { Role = "error", Content = message });
        await db.SaveChangesAsync();
        return new JsonResult(new { error = message, conversationId = conversation.Id }) { StatusCode = status };
    }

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
            logger.LogWarning(exception, "MCP secret is not decryptable server={Server} url={Url}; using the stored value as a plain Bearer Token", configuration.Name, configuration.Url);
            secret = configuration.Secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? configuration.Secret[7..].Trim()
                : configuration.Secret.Trim();
            return !string.IsNullOrEmpty(secret);
        }
    }

    public async Task<IActionResult> OnGetStateAsync()
    {
        Response.Headers.CacheControl = "no-store";
        var configurations = await db.AiConfigurations.Where(x => x.UserName == Owner).ToListAsync();
        return new JsonResult(new {
            configurations = configurations.Select(x => new { x.Id, x.Kind, x.Name, x.Url, x.Model, x.Content, x.Enabled, hasSecret = x.Secret != "", secret = ReadSecret(x) }).ToList(),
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

    public sealed record ConfigurationInput(int Id, string Kind, string Name, string? Url, string? Model, string? Content, string? ApiKey, bool ClearSecret, bool Enabled);
    public async Task<IActionResult> OnPostSaveAsync([FromBody] ConfigurationInput input)
    {
        if (!new[] { "provider", "mcp", "skill" }.Contains(input.Kind) || string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 100)
            return Error("请填写名称（最多 100 字）。");
        if (input.Kind != "skill" && (!Uri.TryCreate(input.Url, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https") || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment)))
            return Error("请输入有效的 HTTP/HTTPS 地址，不能包含用户名、密码或片段。");
        if (input.Kind == "provider" && string.IsNullOrWhiteSpace(input.Model)) return Error("请填写模型名称。");
        if ((input.Content?.Length ?? 0) > 32000 || (input.ApiKey?.Length ?? 0) > 4000) return Error("配置内容过长。");
        var item = input.Id == 0 ? new AiConfiguration { UserName = Owner } : await db.AiConfigurations.SingleOrDefaultAsync(x => x.Id == input.Id && x.UserName == Owner);
        if (item == null) return NotFound();
        item.Kind = input.Kind; item.Name = input.Name.Trim(); item.Url = input.Url?.Trim() ?? "";
        item.Model = input.Model?.Trim() ?? ""; item.Content = input.Content ?? ""; item.Enabled = input.Enabled;
        if (input.ClearSecret) item.Secret = "";
        if (!string.IsNullOrWhiteSpace(input.ApiKey)) item.Secret = Protector.Protect(input.ApiKey.Trim());
        if (input.Id == 0) db.Add(item);
        await db.SaveChangesAsync();
        return new JsonResult(new { item.Id });
    }

    public async Task<IActionResult> OnPostDeleteAsync([FromBody] DeleteInput input)
    {
        if (input.Kind == "conversation")
        {
            var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == input.Id && x.UserName == Owner);
            if (conversation == null) return NotFound();
            db.Remove(conversation);
        }
        else
        {
            var item = await db.AiConfigurations.SingleOrDefaultAsync(x => x.Id == input.Id && x.UserName == Owner);
            if (item == null) return NotFound();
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
        var client = clients.CreateClient("AiChat");
        string? session = null;
        var version = "2025-06-18";
        try
        {
            async Task<JsonElement> Rpc(string method, object parameters, int? id)
            {
                if (!TryReadSecret(config, out string token)) throw new InvalidOperationException("??? MCP Token ??????? MCP ??????? Bearer Token");
                LogMcpRequest(config.Name, config.Url, method, version, token);
                using var request = new HttpRequestMessage(HttpMethod.Post, config.Url);
                request.Headers.Accept.ParseAdd("application/json, text/event-stream");
                if (token != "") request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                if (session != null) request.Headers.Add("Mcp-Session-Id", session);
                request.Headers.Add("MCP-Protocol-Version", version);
                request.Content = JsonContent.Create(id.HasValue
                    ? (object)new { jsonrpc = "2.0", id, method, @params = parameters }
                    : new { jsonrpc = "2.0", method, @params = parameters });
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                logger.LogInformation("MCP response server={Server} method={Method} status={StatusCode} contentType={ContentType}", config.Name, method, (int)response.StatusCode, response.Content.Headers.ContentType?.MediaType ?? "");
                response.EnsureSuccessStatusCode();
                if (response.Headers.TryGetValues("Mcp-Session-Id", out var values)) session = values.First();
                if (!id.HasValue) return default;
                JsonElement Parse(string content)
                {
                    using var document = JsonDocument.Parse(content);
                    var root = document.RootElement;
                    if (root.TryGetProperty("error", out _)) throw new InvalidOperationException("MCP RPC error");
                    return root.Clone();
                }
                if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
                {
                    using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(timeout.Token));
                    var data = new System.Text.StringBuilder();
                    while (await reader.ReadLineAsync(timeout.Token) is string line)
                    {
                        if (line.StartsWith("data:")) data.AppendLine(line[5..].TrimStart());
                        if (line.Length != 0 || data.Length == 0) continue;
                        var result = Parse(data.ToString()); data.Clear();
                        if (result.TryGetProperty("id", out var responseId) && responseId.ToString() == id.ToString()) return result;
                    }
                    throw new JsonException("Missing MCP response");
                }
                return Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            }
            var initialized = await Rpc("initialize", new { protocolVersion = version, capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, 1);
            version = initialized.GetProperty("result").GetProperty("protocolVersion").GetString() ?? version;
            await Rpc("notifications/initialized", new { }, null);
            var tools = await Rpc("tools/list", new { }, 2);
            return new JsonResult(new { protocolVersion = version, tools = tools.GetProperty("result").GetProperty("tools"), hasMore = tools.GetProperty("result").TryGetProperty("nextCursor", out _) });
        }
        catch (OperationCanceledException) { return Error("MCP 连接超时或已取消。", 504); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or System.Security.Cryptography.CryptographicException or ArgumentException)
        { return Error("MCP 连接失败，请检查地址、密钥以及服务是否支持 2025-11-25 Streamable HTTP 协议。", 502); }
    }
    public sealed record ChatInput(int ConversationId, int ProviderId, int? SkillId, string Message);

    private sealed record McpTool(string Name, string Description, JsonElement InputSchema, string Url, string Secret, string? Session, string ProtocolVersion);

    private async Task<(List<McpTool> Tools, List<string> Errors)> LoadMcpToolsAsync(CancellationToken cancellationToken)
    {
        var configurations = await db.AiConfigurations
            .Where(x => x.UserName == Owner && x.Kind == "mcp" && x.Enabled)
            .ToListAsync(cancellationToken);
        var tools = new List<McpTool>();
        var errors = new List<string>();
        foreach (var config in configurations)
        {
            try
            {
                var session = (string?)null;
                var version = "2025-06-18";
                async Task<JsonElement> Rpc(string method, object parameters, int id)
                {
                    if (!TryReadSecret(config, out string token)) throw new InvalidOperationException("??? MCP Token ??????? MCP ??????? Bearer Token");
                    LogMcpRequest(config.Name, config.Url, method, version, token);
                    using var request = new HttpRequestMessage(HttpMethod.Post, config.Url);
                    request.Headers.Accept.ParseAdd("application/json, text/event-stream");
                    if (token != "") request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    if (session != null) request.Headers.Add("Mcp-Session-Id", session);
                    request.Headers.Add("MCP-Protocol-Version", version);
                    request.Content = JsonContent.Create(new { jsonrpc = "2.0", id, method, @params = parameters });
                    using var response = await clients.CreateClient("AiChat").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                    logger.LogInformation("MCP response server={Server} method={Method} status={StatusCode} contentType={ContentType}", config.Name, method, (int)response.StatusCode, response.Content.Headers.ContentType?.MediaType ?? "");
                    if (!response.IsSuccessStatusCode)
                    {
                        var detail = (await response.Content.ReadAsStringAsync(cancellationToken)).Replace("\r", " ").Replace("\n", " ").Trim();
                        if (detail.Length > 300) detail = detail[..300];
                        logger.LogWarning("MCP error body server={Server} method={Method} body={Body}", config.Name, method, detail);
                        throw new InvalidOperationException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}: {detail}");
                    }
                    if (response.Headers.TryGetValues("Mcp-Session-Id", out var values)) session = values.FirstOrDefault();
                    var content = await response.Content.ReadAsStringAsync(cancellationToken);
                    if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
                    {
                        var data = string.Join("\n", content.Split('\n').Where(x => x.StartsWith("data:")).Select(x => x[5..].TrimStart()));
                        content = data;
                    }
                    using var document = JsonDocument.Parse(content);
                    var root = document.RootElement;
                    if (root.TryGetProperty("error", out var error)) throw new InvalidOperationException(error.ToString());
                    return root.Clone();
                }
                var initialized = await Rpc("initialize", new { protocolVersion = version, capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, 1);
                version = initialized.GetProperty("result").GetProperty("protocolVersion").GetString() ?? version;
                using (var notification = new HttpRequestMessage(HttpMethod.Post, config.Url))
                {
                    notification.Headers.Accept.ParseAdd("application/json, text/event-stream");
                    if (!TryReadSecret(config, out string notificationToken)) throw new InvalidOperationException("??? MCP Token ??????? MCP ??????? Bearer Token");
                    if (notificationToken != "") notification.Headers.Authorization = new AuthenticationHeaderValue("Bearer", notificationToken);
                    if (session != null) notification.Headers.Add("Mcp-Session-Id", session);
                    notification.Headers.Add("MCP-Protocol-Version", version);
                    notification.Content = JsonContent.Create(new { jsonrpc = "2.0", method = "notifications/initialized", @params = new { } });
                    using var ignored = await clients.CreateClient("AiChat").SendAsync(notification, cancellationToken);
                }
                var listed = await Rpc("tools/list", new { }, 2);
                if (!TryReadSecret(config, out string toolToken))
                    throw new InvalidOperationException("MCP Token 无法读取，请检查 Bearer Token");
                foreach (var tool in listed.GetProperty("result").GetProperty("tools").EnumerateArray())
                {
                    var name = tool.GetProperty("name").GetString();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    var schema = tool.TryGetProperty("inputSchema", out var inputSchema) ? inputSchema.Clone() : JsonSerializer.SerializeToElement(new { type = "object", properties = new { } });
                    tools.Add(new McpTool(name, tool.TryGetProperty("description", out var description) ? description.GetString() ?? "" : "", schema, config.Url, toolToken, session, version));
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or System.Security.Cryptography.CryptographicException or ArgumentException)
            {
                logger.LogError(ex, "MCP discovery failed server={Server} url={Url}", config.Name, config.Url);
                errors.Add($"{config.Name}: {ex.Message}");
            }
        }
        return (tools, errors);
    }

    private async Task<string> CallMcpToolAsync(McpTool tool, string arguments, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, tool.Url);
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        string toolToken = tool.Secret;
        if (toolToken != "") request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", toolToken);
        if (tool.Session != null) request.Headers.Add("Mcp-Session-Id", tool.Session);
        request.Headers.Add("MCP-Protocol-Version", tool.ProtocolVersion);
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);
        request.Content = JsonContent.Create(new { jsonrpc = "2.0", id = 3, method = "tools/call", @params = new { name = tool.Name, arguments = document.RootElement } });
        using var response = await clients.CreateClient("AiChat").SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
            content = string.Join("\n", content.Split('\n').Where(x => x.StartsWith("data:")).Select(x => x[5..].TrimStart()));
        using var result = JsonDocument.Parse(content);
        return result.RootElement.TryGetProperty("result", out var value) ? value.ToString() : result.RootElement.ToString();
    }

    public async Task<IActionResult> OnPostChatAsync([FromBody] ChatInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Message) || input.Message.Length > 16000) return Error("请输入消息，最多 16000 字。");
        var provider = await db.AiConfigurations.SingleOrDefaultAsync(x => x.Id == input.ProviderId && x.UserName == Owner && x.Kind == "provider" && x.Enabled);
        if (provider == null) return Error("请先配置并选择已启用的大模型服务。");
        var conversation = input.ConversationId == 0 ? new AiConversation { UserName = Owner, Title = input.Message[..Math.Min(40, input.Message.Length)] }
            : await db.AiConversations.SingleOrDefaultAsync(x => x.Id == input.ConversationId && x.UserName == Owner);
        if (conversation == null) return NotFound();
        var messages = new List<object>();
        if (input.SkillId is int skillId)
        {
            var skill = await db.AiConfigurations.SingleOrDefaultAsync(x => x.Id == skillId && x.UserName == Owner && x.Kind == "skill" && x.Enabled);
            if (skill == null) return Error("所选 Skill 不可用。");
            messages.Add(new { role = "system", content = skill.Content });
        }
        if (conversation.Id != 0)
        {
            var history = await db.AiMessages
                .Where(x => x.AiConversationId == conversation.Id && (x.Role == "user" || x.Role == "assistant"))
                .OrderByDescending(x => x.Id).Take(40).ToListAsync();
            messages.AddRange(history.AsEnumerable().Reverse().Select(x => new { role = x.Role, content = x.Content }));
        }
        messages.Add(new { role = "user", content = input.Message });
        try
        {
            var (mcpTools, mcpErrors) = await LoadMcpToolsAsync(HttpContext.RequestAborted);
            if (mcpErrors.Count > 0 && mcpTools.Count == 0)
            {
                var message = $"MT5 MCP 连接失败：{string.Join("；", mcpErrors)}。请检查 MCP 地址和 Bearer Token。";
                return await ChatErrorAsync(conversation, input.Message, message, 502);
            }
            if (mcpErrors.Count > 0)
                logger.LogWarning("Some MCP services are unavailable; continuing with {ToolCount} discovered tools: {Errors}", mcpTools.Count, string.Join("; ", mcpErrors));
            var toolMap = mcpTools.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
            var tools = mcpTools.Select(x => (object)new { type = "function", function = new { name = x.Name, description = x.Description, parameters = x.InputSchema } }).ToList();
            // 地址支持服务根路径、/v1 路径或完整的 chat/completions 地址。
            var endpoint = provider.Url.TrimEnd('/');
            if (!endpoint.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
                endpoint += endpoint.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) ? "/chat/completions" : "/v1/chat/completions";
            string? reply = null;
            for (var round = 0; round < 8 && reply == null; round++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                if (!TryReadSecret(provider, out var providerToken))
                    return await ChatErrorAsync(conversation, input.Message, "保存的 API Key 无法读取，请在配置管理中重新输入并保存。", 502);
                if (providerToken != "") request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", providerToken);
                object payload = tools.Count == 0 ? new { model = provider.Model, messages, stream = false } : new { model = provider.Model, messages, tools, stream = false };
                request.Content = JsonContent.Create(payload);
                using var response = await clients.CreateClient("AiChat").SendAsync(request, HttpContext.RequestAborted);
                var responseText = await response.Content.ReadAsStringAsync(HttpContext.RequestAborted);
                if (!response.IsSuccessStatusCode)
                {
                    var detail = responseText.Replace("\r", " ").Replace("\n", " ").Trim();
                    if (detail.Length > 500) detail = detail[..500];
                    return await ChatErrorAsync(conversation, input.Message, $"模型服务返回 HTTP {(int)response.StatusCode}：{detail}", 502);
                }
                using var json = JsonDocument.Parse(responseText);
                var assistant = json.RootElement.GetProperty("choices")[0].GetProperty("message");
                var content = assistant.TryGetProperty("content", out var assistantContent) && assistantContent.ValueKind != JsonValueKind.Null
                    ? assistantContent.ValueKind == JsonValueKind.String ? assistantContent.GetString() : assistantContent.ToString()
                    : null;
                var calls = assistant.TryGetProperty("tool_calls", out var toolCalls) && toolCalls.ValueKind == JsonValueKind.Array ? toolCalls : default;
                if (calls.ValueKind != JsonValueKind.Array || calls.GetArrayLength() == 0) { reply = content; break; }
                messages.Add(new { role = "assistant", content, tool_calls = calls });
                foreach (var call in calls.EnumerateArray())
                {
                    var function = call.GetProperty("function");
                    var name = function.GetProperty("name").GetString() ?? "";
                    var callId = call.GetProperty("id").GetString() ?? "";
                    var output = toolMap.TryGetValue(name, out var tool) ? await CallMcpToolAsync(tool, function.TryGetProperty("arguments", out var args) ? args.GetString() ?? "{}" : "{}", HttpContext.RequestAborted) : "未知 MCP 工具";
                    messages.Add(new { role = "tool", tool_call_id = callId, content = output });
                }
            }
            if (string.IsNullOrWhiteSpace(reply)) return await ChatErrorAsync(conversation, input.Message, "模型未返回文本内容。", 502);
            if (conversation.Id == 0) db.Add(conversation);
            conversation.Messages.Add(new AiMessage { Role = "user", Content = input.Message });
            conversation.Messages.Add(new AiMessage { Role = "assistant", Content = reply });
            await db.SaveChangesAsync();
            return new JsonResult(new { conversationId = conversation.Id, reply });
        }
        catch (OperationCanceledException) { return await ChatErrorAsync(conversation, input.Message, "请求超时或已取消，请重试。", 504); }
        catch (System.Security.Cryptography.CryptographicException)
        { return await ChatErrorAsync(conversation, input.Message, "保存的 API Key 无法解密，可能是服务重启后密钥环变化。请在配置管理中重新输入 API Key 并保存。", 502); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        { return await ChatErrorAsync(conversation, input.Message, $"调用失败：{ex.Message}", 502, ex); }
    }
}




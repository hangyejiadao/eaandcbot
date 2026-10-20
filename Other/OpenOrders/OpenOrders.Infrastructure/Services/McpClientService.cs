using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Infrastructure.Services;

/// <summary>统一处理 MCP 的 HTTP、SSE 和 stdio 传输。</summary>
public sealed class McpClientService(IHttpClientFactory clients)
{
    /// <summary>连接 MCP 服务并完成初始化与工具发现。</summary>
    public async Task<McpDiscoveryResult> DiscoverAsync(AiConfiguration configuration, string token, CancellationToken cancellationToken)
    {
        var type = string.IsNullOrWhiteSpace(configuration.Type) ? "http" : configuration.Type.Trim().ToLowerInvariant();
        return type switch
        {
            "http" => await DiscoverHttpAsync(configuration, token, cancellationToken),
            "sse" => await DiscoverSseAsync(configuration, token, cancellationToken),
            "stdio" => await DiscoverStdioAsync(configuration, cancellationToken),
            _ => throw new InvalidOperationException($"不支持的 MCP 类型：{configuration.Type}")
        };
    }

    /// <summary>按 MCP 类型初始化服务并调用指定工具。</summary>
    public async Task<JsonNode> CallToolAsync(AiConfiguration configuration, string token, string toolName, JsonElement arguments, CancellationToken cancellationToken)
    {
        var type = string.IsNullOrWhiteSpace(configuration.Type) ? "http" : configuration.Type.Trim().ToLowerInvariant();
        return type switch
        {
            "http" => await CallHttpToolAsync(configuration, token, toolName, arguments, cancellationToken),
            "sse" => await CallSseToolAsync(configuration, token, toolName, arguments, cancellationToken),
            "stdio" => await CallStdioToolAsync(configuration, toolName, arguments, cancellationToken),
            _ => throw new InvalidOperationException($"不支持的 MCP 类型：{configuration.Type}")
        };
    }

    private async Task<McpDiscoveryResult> DiscoverHttpAsync(AiConfiguration config, string token, CancellationToken ct)
    {
        using var client = CreateClient(config, token);
        var session = (string?)null;
        var initialized = await SendHttpAsync(client, config.Url, "initialize", new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, session, ct);
        session = initialized.SessionId;
        var version = initialized.Json?["result"]?["protocolVersion"]?.GetValue<string>() ?? "2025-06-18";
        await SendHttpAsync(client, config.Url, "notifications/initialized", new { }, session, ct, false, version);
        var listed = await SendHttpAsync(client, config.Url, "tools/list", new { }, session, ct, true, version);
        return ToResult(version, session, listed.Json);
    }

    private async Task<McpDiscoveryResult> DiscoverSseAsync(AiConfiguration config, string token, CancellationToken ct)
    {
        using var client = CreateClient(config, token);
        using var request = new HttpRequestMessage(HttpMethod.Get, config.Url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(ct));
        string? endpoint = null;
        while (endpoint is null && await reader.ReadLineAsync(ct) is string line)
            if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) endpoint = line[5..].Trim();
        if (string.IsNullOrWhiteSpace(endpoint)) throw new JsonException("SSE 未返回 MCP POST endpoint。");
        var postUrl = new Uri(new Uri(config.Url), endpoint);
        var initialized = await SendHttpAsync(client, postUrl.ToString(), "initialize", new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, null, ct);
        var version = initialized.Json?["result"]?["protocolVersion"]?.GetValue<string>() ?? "2025-06-18";
        await SendHttpAsync(client, postUrl.ToString(), "notifications/initialized", new { }, initialized.SessionId, ct, false, version);
        var listed = await SendHttpAsync(client, postUrl.ToString(), "tools/list", new { }, initialized.SessionId, ct, true, version);
        return ToResult(version, initialized.SessionId, listed.Json);
    }

    private async Task<McpDiscoveryResult> DiscoverStdioAsync(AiConfiguration config, CancellationToken ct)
    {
        var definition = JsonNode.Parse(string.IsNullOrWhiteSpace(config.Content) ? "{}" : config.Content)?.AsObject() ?? throw new JsonException("stdio 配置必须是 JSON 对象。");
        var command = definition["command"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(command)) throw new InvalidOperationException("stdio 配置缺少 command。");
        var args = definition["args"] is JsonArray array ? array.Select(x => x?.GetValue<string>() ?? "").ToList() : [];
        var environment = definition["env"] is JsonObject env ? env.ToDictionary(x => x.Key, x => x.Value?.GetValue<string>() ?? "") : new Dictionary<string, string>();
        using var process = StartProcess(command, args, environment);
        var initialized = await SendStdioAsync(process, "initialize", new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, ct);
        var version = initialized?["result"]?["protocolVersion"]?.GetValue<string>() ?? "2025-06-18";
        await SendStdioNotificationAsync(process, "notifications/initialized", ct);
        var listed = await SendStdioAsync(process, "tools/list", new { }, ct);
        return ToResult(version, null, listed);
    }

    private async Task<JsonNode> CallHttpToolAsync(AiConfiguration config, string token, string name, JsonElement arguments, CancellationToken ct)
    {
        using var client = CreateClient(config, token);
        var initialized = await SendHttpAsync(client, config.Url, "initialize", new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, null, ct);
        var version = initialized.Json?["result"]?["protocolVersion"]?.GetValue<string>() ?? "2025-06-18";
        await SendHttpAsync(client, config.Url, "notifications/initialized", new { }, initialized.SessionId, ct, false, version);
        var called = await SendHttpAsync(client, config.Url, "tools/call", new { name, arguments = JsonNode.Parse(arguments.GetRawText()) }, initialized.SessionId, ct, true, version);
        return called.Json?["result"]?.DeepClone() ?? called.Json?.DeepClone() ?? new JsonObject();
    }

    private async Task<JsonNode> CallSseToolAsync(AiConfiguration config, string token, string name, JsonElement arguments, CancellationToken ct)
    {
        using var client = CreateClient(config, token);
        using var request = new HttpRequestMessage(HttpMethod.Get, config.Url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(ct));
        string? endpoint = null;
        while (endpoint is null && await reader.ReadLineAsync(ct) is string line)
            if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) endpoint = line[5..].Trim();
        if (string.IsNullOrWhiteSpace(endpoint)) throw new JsonException("SSE 未返回 MCP POST endpoint。");
        var postUrl = new Uri(new Uri(config.Url), endpoint).ToString();
        var initialized = await SendHttpAsync(client, postUrl, "initialize", new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, null, ct);
        var version = initialized.Json?["result"]?["protocolVersion"]?.GetValue<string>() ?? "2025-06-18";
        await SendHttpAsync(client, postUrl, "notifications/initialized", new { }, initialized.SessionId, ct, false, version);
        var called = await SendHttpAsync(client, postUrl, "tools/call", new { name, arguments = JsonNode.Parse(arguments.GetRawText()) }, initialized.SessionId, ct, true, version);
        return called.Json?["result"]?.DeepClone() ?? called.Json?.DeepClone() ?? new JsonObject();
    }

    private async Task<JsonNode> CallStdioToolAsync(AiConfiguration config, string name, JsonElement arguments, CancellationToken ct)
    {
        var definition = JsonNode.Parse(string.IsNullOrWhiteSpace(config.Content) ? "{}" : config.Content)?.AsObject() ?? throw new JsonException("stdio 配置必须是 JSON 对象。");
        var command = definition["command"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(command)) throw new InvalidOperationException("stdio 配置缺少 command。");
        var args = definition["args"] is JsonArray array ? array.Select(x => x?.GetValue<string>() ?? "").ToList() : [];
        var environment = definition["env"] is JsonObject env ? env.ToDictionary(x => x.Key, x => x.Value?.GetValue<string>() ?? "") : new Dictionary<string, string>();
        using var process = StartProcess(command, args, environment);
        var initialized = await SendStdioAsync(process, "initialize", new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "OpenOrders", version = "1.0" } }, ct);
        await SendStdioNotificationAsync(process, "notifications/initialized", ct);
        var called = await SendStdioAsync(process, "tools/call", new { name, arguments = JsonNode.Parse(arguments.GetRawText()) }, ct);
        return called?["result"]?.DeepClone() ?? called?.DeepClone() ?? new JsonObject();
    }

    private HttpClient CreateClient(AiConfiguration config, string token) { var client = clients.CreateClient("AiChat"); client.DefaultRequestHeaders.Accept.Clear(); client.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/event-stream"); if (!string.IsNullOrWhiteSpace(token)) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token); return client; }
    private async Task<(JsonObject? Json, string? SessionId)> SendHttpAsync(HttpClient client, string url, string method, object parameters, string? session, CancellationToken ct, bool expectResponse = true, string protocol = "2025-06-18") { using var request = new HttpRequestMessage(HttpMethod.Post, url); request.Headers.Accept.ParseAdd("application/json, text/event-stream"); if (session is not null) request.Headers.TryAddWithoutValidation("Mcp-Session-Id", session); request.Headers.TryAddWithoutValidation("MCP-Protocol-Version", protocol); request.Content = new StringContent(JsonRpc(method, parameters, expectResponse).ToJsonString(), Encoding.UTF8, "application/json"); using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct); var body = await response.Content.ReadAsStringAsync(ct); response.EnsureSuccessStatusCode(); var nextSession = response.Headers.TryGetValues("Mcp-Session-Id", out var values) ? values.FirstOrDefault() : session; if (!expectResponse) return (null, nextSession); var json = ParseResponse(body); if (json is null) throw new JsonException("无法解析 MCP 响应。"); if (json["error"] is not null) throw new InvalidOperationException(json["error"]!.ToJsonString()); return (json, nextSession); }
    private static JsonObject? ParseResponse(string body)
    {
        foreach (var candidate in new[] { body, NormalizeEscapedSseNewLines(body) })
        {
            try
            {
                var json = JsonNode.Parse(candidate)?.AsObject();
                if (json is not null) return json;
            }
            catch (JsonException)
            {
                var data = candidate.Split('\n')
                    .Where(line => line.TrimStart().StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                    .Select(line => line[(line.IndexOf(':') + 1)..].TrimStart())
                    .ToArray();
                if (data.Length == 0) continue;
                try
                {
                    var json = JsonNode.Parse(string.Join("\n", data))?.AsObject();
                    if (json is not null) return json;
                }
                catch (JsonException)
                {
                    // SSE 数据可能被代理拆成多条 data 行，继续尝试下一个候选格式。
                }
            }
        }
        return null;
    }

    private static string NormalizeEscapedSseNewLines(string body)
    {
        if (!body.TrimStart().StartsWith("event:", StringComparison.OrdinalIgnoreCase) || !body.Contains("\\n", StringComparison.Ordinal))
            return body;
        return body.Replace("\\r", "\r", StringComparison.Ordinal).Replace("\\n", "\n", StringComparison.Ordinal);
    }
    private static JsonObject JsonRpc(string method, object parameters, bool withId) { var value = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method }; if (withId) value["id"] = Interlocked.Increment(ref _id); value["params"] = JsonSerializer.SerializeToNode(parameters); return value; }
    private static long _id;
    private static McpDiscoveryResult ToResult(string version, string? session, JsonObject? listed) { var tools = listed?["result"]?["tools"] is JsonArray array ? array.Select(x => x!.AsObject()).ToList() : []; return new(version, session, tools); }
    private static Process StartProcess(string command, IEnumerable<string> args, IDictionary<string, string> environment) { var info = new ProcessStartInfo(command) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }; foreach (var arg in args) info.ArgumentList.Add(arg); foreach (var item in environment) info.Environment[item.Key] = item.Value; return Process.Start(info) ?? throw new InvalidOperationException("无法启动 stdio MCP command。"); }
    private static async Task<JsonObject?> SendStdioAsync(Process process, string method, object parameters, CancellationToken ct) { var id = Interlocked.Increment(ref _id); var request = JsonRpcWithId(method, parameters, id); await process.StandardInput.WriteLineAsync(request.ToJsonString()); await process.StandardInput.FlushAsync(ct); while (await process.StandardOutput.ReadLineAsync(ct) is string line) { var json = JsonNode.Parse(line)?.AsObject(); if (json?["id"]?.GetValue<long>() == id) return json; } throw new JsonException("stdio MCP 未返回响应。"); }
    private static async Task SendStdioNotificationAsync(Process process, string method, CancellationToken ct) { await process.StandardInput.WriteLineAsync(JsonRpc(method, new { }, false).ToJsonString()); await process.StandardInput.FlushAsync(ct); }
    private static JsonObject JsonRpcWithId(string method, object parameters, long id) { var value = JsonRpc(method, parameters, false); value["id"] = id; return value; }
}

public sealed record McpDiscoveryResult(string ProtocolVersion, string? SessionId, IReadOnlyList<JsonObject> Tools);

using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

const string defaultConfig = ".mcp.json";
var configPath = GetOption(args, "--config") ?? defaultConfig;
var selectedServer = GetOption(args, "--server");
var timeoutSeconds = int.TryParse(GetOption(args, "--timeout"), out var parsedTimeout) && parsedTimeout > 0
    ? parsedTimeout
    : 20;

try
{
 
    var configurationPath = ResolveConfigPath(configPath);
    var configuration = await McpConfiguration.LoadAsync(configurationPath);
    var servers = selectedServer is null
        ? configuration.Servers
        : configuration.Servers.Where(x => string.Equals(x.Name, selectedServer, StringComparison.OrdinalIgnoreCase)).ToList();

    if (servers.Count == 0)
    {
        Console.Error.WriteLine($"未找到 MCP server：{selectedServer ?? "(全部)"}");
        return 2;
    }

    var successCount = 0;
    foreach (var server in servers)
    {
        Console.WriteLine($"[{server.Name}] type={server.Type}, endpoint={server.Url ?? server.Command ?? "(未配置)"}");
        try
        {
            var result = await McpProbe.RunAsync(server, TimeSpan.FromSeconds(timeoutSeconds));
            Console.WriteLine(result.Format());
            successCount += result.Success ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  失败：{ex.GetType().Name}: {ex.Message}");
        }
    }

    Console.WriteLine($"结果：{successCount}/{servers.Count} 个 server 调用成功。");
    return successCount == servers.Count ? 0 : 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"配置或程序错误：{ex.Message}");
    return 2;
}

static string? GetOption(string[] arguments, string name)
{
    var index = Array.FindIndex(arguments, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
    return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
}

static string ResolveConfigPath(string configuredPath)
{
    var candidates = configuredPath == defaultConfig
        ? new[] { ".mcp.json", "mcp.json", "config.mcp.json" }
        : new[] { configuredPath };
    foreach (var candidate in candidates)
    {
        var path = Path.GetFullPath(candidate, Directory.GetCurrentDirectory());
        if (File.Exists(path)) return path;
    }
    return Path.GetFullPath(configuredPath, Directory.GetCurrentDirectory());
}

sealed record ProbeResult(bool Success, string? ProtocolVersion, int ToolCount, string? Detail)
{
    public string Format() => Success
        ? $"  成功：protocol={ProtocolVersion ?? "未知"}, tools/list 数量={ToolCount}"
        : $"  失败：{Detail}";
}

sealed class McpServer
{
    public required string Name { get; init; }
    public string Type { get; init; } = "http";
    public string? Url { get; init; }
    public Dictionary<string, string> Headers { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string? Command { get; init; }
    public List<string> Args { get; init; } = [];
    public Dictionary<string, string> Environment { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

static class McpConfiguration
{
    public static async Task<McpConfigurationData> LoadAsync(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"找不到配置文件：{path}");

        var text = await File.ReadAllTextAsync(path);
        if (path.EndsWith(".toml", StringComparison.OrdinalIgnoreCase))
            return ParseToml(text);

        var root = JsonNode.Parse(text)?.AsObject() ?? throw new InvalidDataException("JSON 配置为空或格式错误。");
        var servers = new List<McpServer>();
        if (root["mcpServers"] is JsonObject jsonServers)
        {
            foreach (var item in jsonServers)
                servers.Add(ParseServer(item.Key, item.Value?.AsObject() ?? new JsonObject()));
        }
        return new McpConfigurationData(servers);
    }

    private static McpServer ParseServer(string name, JsonObject value)
    {
        var headers = value["headers"] is JsonObject headerObject
            ? headerObject.ToDictionary(x => x.Key, x => x.Value?.GetValue<string>() ?? "", StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var server = new McpServer { Name = name, Type = value["type"]?.GetValue<string>() ?? "http", Url = value["url"]?.GetValue<string>(), Command = value["command"]?.GetValue<string>(), Headers = headers };
        if (value["args"] is JsonArray args) server.Args.AddRange(args.Select(x => x?.GetValue<string>() ?? ""));
        if (value["env"] is JsonObject env) foreach (var item in env) server.Environment[item.Key] = item.Value?.GetValue<string>() ?? "";
        return server;
    }

    private static McpConfigurationData ParseToml(string text)
    {
        var servers = new List<McpServer>();
        string? current = null;
        var values = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Split('#')[0].Trim();
            if (line.StartsWith("[mcp_servers.") && line.EndsWith(']')) { current = line[13..^1]; values[current] = new(StringComparer.OrdinalIgnoreCase); continue; }
            if (current is null || !line.Contains('=')) continue;
            var parts = line.Split('=', 2); values[current][parts[0].Trim()] = Unquote(parts[1].Trim());
        }
        foreach (var item in values)
        {
            var v = item.Value;
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (v.TryGetValue("http_headers", out var headerText))
            {
                var match = System.Text.RegularExpressions.Regex.Match(headerText, "Authorization\\s*=\\s*[\\\"']([^\\\"']+)");
                if (match.Success) headers["Authorization"] = match.Groups[1].Value;
            }
            servers.Add(new McpServer { Name = item.Key, Type = "http", Url = v.GetValueOrDefault("url"), Headers = headers });
        }
        return new McpConfigurationData(servers);
    }

    private static string Unquote(string value) => value.Trim().Trim('"', '\'');
}

record McpConfigurationData(List<McpServer> Servers);

static class McpProbe
{
    public static Task<ProbeResult> RunAsync(McpServer server, TimeSpan timeout) => server.Type.ToLowerInvariant() switch
    {
        "http" => RunHttpAsync(server, timeout),
        "sse" => RunSseAsync(server, timeout),
        "stdio" => RunStdioAsync(server, timeout),
        _ => Task.FromResult(new ProbeResult(false, null, 0, $"不支持的 type：{server.Type}"))
    };

    private static async Task<ProbeResult> RunHttpAsync(McpServer server, TimeSpan timeout)
    {
        using var client = CreateClient(server, timeout);
        var initialize = await SendJsonRpcAsync(client, server.Url!, "initialize", new { protocolVersion = "2025-03-26", capabilities = new { }, clientInfo = new { name = "mcp-tester", version = "1.0.0" } });
        if (initialize.Response is null) return new(false, null, 0, initialize.Error);
        if (initialize.SessionId is not null) client.DefaultRequestHeaders.TryAddWithoutValidation("Mcp-Session-Id", initialize.SessionId);
        await SendNotificationAsync(client, server.Url!, "notifications/initialized");
        if (initialize.ProtocolVersion is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("MCP-Protocol-Version", initialize.ProtocolVersion);
        var tools = await SendJsonRpcAsync(client, server.Url!, "tools/list", new { });
        return ParseResult(initialize.Response, tools.Response, tools.Error);
    }

    private static async Task<ProbeResult> RunSseAsync(McpServer server, TimeSpan timeout)
    {
        using var client = CreateClient(server, timeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, server.Url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);
        string? endpoint = null;
        for (var i = 0; i < 40 && endpoint is null; i++)
        {
            var line = await reader.ReadLineAsync();
            if (line is null) break;
            if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) endpoint = line[5..].Trim();
        }
        if (string.IsNullOrWhiteSpace(endpoint)) return new(false, null, 0, "SSE 未返回 MCP POST endpoint。");
        var initialize = await SendJsonRpcAsync(client, new Uri(new Uri(server.Url!), endpoint), "initialize", new { protocolVersion = "2025-03-26", capabilities = new { }, clientInfo = new { name = "mcp-tester", version = "1.0.0" } });
        return ParseResult(initialize.Response, null, initialize.Error);
    }

    private static async Task<ProbeResult> RunStdioAsync(McpServer server, TimeSpan timeout)
    {
        if (string.IsNullOrWhiteSpace(server.Command)) return new(false, null, 0, "stdio 缺少 command。");
        var psi = new ProcessStartInfo(server.Command) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var arg in server.Args) psi.ArgumentList.Add(arg);
        foreach (var item in server.Environment) psi.Environment[item.Key] = item.Value;
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 stdio command。");
        var request = Rpc("initialize", new { protocolVersion = "2025-03-26", capabilities = new { }, clientInfo = new { name = "mcp-tester", version = "1.0.0" } });
        await process.StandardInput.WriteLineAsync(request.ToJsonString()); await process.StandardInput.FlushAsync();
        using var cancellation = new CancellationTokenSource(timeout);
        var line = await process.StandardOutput.ReadLineAsync(cancellation.Token);
        if (line is null) return new(false, null, 0, "stdio 未返回 initialize 响应。");
        var response = JsonNode.Parse(line)?.AsObject();
        return ParseResult(response, null, response?["error"]?.ToJsonString());
    }

    private static HttpClient CreateClient(McpServer server, TimeSpan timeout) { var client = new HttpClient { Timeout = timeout }; client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json")); client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream")); foreach (var h in server.Headers) client.DefaultRequestHeaders.TryAddWithoutValidation(h.Key, h.Value); return client; }
    private static async Task SendNotificationAsync(HttpClient client, string url, string method) { using var content = new StringContent(Rpc(method, null, false).ToJsonString(), Encoding.UTF8, "application/json"); using var response = await client.PostAsync(url, content); if (!response.IsSuccessStatusCode) { var body = await response.Content.ReadAsStringAsync(); throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {body[..Math.Min(body.Length, 300)]}"); } }
    private static async Task<(JsonObject? Response, string? Error, string? SessionId, string? ProtocolVersion)> SendJsonRpcAsync(HttpClient client, string url, string method, object? parameters) => await SendJsonRpcAsync(client, new Uri(url), method, parameters);
    private static async Task<(JsonObject? Response, string? Error, string? SessionId, string? ProtocolVersion)> SendJsonRpcAsync(HttpClient client, Uri url, string method, object? parameters) { using var content = new StringContent(Rpc(method, parameters).ToJsonString(), Encoding.UTF8, "application/json"); using var response = await client.PostAsync(url, content); var body = await response.Content.ReadAsStringAsync(); var session = response.Headers.TryGetValues("Mcp-Session-Id", out var values) ? values.FirstOrDefault() : null; if (!response.IsSuccessStatusCode) return (null, $"HTTP {(int)response.StatusCode}: {body[..Math.Min(body.Length, 300)]}", session, null); var parsed = ParseJsonResponse(body); if (parsed is null) return (null, $"无法解析 MCP 响应：{body[..Math.Min(body.Length, 500)]}", session, null); var protocol = parsed["result"]?["protocolVersion"]?.GetValue<string>(); return (parsed, null, session, protocol); }
    private static JsonObject? ParseJsonResponse(string body)
    {
        try { return JsonNode.Parse(body)?.AsObject(); }
        catch (JsonException)
        {
            var dataLines = body.Split('\n').Where(x => x.TrimStart().StartsWith("data:", StringComparison.OrdinalIgnoreCase)).Select(x => x[(x.IndexOf(':') + 1)..].Trim()).Where(x => x.Length > 0).ToArray();
            var joined = string.Join("\n", dataLines);
            try { var parsedJoined = JsonNode.Parse(joined)?.AsObject(); if (parsedJoined is not null) return parsedJoined; } catch (JsonException) { }
            foreach (var candidate in dataLines)
            {
                try { var parsed = JsonNode.Parse(candidate)?.AsObject(); if (parsed is not null) return parsed; } catch (JsonException) { }
            }
            return null;
        }
    }
    private static long _requestId;
    private static JsonObject Rpc(string method, object? parameters, bool withId = true) { var request = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method }; if (withId) request["id"] = Interlocked.Increment(ref _requestId); if (parameters is not null) request["params"] = JsonSerializer.SerializeToNode(parameters); return request; }
    private static ProbeResult ParseResult(JsonObject? initialize, JsonObject? tools, string? error) { if (initialize is null) return new(false, null, 0, error ?? "initialize 无响应。"); if (initialize["error"] is not null) return new(false, null, 0, initialize["error"]!.ToJsonString()); if (tools is null) return new(false, null, 0, error ?? "tools/list 无响应。"); if (tools["error"] is not null) return new(false, null, 0, tools["error"]!.ToJsonString()); var protocol = initialize["result"]?["protocolVersion"]?.GetValue<string>(); var count = tools["result"]?["tools"] is JsonArray list ? list.Count : 0; return new(true, protocol, count, null); }
}

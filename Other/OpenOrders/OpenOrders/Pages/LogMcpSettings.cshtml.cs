using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Pages;

/// <summary>
/// 日志 MCP 配置页：维护 /mcp/logs 端点的远程访问开关与 Bearer 令牌（存数据库、改完即时生效），
/// 并提供连接测试与可直接粘贴到 MCP 客户端的配置 JSON。
/// </summary>
/// <param name="database">主数据库上下文，用于读写日志 MCP 设置。</param>
/// <param name="clients">HTTP 客户端工厂，连接测试时调用本机回环的 MCP 端点。</param>
/// <param name="logger">当前页面日志。</param>
[Authorize]
public sealed class LogMcpSettingsModel(
    OpenOrdersDbContext database,
    IHttpClientFactory clients,
    ILogger<LogMcpSettingsModel> logger) : PageModel
{
    /// <summary>页面顶部错误提示；无错误时为空。</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>页面顶部成功提示；无提示时为空。</summary>
    public string? SuccessMessage { get; private set; }

    /// <summary>连接测试结果文本；未测试时为空。</summary>
    public string? TestResult { get; private set; }

    /// <summary>数据库中是否已有日志 MCP 设置行。</summary>
    public bool HasSettings { get; private set; }

    /// <summary>已保存令牌的掩码展示（前 6 位 + … + 后 4 位）；未配置令牌时为空。</summary>
    public string? MaskedToken { get; private set; }

    /// <summary>最近一次保存设置的操作者与北京时间的展示文本；未保存过时为空。</summary>
    public string? UpdatedText { get; private set; }

    /// <summary>日志 MCP 端点的完整地址（按当前请求拼出），供页面展示与生成客户端配置。</summary>
    public string EndpointUrl { get; private set; } = string.Empty;

    /// <summary>可直接粘贴到 MCP 客户端的配置 JSON；尚未保存令牌时为空。</summary>
    public string? ClientConfigJson { get; private set; }

    /// <summary>是否允许携带令牌的远程访问。</summary>
    [BindProperty]
    public bool Enabled { get; set; }

    /// <summary>远程访问的 Bearer 令牌；保存时两端空白会被去掉，清空并保存等于关闭远程令牌访问。</summary>
    [BindProperty]
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>
    /// 打开页面时加载当前设置并回填表单。
    /// </summary>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>完成加载的任务。</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        LogMcpSettings.Current current = await LogMcpSettings.GetAsync(database, cancellationToken);
        Enabled = current.Enabled;
        AccessToken = current.AccessToken;
        ApplyDisplay(current);
    }

    /// <summary>
    /// 保存表单中的启用开关与令牌；令牌超过 128 个字符时拒绝保存并保留用户输入。
    /// </summary>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>重新渲染后的页面结果。</returns>
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        string token = (AccessToken ?? string.Empty).Trim();
        LogMcpSettings.Current current = await LogMcpSettings.GetAsync(database, cancellationToken);
        if (token.Length > 128)
        {
            ErrorMessage = "令牌长度不能超过 128 个字符。";
            ApplyDisplay(current);
            return Page();
        }

        string userName = User.Identity?.Name ?? string.Empty;
        await LogMcpSettings.SaveAsync(database, userName, token, Enabled, cancellationToken);
        SuccessMessage = "日志 MCP 设置已保存，即时生效。";
        current = await LogMcpSettings.GetAsync(database, cancellationToken);
        Enabled = current.Enabled;
        AccessToken = current.AccessToken;
        ApplyDisplay(current);
        return Page();
    }

    /// <summary>
    /// 生成一个新的随机令牌并立即保存，同时打开远程访问开关；旧令牌随即失效。
    /// </summary>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>重新渲染后的页面结果。</returns>
    public async Task<IActionResult> OnPostGenerateAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        string token = LogMcpSettings.GenerateToken();
        await LogMcpSettings.SaveAsync(database, userName, token, true, cancellationToken);
        SuccessMessage = "已生成新令牌并启用远程访问，旧令牌即时失效；请把下方客户端配置更新到你的 MCP 客户端。";
        LogMcpSettings.Current current = await LogMcpSettings.GetAsync(database, cancellationToken);
        Enabled = current.Enabled;
        AccessToken = current.AccessToken;
        ApplyDisplay(current);
        return Page();
    }

    /// <summary>
    /// 测试已保存设置下的端点连通性：经本机回环依次调用 initialize 与 tools/list，
    /// 并汇总远程访问开关与令牌配置状态。回环来源本身免令牌校验，令牌是否正确靠客户端实连验证，
    /// 本测试只证明端点存活、协议正常且工具齐全。
    /// </summary>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>重新渲染后的页面结果。</returns>
    public async Task<IActionResult> OnPostTestAsync(CancellationToken cancellationToken)
    {
        LogMcpSettings.Current current = await LogMcpSettings.GetAsync(database, cancellationToken);
        Enabled = current.Enabled;
        AccessToken = current.AccessToken;
        ApplyDisplay(current);
        if (!current.HasRow)
        {
            TestResult = "尚未保存任何设置：请先在上方保存令牌或点「生成新令牌」。";
            return Page();
        }

        try
        {
            TestResult = await TestEndpointAsync(current, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "日志 MCP 配置页连接测试失败");
            TestResult = "连接测试失败：无法访问本机回环的 MCP 端点，请确认站点正在运行后重试。";
        }

        return Page();
    }

    /// <summary>
    /// 向回环端点发送 initialize 与 tools/list 两个 JSON-RPC 请求并汇总结果文本。
    /// </summary>
    /// <param name="current">当前已保存的日志 MCP 设置。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>可读的测试结果文本。</returns>
    private async Task<string> TestEndpointAsync(LogMcpSettings.Current current, CancellationToken cancellationToken)
    {
        int port = Request.Host.Port ?? (Request.IsHttps ? 443 : 80);
        string loopbackUrl = $"http://127.0.0.1:{port}/mcp/logs";
        using HttpClient client = clients.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(15);
        JsonObject? initialize = await SendRpcAsync(client, loopbackUrl, current.AccessToken, 1, "initialize", cancellationToken);
        string serverName = initialize?["serverInfo"]?["name"]?.GetValue<string>() ?? "未知";
        string serverVersion = initialize?["serverInfo"]?["version"]?.GetValue<string>() ?? "未知";
        JsonObject? toolsResult = await SendRpcAsync(client, loopbackUrl, current.AccessToken, 2, "tools/list", cancellationToken);
        var toolNames = new List<string>();
        if (toolsResult?["tools"] is JsonArray tools)
        {
            foreach (JsonNode? tool in tools)
            {
                string? name = tool?["name"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(name))
                {
                    toolNames.Add(name);
                }
            }
        }

        string remoteState = current.Enabled ? "已启用" : "未启用（当前仅本机回环可访问）";
        string tokenState = string.IsNullOrWhiteSpace(current.AccessToken) ? "未配置（远程请求会被拒绝）" : "已配置";
        return $"连接测试通过：端点可达，服务端 {serverName} {serverVersion}，工具 {toolNames.Count} 个（{string.Join("、", toolNames)}）。远程访问{remoteState}，令牌{tokenState}。";
    }

    /// <summary>
    /// 发送一个 JSON-RPC 请求到日志 MCP 端点并解析 result 对象；initialize 携带最小客户端信息，其余方法无参数。
    /// </summary>
    /// <param name="client">HTTP 客户端。</param>
    /// <param name="url">端点地址（本机回环）。</param>
    /// <param name="accessToken">已保存的访问令牌；为空时不带 Authorization 头。</param>
    /// <param name="id">JSON-RPC 请求编号。</param>
    /// <param name="method">JSON-RPC 方法名。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>响应中的 result 对象；结构异常时返回 <see langword="null"/>。</returns>
    private static async Task<JsonObject?> SendRpcAsync(
        HttpClient client,
        string url,
        string accessToken,
        int id,
        string method,
        CancellationToken cancellationToken)
    {
        var payload = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["method"] = method
        };
        if (method == "initialize")
        {
            payload["params"] = new JsonObject
            {
                ["protocolVersion"] = "2025-06-18",
                ["capabilities"] = new JsonObject(),
                ["clientInfo"] = new JsonObject
                {
                    ["name"] = "openorders-logmcp-settings",
                    ["version"] = "1.0"
                }
            };
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
        }

        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        JsonNode? node = JsonNode.Parse(body);
        return node?["result"] as JsonObject;
    }

    /// <summary>
    /// 按当前设置刷新页面展示字段：端点地址、令牌掩码、最近保存信息与客户端配置 JSON。
    /// </summary>
    /// <param name="current">当前已保存的日志 MCP 设置。</param>
    private void ApplyDisplay(LogMcpSettings.Current current)
    {
        HasSettings = current.HasRow;
        EndpointUrl = $"{Request.Scheme}://{Request.Host}/mcp/logs";
        MaskedToken = MaskToken(current.AccessToken);
        if (current.UpdatedUtc is DateTime updatedUtc)
        {
            string when = (updatedUtc + TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm:ss");
            UpdatedText = $"由 {current.UpdatedBy} 于 {when}（北京时间）保存";
        }
        else
        {
            UpdatedText = null;
        }

        if (string.IsNullOrWhiteSpace(current.AccessToken))
        {
            ClientConfigJson = null;
            return;
        }

        var headers = new JsonObject
        {
            ["Authorization"] = "Bearer " + current.AccessToken.Trim()
        };
        var server = new JsonObject
        {
            ["url"] = EndpointUrl,
            ["headers"] = headers
        };
        var root = new JsonObject
        {
            ["mcpServers"] = new JsonObject
            {
                ["openorders-logs"] = server
            }
        };
        ClientConfigJson = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// 把令牌掩码为前 6 位 + 省略号 + 后 4 位；太短的令牌只显示已配置字样用的通用掩码。
    /// </summary>
    /// <param name="token">原始令牌；可为空。</param>
    /// <returns>掩码文本；令牌为空时返回 <see langword="null"/>。</returns>
    private static string? MaskToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        string value = token.Trim();
        if (value.Length <= 10)
        {
            return "••••••";
        }

        return value[..6] + "…" + value[^4..];
    }
}

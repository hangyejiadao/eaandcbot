using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using NetMQ;
using NetMQ.Sockets;

namespace OpenOrders.Pages;

/// <summary>
/// 提供无需登录即可访问的行情分析页面，并从当前 EA 获取已收盘 K 线对应的指标数据。
/// </summary>
[AllowAnonymous]
public sealed class MarketAnalysisModel : PageModel
{
    /// <summary>
    /// 单次 EA 发送或接收操作允许等待的最长时间。
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 提供 EA NetMQ 地址等应用配置。
    /// </summary>
    private readonly IConfiguration _configuration;

    /// <summary>
    /// 记录 EA 离线、超时和无效响应等行情读取异常。
    /// </summary>
    private readonly ILogger<MarketAnalysisModel> _logger;

    /// <summary>
    /// 获取或设置当前选择的交易品种。
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string Symbol { get; set; } = string.Empty;

    /// <summary>
    /// 获取配置中允许查询的交易品种选项。
    /// </summary>
    public IReadOnlyList<SelectListItem> SymbolOptions { get; private set; }
        = Array.Empty<SelectListItem>();

    /// <summary>
    /// 初始化行情分析页面模型。
    /// </summary>
    /// <param name="configuration">包含 EA NetMQ 地址的应用配置。</param>
    /// <param name="logger">行情分析日志记录器。</param>
    public MarketAnalysisModel(
        IConfiguration configuration,
        ILogger<MarketAnalysisModel> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// 初始化行情分析页面的品种选项，并选择查询参数指定的品种。
    /// </summary>
    public void OnGet()
    {
        IReadOnlyList<string> configuredSymbols = GetConfiguredSymbols();
        Symbol = ResolveConfiguredSymbol(Symbol, configuredSymbols)
            ?? configuredSymbols.FirstOrDefault()
            ?? string.Empty;

        SymbolOptions = configuredSymbols
            .Select(symbol => new SelectListItem(
                symbol,
                symbol,
                string.Equals(symbol, Symbol, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    }

    /// <summary>
    /// 异步读取指定品种的 EA 指标 JSON，供页面进行多周期统计。
    /// </summary>
    /// <param name="symbol">配置中允许查询的交易品种。</param>
    /// <returns>EA 指标数组；失败时返回带中文错误信息的 JSON。</returns>
    public async Task<IActionResult> OnGetDataAsync(string? symbol)
    {
        Response.Headers.CacheControl = "no-store";

        IReadOnlyList<string> configuredSymbols = GetConfiguredSymbols();
        if (configuredSymbols.Count == 0)
        {
            return CreateErrorResponse(
                "尚未配置可查询的交易品种。",
                StatusCodes.Status503ServiceUnavailable);
        }

        string? selectedSymbol = ResolveConfiguredSymbol(symbol, configuredSymbols);
        if (selectedSymbol is null)
        {
            return CreateErrorResponse(
                "请选择配置中存在的交易品种。",
                StatusCodes.Status400BadRequest);
        }

        try
        {
            string payload = await Task.Run(
                () => RequestIndicatorPayload(selectedSymbol),
                HttpContext.RequestAborted);

            ValidateIndicatorPayload(payload, selectedSymbol);
            return Content(payload, "application/json; charset=utf-8");
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            return new StatusCodeResult(499);
        }
        catch (TimeoutException exception)
        {
            _logger.LogWarning(
                "EA indicator request timed out for {Symbol}: {Message}",
                selectedSymbol,
                exception.Message);
            return CreateErrorResponse(
                $"EA 未在 3 秒内返回 {selectedSymbol} 的指标数据，请确认 EA 已启动且端口配置正确。",
                StatusCodes.Status503ServiceUnavailable);
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "EA returned invalid indicator JSON.");
            return CreateErrorResponse(
                "EA 返回的指标数据格式无效，请检查 EA 日志。",
                StatusCodes.Status502BadGateway);
        }
        catch (InvalidOperationException exception)
        {
            _logger.LogError(exception, "Market analysis data source is not configured correctly.");
            return CreateErrorResponse(
                exception.Message,
                StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to retrieve indicator data from EA.");
            return CreateErrorResponse(
                "读取 EA 指标数据失败，请稍后重试。",
                StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// 通过独立 NetMQ 请求套接字读取一次指定品种的 EA 指标响应。
    /// </summary>
    /// <param name="symbol">已经通过配置白名单校验的交易品种。</param>
    /// <returns>EA 返回的原始 JSON 文本。</returns>
    /// <exception cref="InvalidOperationException">未配置 EA 地址或 EA 返回空响应时抛出。</exception>
    /// <exception cref="TimeoutException">发送或接收超过限定时间时抛出。</exception>
    private string RequestIndicatorPayload(string symbol)
    {
        string endpoint = _configuration["Url"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            throw new InvalidOperationException("行情数据源尚未配置。");
        }

        using var client = new RequestSocket(endpoint);
        client.Options.Linger = TimeSpan.Zero;

        string request = $"{StringConsts.GetIndicatorData()}?Symbol={symbol}";
        if (!client.TrySendFrame(RequestTimeout, request))
        {
            throw new TimeoutException("Sending the indicator request to EA timed out.");
        }

        if (!client.TryReceiveFrameString(RequestTimeout, out string? payload))
        {
            throw new TimeoutException("Receiving the indicator response from EA timed out.");
        }

        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new InvalidOperationException("EA 未返回指标数据。");
        }

        return payload;
    }

    /// <summary>
    /// 验证 EA 响应是非空的指标 JSON 数组。
    /// </summary>
    /// <param name="payload">EA 返回的 JSON 文本。</param>
    /// <param name="symbol">本次请求的交易品种。</param>
    /// <exception cref="InvalidOperationException">EA 无法订阅指定品种时抛出。</exception>
    /// <exception cref="JsonException">响应不是 JSON 数组时抛出。</exception>
    private static void ValidateIndicatorPayload(string payload, string symbol)
    {
        using JsonDocument document = JsonDocument.Parse(payload);
        if (document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("Error", out JsonElement error)
            && string.Equals(
                error.GetString(),
                "SymbolUnavailable",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"EA 无法订阅交易品种 {symbol}。");
        }

        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("The EA indicator response must be a JSON array.");
        }
    }

    /// <summary>
    /// 读取并去重配置中允许查询的交易品种。
    /// </summary>
    /// <returns>保持配置顺序的非空交易品种集合。</returns>
    private IReadOnlyList<string> GetConfiguredSymbols()
    {
        return (_configuration
                .GetSection("TradeSettings:Symbols")
                .Get<string[]>()
                ?? Array.Empty<string>())
            .Where(symbol => !string.IsNullOrWhiteSpace(symbol))
            .Select(symbol => symbol.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// 将请求品种解析为配置中的标准名称。
    /// </summary>
    /// <param name="requestedSymbol">页面或接口传入的交易品种。</param>
    /// <param name="configuredSymbols">配置中允许查询的交易品种。</param>
    /// <returns>匹配的标准品种名称；未匹配时返回 <see langword="null"/>。</returns>
    private static string? ResolveConfiguredSymbol(
        string? requestedSymbol,
        IReadOnlyList<string> configuredSymbols)
    {
        if (string.IsNullOrWhiteSpace(requestedSymbol))
        {
            return null;
        }

        return configuredSymbols.FirstOrDefault(symbol =>
            string.Equals(
                symbol,
                requestedSymbol.Trim(),
                StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 创建不会暴露内部异常细节的 JSON 错误响应。
    /// </summary>
    /// <param name="message">展示给当前访问用户的错误信息。</param>
    /// <param name="statusCode">HTTP 错误状态码。</param>
    /// <returns>包含错误信息的 JSON 响应。</returns>
    private static JsonResult CreateErrorResponse(string message, int statusCode)
    {
        return new JsonResult(new { error = message })
        {
            StatusCode = statusCode
        };
    }
}

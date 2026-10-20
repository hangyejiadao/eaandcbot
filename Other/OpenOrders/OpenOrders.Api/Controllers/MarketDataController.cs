using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetMQ;
using NetMQ.Sockets;

namespace OpenOrders.Api.Controllers;

/// <summary>从 EA 行情端点读取可交易品种和指标数据。</summary>
/// <param name="configuration">包含 EA NetMQ 地址和品种白名单的配置。</param>
/// <param name="logger">行情读取诊断日志。</param>
public sealed class MarketDataController(
    IConfiguration configuration,
    ILogger<MarketDataController> logger) : ControllerBase
{
    /// <summary>单次 EA 请求允许等待的最长时间。</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>读取配置中允许查询的交易品种。</summary>
    /// <returns>去重且保持配置顺序的交易品种。</returns>
    [HttpGet("api/market/symbols")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetSymbols()
    {
        return Ok(GetConfiguredSymbols());
    }

    /// <summary>从 EA 读取指定品种的多周期指标 JSON。</summary>
    /// <param name="symbol">需要查询的交易品种。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>EA 原始 JSON 数组；请求失败时返回脱敏错误。</returns>
    [HttpGet("api/market/indicators")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetIndicators(
        [FromQuery] string? symbol,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<string> configuredSymbols = GetConfiguredSymbols();
        if (configuredSymbols.Count == 0)
        {
            return Problem("尚未配置可查询的交易品种。", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        string? selectedSymbol = ResolveConfiguredSymbol(symbol, configuredSymbols);
        if (selectedSymbol == null)
        {
            return Problem("请选择配置中存在的交易品种。", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            string payload = await Task.Run(
                () => RequestIndicatorPayload(selectedSymbol),
                cancellationToken);
            ValidateIndicatorPayload(payload, selectedSymbol);
            return Content(payload, "application/json; charset=utf-8");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(499);
        }
        catch (TimeoutException exception)
        {
            logger.LogError(
                "EA indicator request timed out for {Symbol}: {Message}",
                selectedSymbol,
                exception.Message);
            return Problem(
                $"EA 未在 3 秒内返回 {selectedSymbol} 的指标数据，请确认 EA 已启动且端口配置正确。",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "EA returned invalid indicator JSON.");
            return Problem("EA 返回的指标数据格式无效，请检查 EA 日志。", statusCode: StatusCodes.Status502BadGateway);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Market analysis data source is not configured correctly.");
            return Problem(exception.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to retrieve indicator data from EA.");
            return Problem("读取 EA 指标数据失败，请稍后重试。", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>通过独立 NetMQ 请求套接字读取一次指定品种的 EA 指标响应。</summary>
    /// <param name="symbol">已经通过配置白名单校验的交易品种。</param>
    /// <returns>EA 返回的原始 JSON 文本。</returns>
    /// <exception cref="InvalidOperationException">未配置 EA 地址或 EA 返回空响应时抛出。</exception>
    /// <exception cref="TimeoutException">发送或接收超过限定时间时抛出。</exception>
    private string RequestIndicatorPayload(string symbol)
    {
        string endpoint = configuration["Url"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            throw new InvalidOperationException("行情数据源尚未配置。");
        }

        using var client = new RequestSocket(endpoint);
        client.Options.Linger = TimeSpan.Zero;
        string request = $"/api/GetIndicatorData?Symbol={Uri.EscapeDataString(symbol)}";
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

    /// <summary>验证 EA 响应是非空 JSON 数组，并识别品种不可用错误。</summary>
    /// <param name="payload">EA 返回的 JSON 文本。</param>
    /// <param name="symbol">本次请求的交易品种。</param>
    /// <exception cref="InvalidOperationException">EA 无法订阅指定品种时抛出。</exception>
    /// <exception cref="JsonException">响应不是 JSON 数组时抛出。</exception>
    private static void ValidateIndicatorPayload(string payload, string symbol)
    {
        using JsonDocument document = JsonDocument.Parse(payload);
        if (document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("Error", out JsonElement error)
            && string.Equals(error.GetString(), "SymbolUnavailable", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"EA 无法订阅交易品种 {symbol}。");
        }

        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("The EA indicator response must be a JSON array.");
        }
    }

    /// <summary>读取并去重配置中允许查询的交易品种。</summary>
    /// <returns>保持配置顺序的非空交易品种集合。</returns>
    private IReadOnlyList<string> GetConfiguredSymbols()
    {
        return (configuration.GetSection("TradeSettings:Symbols").Get<string[]>() ?? Array.Empty<string>())
            .Where(symbol => !string.IsNullOrWhiteSpace(symbol))
            .Select(symbol => symbol.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>将请求品种解析为配置中的标准名称。</summary>
    /// <param name="requestedSymbol">请求传入的交易品种。</param>
    /// <param name="configuredSymbols">配置中允许查询的交易品种。</param>
    /// <returns>匹配的标准品种名；未匹配时返回空。</returns>
    private static string? ResolveConfiguredSymbol(
        string? requestedSymbol,
        IReadOnlyList<string> configuredSymbols)
    {
        if (string.IsNullOrWhiteSpace(requestedSymbol))
        {
            return null;
        }

        return configuredSymbols.FirstOrDefault(symbol =>
            string.Equals(symbol, requestedSymbol.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}

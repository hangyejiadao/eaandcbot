using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Controllers;

/// <summary>提供行情分析接口：品种目录与用户收藏来自 MT5 MCP 和网站数据库，指标数据来自 EA 行情端点。</summary>
/// <param name="eaOrderClient">按当前通信设置向 EA 发送指标请求的客户端。</param>
/// <param name="catalog">从 MT5 MCP 读取品种目录的服务。</param>
/// <param name="favorites">管理用户收藏品种的服务。</param>
/// <param name="logger">行情读取诊断日志。</param>
public sealed class MarketDataController(
    EaOrderClient eaOrderClient,
    Mt5SymbolCatalogService catalog,
    UserSymbolFavoriteService favorites,
    ILogger<MarketDataController> logger) : ControllerBase
{

    /// <summary>读取 MT5 的全部品种类型，并可同时定位某个品种所属的类型。</summary>
    /// <param name="symbol">可选的待定位品种，用于页面初始化时恢复之前的选择。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>类型名称列表与目标品种所属类型；未配置 MT5 MCP 时返回说明，MCP 调用失败时返回网关错误。</returns>
    [HttpGet("api/market/symbol-categories")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetSymbolCategories(
        [FromQuery] string? symbol,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        try
        {
            SymbolCategoriesDto result = await catalog.GetCategoriesAsync(owner, symbol, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "读取品种类型失败，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = exception.Message });
        }
    }

    /// <summary>读取指定类型（MT5 的 sector）下的全部交易品种。</summary>
    /// <param name="category">类型名称，与类型列表接口返回的名称一致。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>该类型下的品种名称列表；未配置 MT5 MCP 时返回说明，MCP 调用失败时返回网关错误。</returns>
    [HttpGet("api/market/symbols")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetSymbols(
        [FromQuery] string? category,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(category))
        {
            return BadRequest(new { error = "请选择品种类型。" });
        }

        Response.Headers.CacheControl = "no-store";
        try
        {
            IReadOnlyList<string> symbols = await catalog.GetSymbolsAsync(owner, category, cancellationToken);
            return Ok(symbols);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "按类型读取品种失败，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = exception.Message });
        }
    }

    /// <summary>读取当前用户收藏的全部品种。</summary>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>收藏的品种名称列表。</returns>
    [HttpGet("api/market/favorites")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetFavorites(CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        IReadOnlyList<string> result = await favorites.ListAsync(owner, cancellationToken);
        return Ok(result);
    }

    /// <summary>收藏一个品种，重复收藏不产生重复记录。</summary>
    /// <param name="input">待收藏的品种名称。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>变更后的完整收藏列表；品种不合法时返回说明。</returns>
    [HttpPost("api/market/favorites")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddFavorite(
        [FromBody] FavoriteSymbolInput input,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            IReadOnlyList<string> result = await favorites.AddAsync(owner, input.Symbol, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "收藏品种参数无效，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
    }

    /// <summary>取消收藏一个品种，未收藏时不报错。</summary>
    /// <param name="symbol">待取消收藏的品种名称。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>变更后的完整收藏列表；品种不合法时返回说明。</returns>
    [HttpDelete("api/market/favorites/{symbol}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RemoveFavorite(
        string symbol,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        try
        {
            IReadOnlyList<string> result = await favorites.RemoveAsync(owner, symbol, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "取消收藏参数无效，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
    }

    /// <summary>读取指定品种与周期最近若干根 K 线，数据来自当前用户 MT5 MCP 的图表历史工具。</summary>
    /// <param name="symbol">需要查询的交易品种，须来自 MT5 品种目录。</param>
    /// <param name="timeframe">周期代码（M1、M5、M15、M30、H1、H4、D1），缺省为 H1。</param>
    /// <param name="count">期望返回的最近根数，缺省 300，服务层限制在 10 到 1000 之间。</param>
    /// <param name="before">可选的历史锚点（UTC 的 Unix 秒）：给出时返回该时间点之前最近的一批 K 线，供图表向左翻页补载。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>K 线数组（时间为 UTC 的 Unix 秒）；参数无效时返回说明，MCP 调用失败时返回网关错误。</returns>
    [HttpGet("api/market/chart-history")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetChartHistory(
        [FromQuery] string? symbol,
        [FromQuery] string? timeframe,
        [FromQuery] int? count,
        [FromQuery] long? before,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        string selectedSymbol;
        try
        {
            selectedSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "图表 K 线品种参数无效，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }

        try
        {
            IReadOnlyList<ChartBarDto> bars = await catalog.GetBarsAsync(
                owner,
                selectedSymbol,
                timeframe ?? "H1",
                count ?? 300,
                cancellationToken,
                before);
            return Ok(bars);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "读取图表 K 线参数无效，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "无法连接 MT5 读取 K 线，请确认 MT5 终端已启动并已登录。" });
        }
    }

    /// <summary>读取指定品种的最新买卖报价，数据来自当前用户 MT5 MCP 的报价工具。</summary>
    /// <param name="symbol">需要查询的交易品种，须来自 MT5 品种目录。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>品种与买价、卖价；参数无效时返回说明，无报价或 MCP 调用失败时返回网关错误。</returns>
    [HttpGet("api/market/quote")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetQuote(
        [FromQuery] string? symbol,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        string selectedSymbol;
        try
        {
            selectedSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "报价品种参数无效，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }

        try
        {
            SymbolQuoteDto? quote = await catalog.GetQuoteAsync(owner, selectedSymbol, cancellationToken);
            if (quote is null)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new { error = "暂时读不到该品种的报价。" });
            }

            return Ok(new { symbol = selectedSymbol, bid = quote.Bid, ask = quote.Ask });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "读取报价参数无效，用户={UserName}", owner);
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException)
        {
            // MCP 传输与工具失败已在服务层以 LogError 记录完整异常链，此处只做结果转换。
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "无法连接 MT5 读取报价，请确认 MT5 终端已启动并已登录。" });
        }
    }

    /// <summary>从 EA 读取指定品种的多周期指标 JSON。</summary>
    /// <param name="symbol">需要查询的交易品种，须来自 MT5 品种目录。</param>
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
        string selectedSymbol;
        try
        {
            selectedSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "行情分析品种参数无效。");
            return Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            string request = $"/api/GetIndicatorData?Symbol={Uri.EscapeDataString(selectedSymbol)}";
            string payload = await eaOrderClient.SendAsync(request, cancellationToken);
            if (string.IsNullOrWhiteSpace(payload))
            {
                throw new InvalidOperationException("EA 未返回指标数据。");
            }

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
                exception,
                "EA indicator request timed out for {Symbol}",
                selectedSymbol);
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

    /// <summary>读取服务端多因子面板：技术因子经 MT5 MCP 拉 K 线计算（与 AI 自动交易决策同一口径），黄金类品种再附 FRED 基本面行；结果带 5 分钟缓存。</summary>
    /// <param name="symbol">需要查询的交易品种，须来自 MT5 品种目录。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>多因子面板 JSON；品种参数无效时返回 400，未登录时返回 401。</returns>
    [HttpGet("api/market/factors")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetFactors(
        [FromQuery] string? symbol,
        CancellationToken cancellationToken)
    {
        string selectedSymbol;
        try
        {
            selectedSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "行情分析多因子品种参数无效。");
            return Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }

        var database = HttpContext.RequestServices.GetRequiredService<OpenOrdersDbContext>();
        var mcp = HttpContext.RequestServices.GetRequiredService<McpClientService>();
        var protection = HttpContext.RequestServices.GetRequiredService<IDataProtectionProvider>();
        string owner = User.Identity?.Name ?? string.Empty;
        MarketFactors.FactorsPayload payload = await MarketFactors.GetFactorsAsync(
            database,
            mcp,
            protection,
            logger,
            owner,
            selectedSymbol,
            cancellationToken);
        return Ok(payload);
    }

    /// <summary>读取黄金因子看板：服务端拉 XAUUSD 日线与 FRED 宏观序列，计算因子 z 分数、岭回归信号与 SHAP 归因、滚动 IC、体制转移预测、相关矩阵与样本外回测；结果带 10 分钟缓存。</summary>
    /// <param name="symbol">需要查询的交易品种，须来自 MT5 品种目录。</param>
    /// <param name="cancellationToken">客户端取消请求的标记。</param>
    /// <returns>黄金看板 JSON；品种参数无效时返回 400，未登录时返回 401。</returns>
    [HttpGet("api/market/gold-dashboard")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetGoldDashboard(
        [FromQuery] string? symbol,
        CancellationToken cancellationToken)
    {
        string selectedSymbol;
        try
        {
            selectedSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "黄金看板品种参数无效。");
            return Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }

        var database = HttpContext.RequestServices.GetRequiredService<OpenOrdersDbContext>();
        var mcp = HttpContext.RequestServices.GetRequiredService<McpClientService>();
        var protection = HttpContext.RequestServices.GetRequiredService<IDataProtectionProvider>();
        string owner = User.Identity?.Name ?? string.Empty;
        GoldDashboard.DashboardPayload payload = await GoldDashboard.GetDashboardAsync(
            database,
            mcp,
            protection,
            logger,
            owner,
            selectedSymbol,
            cancellationToken);
        return Ok(payload);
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
}

/// <summary>收藏品种接口入参。</summary>
public sealed class FavoriteSymbolInput
{
    /// <summary>获取或设置待收藏的品种名称。</summary>
    public string Symbol { get; set; } = "";
}

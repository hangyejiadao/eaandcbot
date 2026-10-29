using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供开仓设置和订单提交的 API，保存 EA 响应及全部截图路径供后台上传。</summary>
/// <param name="database">交易记录和图表设置数据库。</param>
/// <param name="configuration">交易表单配置。</param>
/// <param name="eaOrderClient">按当前通信设置向 EA 发送订单请求的客户端。</param>
/// <param name="catalog">读取 MT5 实时报价的品种目录服务，用于下单前校验止损方向。</param>
/// <param name="strategies">校验开仓必选策略并提供策略快照来源的服务。</param>
/// <param name="logger">开仓请求诊断日志。</param>
[ApiController]
[Authorize]
[Route("api/open-position")]
public sealed class OpenPositionsController(
    OpenOrdersDbContext database,
    IConfiguration configuration,
    EaOrderClient eaOrderClient,
    Mt5SymbolCatalogService catalog,
    TradingStrategyService strategies,
    ILogger<OpenPositionsController> logger) : ControllerBase
{
    /// <summary>允许保存和发送给图表提供方的研究项标识。</summary>
    private static readonly HashSet<string> AllowedStudyIds =
    [
        "STD;RSI",
        "STD;MACD",
        "STD;Bollinger%20Bands",
        "STD;SMA"
    ];

    /// <summary>读取交易品种、注意事项和当前用户已保存的图表研究项。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>开仓页面设置。</returns>
    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        UserChartSettings? settings = await database.UserChartSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserName == userName, cancellationToken);
        IReadOnlyList<string> selectedStudies = ParseStudies(settings?.StudiesJson);
        return Ok(new OpenPositionSettingsDto
        {
            Symbols = configuration.GetSection("TradeSettings:Symbols").Get<string[]>() ?? [],
            Notice = configuration["TradeSettings:Notice"] ?? string.Empty,
            SelectedStudies = selectedStudies
        });
    }

    /// <summary>保存当前用户选择的图表研究项。</summary>
    /// <param name="input">需要保存的研究项标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存成功时返回 204。</returns>
    [HttpPut("settings")]
    public async Task<IActionResult> SaveSettings(
        [FromBody] SaveChartStudiesRequest input,
        CancellationToken cancellationToken)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        List<string> selectedStudies = (input.SelectedStudies ?? [])
            .Where(AllowedStudyIds.Contains)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        UserChartSettings? settings = await database.UserChartSettings
            .SingleOrDefaultAsync(item => item.UserName == userName, cancellationToken);
        if (settings == null)
        {
            settings = new UserChartSettings { UserName = userName };
            database.UserChartSettings.Add(settings);
        }

        settings.StudiesJson = JsonSerializer.Serialize(selectedStudies);
        settings.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>向 EA 提交订单并保存完整复盘上下文。</summary>
    /// <param name="input">订单操作、交易参数和图表设置。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>EA 响应和复盘保存状态。</returns>
    [HttpPost("orders")]
    public async Task<IActionResult> PlaceOrder(
        [FromBody] PlaceOrderRequest input,
        CancellationToken cancellationToken)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(input.Reason))
        {
            return BadRequest(new PlaceOrderResultDto("Please enter a trade reason.", input.ActiveTab, false));
        }

        if (input.StopLossPrice == 0)
        {
            return BadRequest(new PlaceOrderResultDto("Please enter a stop-loss price.", input.ActiveTab, false));
        }

        if (input.TakeProfitPrice < 0)
        {
            return BadRequest(new PlaceOrderResultDto("止盈价格不能为负数。", input.ActiveTab, false));
        }

        if (input.TakeProfitPrice > 0 && input.Operation is "PendingBuy" or "PendingSell")
        {
            return BadRequest(new PlaceOrderResultDto("挂单暂不支持止盈价格，请将止盈价格留空（0），或改用市价开仓。", input.ActiveTab, false));
        }

        if (input.TakeProfitPrice > 0 && input.Operation is "DriftBuy" or "DriftSell")
        {
            return BadRequest(new PlaceOrderResultDto("漂移止损单请使用止盈点数，止盈价格请留空（0）。", input.ActiveTab, false));
        }

        string? eaPath = ResolveEaPath(input.Operation);
        if (eaPath == null)
        {
            return BadRequest(new PlaceOrderResultDto("Unsupported trade operation.", input.ActiveTab, false));
        }

        IReadOnlyList<TradingStrategy> selectedStrategies;
        try
        {
            selectedStrategies = await strategies.ResolveSelectionAsync(userName, input.StrategyIds, cancellationToken);
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "开仓策略校验未通过，用户={UserName}，操作={Operation}", userName, input.Operation);
            return BadRequest(new PlaceOrderResultDto(exception.Message, input.ActiveTab, false));
        }

        string? directionError = await ValidateOrderDirectionAsync(userName, input, cancellationToken);
        if (directionError != null)
        {
            return BadRequest(new PlaceOrderResultDto(directionError, input.ActiveTab, false));
        }

        string request = eaPath + BuildOrderQuery(input);
        string response;
        try
        {
            response = await eaOrderClient.SendAsync(request, cancellationToken);
        }
        catch (Exception exception)
        {
            response = $"EA request failed: {exception.Message}";
            logger.LogError(exception, "EA order request failed for {Operation}", input.Operation);
        }

        Dictionary<string, string> screenshotPaths = TradeOrderScreenshots.ExtractPaths(response);
        var record = new TradeOrderRecord
        {
            UserName = userName,
            Operation = input.Operation,
            Symbol = input.Symbol,
            Lot = input.Lot,
            StopLossPrice = input.StopLossPrice,
            PendingPrice = input.PendingPrice > 0 ? input.PendingPrice : null,
            ProfitPoint = input.ProfitPoint > 0 ? input.ProfitPoint : null,
            TakeProfitPrice = input.TakeProfitPrice > 0 ? input.TakeProfitPrice : null,
            Reason = input.Reason,
            News = input.News ?? string.Empty,
            ChartInterval = configuration["TradeSettings:ChartInterval"] ?? "60",
            StudiesJson = JsonSerializer.Serialize(
                input.SelectedStudies.Where(AllowedStudyIds.Contains).Distinct(StringComparer.Ordinal)),
            EaRequest = request,
            EaResponse = response,
            ScreenshotPath = screenshotPaths.Values.FirstOrDefault(),
            ChartScreenshotPathsJson = JsonSerializer.Serialize(screenshotPaths)
        };
        database.TradeOrderRecords.Add(record);
        foreach (TradingStrategy strategy in selectedStrategies)
        {
            database.TradeOrderRecordStrategies.Add(new TradeOrderRecordStrategy
            {
                TradeOrderRecord = record,
                StrategyId = strategy.Id,
                StrategyName = strategy.Name
            });
        }

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Ok(new PlaceOrderResultDto(response, input.ActiveTab, true));
        }
        catch (DbUpdateException exception)
        {
            const string message = "EA 请求结果见上方，复盘记录保存失败。请先检查终端订单，勿重复提交。";
            logger.LogError(
                exception,
                "开仓复盘记录保存失败，操作={Operation}",
                input.Operation);
            HttpContext.Features.Set(new HandledRequestError(exception.GetType().FullName!, message));
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new PlaceOrderResultDto(response + Environment.NewLine + message, input.ActiveTab, false));
        }
    }

    /// <summary>在订单发往 EA 前校验止损与止盈方向：挂单按挂单价校验止损，市价单按 MT5 实时报价校验止损与止盈；取不到报价时记录日志并放行，避免 MCP 抖动堵死全部下单；漂移单由 EA 按漂移后的实际止损自行校验，这里不重复拦截。</summary>
    /// <param name="userName">已经认证的用户名，用于读取其 MT5 MCP 配置。</param>
    /// <param name="input">订单操作、品种与价格参数。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>方向不成立时返回中文拒绝原因；通过校验或放行时返回空。</returns>
    private async Task<string?> ValidateOrderDirectionAsync(
        string userName,
        PlaceOrderRequest input,
        CancellationToken cancellationToken)
    {
        if (input.Operation is "PendingBuy" or "PendingSell")
        {
            bool pendingIsBuy = input.Operation == "PendingBuy";
            return OrderDirectionValidator.ValidatePendingOrder(
                pendingIsBuy,
                input.Symbol,
                input.StopLossPrice,
                input.PendingPrice);
        }

        if (input.Operation is not ("Buy" or "Sell"))
        {
            return null;
        }

        SymbolQuoteDto? quote;
        try
        {
            quote = await catalog.GetQuoteAsync(userName, input.Symbol, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "下单方向校验读取 MT5 报价失败，品种={Symbol}，本次放行",
                input.Symbol);
            return null;
        }

        if (quote == null)
        {
            logger.LogWarning(
                "下单方向校验未取得 {Symbol} 的 MT5 报价，本次放行",
                input.Symbol);
            return null;
        }

        bool isBuy = input.Operation == "Buy";
        return OrderDirectionValidator.ValidateMarketOrder(
            isBuy,
            input.Symbol,
            input.StopLossPrice,
            input.TakeProfitPrice,
            quote.Bid,
            quote.Ask);
    }

    /// <summary>解析已保存的图表研究项 JSON，并过滤不再允许的标识。</summary>
    /// <param name="studiesJson">数据库中保存的研究项 JSON。</param>
    /// <returns>有效的去重研究项集合。</returns>
    private IReadOnlyList<string> ParseStudies(string? studiesJson)
    {
        if (string.IsNullOrWhiteSpace(studiesJson))
        {
            return [];
        }

        try
        {
            return (JsonSerializer.Deserialize<List<string>>(studiesJson) ?? [])
                .Where(AllowedStudyIds.Contains)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "已保存的图表研究项 JSON 无法解析");
            return [];
        }
    }

    /// <summary>将页面操作名称映射为 EA API 路径。</summary>
    /// <param name="operation">页面提交的操作名称。</param>
    /// <returns>EA API 路径；未知操作返回空。</returns>
    private static string? ResolveEaPath(string operation)
    {
        return operation switch
        {
            "Buy" => "/api/Buy",
            "Sell" => "/api/Sell",
            "DriftBuy" => "/api/BuyWithDriftStopLoss",
            "DriftSell" => "/api/SellWithDriftStopLoss",
            "PendingBuy" => "/api/GuaBuy",
            "PendingSell" => "/api/GuaSell",
            _ => null
        };
    }

    /// <summary>按操作类型构建 EA 查询字符串。</summary>
    /// <param name="input">订单参数。</param>
    /// <returns>以问号开头的 URL 查询字符串。</returns>
    private static string BuildOrderQuery(PlaceOrderRequest input)
    {
        string basic = $"?Symbol={Uri.EscapeDataString(input.Symbol)}&Lot={input.Lot.ToString(CultureInfo.InvariantCulture)}&Sl={input.StopLossPrice.ToString(CultureInfo.InvariantCulture)}";
        return input.Operation switch
        {
            "PendingBuy" or "PendingSell" => basic + $"&Price={input.PendingPrice.ToString(CultureInfo.InvariantCulture)}",
            "DriftBuy" or "DriftSell" when input.ProfitPoint > 0 => basic + $"&ProfitPoint={input.ProfitPoint.ToString(CultureInfo.InvariantCulture)}",
            "Buy" or "Sell" when input.TakeProfitPrice > 0 => basic + $"&Tp={input.TakeProfitPrice.ToString(CultureInfo.InvariantCulture)}",
            _ => basic
        };
    }
}

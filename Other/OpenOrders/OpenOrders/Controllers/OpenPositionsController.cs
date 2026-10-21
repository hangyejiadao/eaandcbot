using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetMQ;
using NetMQ.Sockets;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>提供可匿名访问的开仓设置和订单提交 API；登录用户按用户名隔离，未登录访问者共享访客身份。</summary>
/// <param name="database">交易记录和图表设置数据库。</param>
/// <param name="configuration">EA 地址和交易表单配置。</param>
/// <param name="logger">开仓请求诊断日志。</param>
[ApiController]
[AllowAnonymous]
[Route("api/open-position")]
public sealed class OpenPositionsController(
    OpenOrdersDbContext database,
    IConfiguration configuration,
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

    /// <summary>未登录访问者保存图表设置和交易记录时使用的共享身份。</summary>
    private const string AnonymousUserName = "anonymous";

    /// <summary>读取交易品种、注意事项和当前访问者已保存的图表研究项。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>开仓页面设置。</returns>
    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
    {
        string userName = GetEffectiveUserName();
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

    /// <summary>保存当前访问者选择的图表研究项；未登录访问者保存到访客身份。</summary>
    /// <param name="input">需要保存的研究项标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存成功时返回 204。</returns>
    [HttpPut("settings")]
    public async Task<IActionResult> SaveSettings(
        [FromBody] SaveChartStudiesRequest input,
        CancellationToken cancellationToken)
    {
        string userName = GetEffectiveUserName();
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

    /// <summary>向 EA 提交订单并保存完整复盘上下文；未登录访问者的记录归属访客身份。</summary>
    /// <param name="input">订单操作、交易参数和图表设置。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>EA 响应和复盘保存状态。</returns>
    [HttpPost("orders")]
    public async Task<IActionResult> PlaceOrder(
        [FromBody] PlaceOrderRequest input,
        CancellationToken cancellationToken)
    {
        string userName = GetEffectiveUserName();
        if (string.IsNullOrWhiteSpace(input.Reason))
        {
            return BadRequest(new PlaceOrderResultDto("Please enter a trade reason.", input.ActiveTab, false));
        }

        if (input.StopLossPrice == 0)
        {
            return BadRequest(new PlaceOrderResultDto("Please enter a stop-loss price.", input.ActiveTab, false));
        }

        string? eaPath = ResolveEaPath(input.Operation);
        if (eaPath == null)
        {
            return BadRequest(new PlaceOrderResultDto("Unsupported trade operation.", input.ActiveTab, false));
        }

        string request = eaPath + BuildOrderQuery(input);
        string response;
        try
        {
            using var client = new RequestSocket(configuration["Url"] ?? string.Empty);
            client.SendFrame(request);
            response = client.ReceiveFrameString();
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
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Ok(new PlaceOrderResultDto(response, input.ActiveTab, true));
        }
        catch (DbUpdateException exception)
        {
            const string message = "EA 请求结果见上方，复盘记录保存失败。请先检查终端订单，勿重复提交。";
            logger.LogError(
                "开仓复盘记录保存失败，操作={Operation}，错误类型={ErrorType}",
                input.Operation,
                exception.GetType().Name);
            HttpContext.Features.Set(new HandledRequestError(exception.GetType().FullName!, message));
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new PlaceOrderResultDto(response + Environment.NewLine + message, input.ActiveTab, false));
        }
    }

    /// <summary>获取当前访问者身份；未登录或身份为空时返回共享访客身份。</summary>
    /// <returns>用于隔离图表设置和交易记录的用户名。</returns>
    private string GetEffectiveUserName()
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return AnonymousUserName;
        }

        return userName;
    }

    /// <summary>解析已保存的图表研究项 JSON，并过滤不再允许的标识。</summary>
    /// <param name="studiesJson">数据库中保存的研究项 JSON。</param>
    /// <returns>有效的去重研究项集合。</returns>
    private static IReadOnlyList<string> ParseStudies(string? studiesJson)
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
        catch (JsonException)
        {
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
            _ => basic
        };
    }
}

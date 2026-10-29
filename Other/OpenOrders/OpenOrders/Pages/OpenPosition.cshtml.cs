using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.Services;
using OpenOrders.Application.TradingStrategies;

namespace OpenOrders.Pages;

/// <summary>展示开仓表单，并通过独立 API 保存图表设置和提交 EA 订单；开仓品种目录与收藏经 API 读取，与行情分析页共用同一套 MT5 品种与收藏数据。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public class OpenPositionModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>页面允许用户选择的图表研究项。</summary>
    public static IReadOnlyList<ChartStudyOption> AvailableStudies { get; } =
    [
        new("RSI", "STD;RSI"),
        new("MACD", "STD;MACD"),
        new("Bollinger Bands", "STD;Bollinger%20Bands"),
        new("Moving Average", "STD;SMA")
    ];

    /// <summary>允许保存和发送给图表提供方的研究项标识。</summary>
    private static readonly HashSet<string> AllowedStudyIds = AvailableStudies
        .Select(study => study.Id)
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>获取或设置交易品种。</summary>
    [BindProperty]
    public string Symbol { get; set; } = string.Empty;

    /// <summary>获取或设置页面提示。</summary>
    public string Notice { get; set; } = string.Empty;

    /// <summary>获取或设置交易理由。</summary>
    [BindProperty]
    public string Reason { get; set; } = string.Empty;

    /// <summary>获取或设置请求手数。</summary>
    [BindProperty]
    public double Lot { get; set; }

    /// <summary>获取或设置止损价格。</summary>
    [BindProperty]
    public double StopLossPrice { get; set; }

    /// <summary>获取或设置止盈价格，0 表示不设置止盈。</summary>
    [BindProperty]
    public double TakeProfitPrice { get; set; }

    /// <summary>获取或设置市场消息背景。</summary>
    [BindProperty]
    public string? News { get; set; }

    /// <summary>获取或设置挂单价格。</summary>
    [BindProperty]
    public double PendingPrice { get; set; }

    /// <summary>获取或设置止盈点数。</summary>
    [BindProperty]
    public double ProfitPoint { get; set; }

    /// <summary>获取或设置页面选中的图表研究项。</summary>
    [BindProperty]
    public List<string> SelectedStudies { get; set; } = [];

    /// <summary>获取或设置本次开仓选中的策略编号，至少一个。</summary>
    [BindProperty]
    public List<int> SelectedStrategyIds { get; set; } = [];

    /// <summary>获取当前用户已启用、可供开仓选择的策略。</summary>
    public IReadOnlyList<TradingStrategyDto> AvailableStrategies { get; private set; } = [];

    /// <summary>获取序列化后的已保存研究项。</summary>
    public string SavedStudiesJson { get; private set; } = "[]";

    /// <summary>获取或设置图表设置保存后的临时提示。</summary>
    [TempData]
    public string? StudySettingsMessage { get; set; }

    /// <summary>获取或设置 API 返回的最终订单反馈；经 TempData 跨重定向保留一次，保证刷新页面不会重复提交订单表单。</summary>
    [TempData]
    public string? ResultMessage { get; set; }

    /// <summary>获取或设置操作完成后保持的页面标签页；经 TempData 跨重定向保留一次。</summary>
    [TempData]
    public string ActiveTab { get; set; } = "normal";

    /// <summary>从 API 加载交易品种、注意事项和图表设置。</summary>
    /// <returns>页面加载任务。</returns>
    public async Task OnGetAsync()
    {
        await LoadSettingsAsync(HttpContext.RequestAborted);
    }

    /// <summary>将选中的图表研究项提交给 API 保存。</summary>
    /// <returns>保存后返回开仓页面。</returns>
    public async Task<IActionResult> OnPostSaveStudiesAsync()
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Challenge();
        }

        IReadOnlyList<string> selectedStudies = (SelectedStudies ?? [])
            .Where(AllowedStudyIds.Contains)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        ApiResult result = await api.SaveChartStudiesAsync(
            selectedStudies,
            HttpContext.RequestAborted);
        StudySettingsMessage = result.IsSuccess ? "Chart studies saved" : "Chart studies could not be saved.";
        return RedirectToPage("/OpenPosition");
    }

    /// <summary>调用 API 读取 MT5 品种类型，并定位指定品种所属的类型，供开仓品种两级选择初始化。</summary>
    /// <param name="symbol">可选的待定位品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public Task<IActionResult> OnGetCategoriesAsync(
        string? symbol,
        CancellationToken cancellationToken)
    {
        string path = $"api/market/symbol-categories?symbol={Uri.EscapeDataString(symbol ?? string.Empty)}";
        return ProxyAsync(api.GetRawAsync(path, cancellationToken));
    }

    /// <summary>调用 API 读取指定类型下的全部品种。</summary>
    /// <param name="category">品种类型名称。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public Task<IActionResult> OnGetSymbolsAsync(
        string? category,
        CancellationToken cancellationToken)
    {
        string path = $"api/market/symbols?category={Uri.EscapeDataString(category ?? string.Empty)}";
        return ProxyAsync(api.GetRawAsync(path, cancellationToken));
    }

    /// <summary>调用 API 读取当前用户收藏的品种。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public Task<IActionResult> OnGetFavoritesAsync(CancellationToken cancellationToken)
    {
        return ProxyAsync(api.GetRawAsync("api/market/favorites", cancellationToken));
    }

    /// <summary>调用 API 收藏一个品种。</summary>
    /// <param name="input">包含品种名称的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public Task<IActionResult> OnPostAddFavoriteAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/market/favorites", input, cancellationToken));
    }

    /// <summary>调用 API 取消收藏一个品种。</summary>
    /// <param name="input">包含品种名称的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public Task<IActionResult> OnPostRemoveFavoriteAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        string symbol = string.Empty;
        if (input.ValueKind == JsonValueKind.Object
            && input.TryGetProperty("symbol", out JsonElement symbolElement)
            && symbolElement.ValueKind == JsonValueKind.String)
        {
            symbol = symbolElement.GetString() ?? string.Empty;
        }

        string path = $"api/market/favorites/{Uri.EscapeDataString(symbol)}";
        return ProxyAsync(api.DeleteRawAsync(path, cancellationToken));
    }

    /// <summary>设置禁止缓存并转发 API 响应。</summary>
    /// <param name="responseTask">进行中的 API 请求。</param>
    /// <returns>保留状态码和内容类型的响应。</returns>
    private async Task<IActionResult> ProxyAsync(Task<ApiResult> responseTask)
    {
        Response.Headers.CacheControl = "no-store";
        ApiResult result = await responseTask;
        return result.ToContentResult();
    }

    /// <summary>提交普通买入订单。</summary>
    /// <returns>开仓页面结果。</returns>
    public Task<IActionResult> OnPostBuy()
    {
        return SubmitOrderAsync("Buy", "normal", HttpContext.RequestAborted);
    }

    /// <summary>验证开仓表单必填字段。</summary>
    /// <returns>字段有效时返回 true。</returns>
    public bool IsValidate()
    {
        if (string.IsNullOrWhiteSpace(Reason))
        {
            ResultMessage = "Please enter a trade reason.";
            return false;
        }

        if (StopLossPrice == 0)
        {
            ResultMessage = "Please enter a stop-loss price.";
            return false;
        }

        return true;
    }

    /// <summary>提交普通卖出订单。</summary>
    /// <returns>开仓页面结果。</returns>
    public Task<IActionResult> OnPostSell()
    {
        return SubmitOrderAsync("Sell", "normal", HttpContext.RequestAborted);
    }

    /// <summary>提交带漂移止损的买入订单。</summary>
    /// <returns>开仓页面结果。</returns>
    public Task<IActionResult> OnPostDriftBuy()
    {
        return SubmitOrderAsync("DriftBuy", "drift", HttpContext.RequestAborted);
    }

    /// <summary>提交带漂移止损的卖出订单。</summary>
    /// <returns>开仓页面结果。</returns>
    public Task<IActionResult> OnPostDriftSell()
    {
        return SubmitOrderAsync("DriftSell", "drift", HttpContext.RequestAborted);
    }

    /// <summary>提交挂单买入操作。</summary>
    /// <returns>开仓页面结果。</returns>
    public Task<IActionResult> OnPostGuaBuy()
    {
        return SubmitOrderAsync("PendingBuy", "normal", HttpContext.RequestAborted);
    }

    /// <summary>提交挂单卖出操作。</summary>
    /// <returns>开仓页面结果。</returns>
    public Task<IActionResult> OnPostGuaSell()
    {
        return SubmitOrderAsync("PendingSell", "normal", HttpContext.RequestAborted);
    }

    /// <summary>调用 API 提交订单后重定向回开仓页（Post/Redirect/Get）：反馈与标签页经 TempData 带回，浏览器刷新只重新加载页面、不再弹出重新提交表单提示，也不会重复下单。</summary>
    /// <param name="operation">API 支持的订单操作名称。</param>
    /// <param name="activeTab">操作完成后保持的标签页。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>重定向回开仓页的结果。</returns>
    private async Task<IActionResult> SubmitOrderAsync(
        string operation,
        string activeTab,
        CancellationToken cancellationToken)
    {
        ActiveTab = activeTab;
        PlaceOrderResultDto result = await api.PlaceOrderAsync(
            new PlaceOrderRequest
            {
                Operation = operation,
                Symbol = Symbol,
                Lot = Lot,
                StopLossPrice = StopLossPrice,
                TakeProfitPrice = TakeProfitPrice,
                PendingPrice = PendingPrice,
                ProfitPoint = ProfitPoint,
                Reason = Reason,
                News = News ?? string.Empty,
                SelectedStudies = (SelectedStudies ?? [])
                    .Where(AllowedStudyIds.Contains)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StrategyIds = (SelectedStrategyIds ?? [])
                    .Where(id => id > 0)
                    .Distinct()
                    .ToArray(),
                ActiveTab = activeTab
            },
            cancellationToken);
        ActiveTab = result.ActiveTab;
        ResultMessage = result.Message;
        return RedirectToPage("/OpenPosition");
    }

    /// <summary>从 API 读取并应用开仓页面设置。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>设置加载任务。</returns>
    private async Task LoadSettingsAsync(CancellationToken cancellationToken)
    {
        OpenPositionSettingsDto settings = await api.GetOpenPositionSettingsAsync(cancellationToken);
        Notice = settings.Notice;
        SelectedStudies = settings.SelectedStudies
            .Where(AllowedStudyIds.Contains)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        SavedStudiesJson = JsonSerializer.Serialize(SelectedStudies);
        AvailableStrategies = await api.GetEnabledTradingStrategiesAsync(cancellationToken);
    }
}

/// <summary>描述可以为开仓页面保存的图表研究项。</summary>
/// <param name="Name">显示给用户的名称。</param>
/// <param name="Id">发送给图表提供方的标识符。</param>
public sealed record ChartStudyOption(string Name, string Id);
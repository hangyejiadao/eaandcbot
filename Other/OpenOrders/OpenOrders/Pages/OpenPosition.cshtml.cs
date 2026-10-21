using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>展示开仓表单，并通过独立 API 保存图表设置和提交 EA 订单。</summary>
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

    /// <summary>获取或设置可选交易品种。</summary>
    public List<SelectListItem> Symbols { get; set; } = [];

    /// <summary>获取或设置交易理由。</summary>
    [BindProperty]
    public string Reason { get; set; } = string.Empty;

    /// <summary>获取或设置请求手数。</summary>
    [BindProperty]
    public double Lot { get; set; }

    /// <summary>获取或设置止损价格。</summary>
    [BindProperty]
    public double StopLossPrice { get; set; }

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

    /// <summary>获取序列化后的已保存研究项。</summary>
    public string SavedStudiesJson { get; private set; } = "[]";

    /// <summary>获取或设置图表设置保存后的临时提示。</summary>
    [TempData]
    public string? StudySettingsMessage { get; set; }

    /// <summary>获取或设置 API 返回的最终订单反馈。</summary>
    public string? ResultMessage { get; set; }

    /// <summary>获取或设置操作完成后保持的页面标签页。</summary>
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

    /// <summary>调用 API 提交订单并刷新页面设置。</summary>
    /// <param name="operation">API 支持的订单操作名称。</param>
    /// <param name="activeTab">操作完成后保持的标签页。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>显示 API 反馈的开仓页面。</returns>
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
                PendingPrice = PendingPrice,
                ProfitPoint = ProfitPoint,
                Reason = Reason,
                News = News ?? string.Empty,
                SelectedStudies = (SelectedStudies ?? [])
                    .Where(AllowedStudyIds.Contains)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                ActiveTab = activeTab
            },
            cancellationToken);
        ActiveTab = result.ActiveTab;
        ResultMessage = result.Message;
        await LoadSettingsAsync(cancellationToken);
        return Page();
    }

    /// <summary>从 API 读取并应用开仓页面设置。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>设置加载任务。</returns>
    private async Task LoadSettingsAsync(CancellationToken cancellationToken)
    {
        OpenPositionSettingsDto settings = await api.GetOpenPositionSettingsAsync(cancellationToken);
        Symbols = settings.Symbols
            .Select(symbol => new SelectListItem
            {
                Value = symbol,
                Text = symbol
            })
            .ToList();
        Notice = settings.Notice;
        SelectedStudies = settings.SelectedStudies
            .Where(AllowedStudyIds.Contains)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        SavedStudiesJson = JsonSerializer.Serialize(SelectedStudies);
    }
}

/// <summary>描述可以为开仓页面保存的图表研究项。</summary>
/// <param name="Name">显示给用户的名称。</param>
/// <param name="Id">发送给图表提供方的标识符。</param>
public sealed record ChartStudyOption(string Name, string Id);
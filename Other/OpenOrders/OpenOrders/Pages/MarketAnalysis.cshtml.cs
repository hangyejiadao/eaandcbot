using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>通过 API 读取行情品种和 EA 指标数据，不在页面代码中访问 NetMQ。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[AllowAnonymous]
public sealed class MarketAnalysisModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>获取或设置当前选择的交易品种。</summary>
    [BindProperty(SupportsGet = true)]
    public string Symbol { get; set; } = string.Empty;

    /// <summary>获取可供页面选择的交易品种。</summary>
    public IReadOnlyList<SelectListItem> SymbolOptions { get; private set; } = Array.Empty<SelectListItem>();

    /// <summary>从 API 读取品种白名单并初始化页面选项。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>页面加载任务。</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<string> configuredSymbols = await api.GetMarketSymbolsAsync(cancellationToken);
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

    /// <summary>调用 API 读取指定品种的 EA 指标 JSON。</summary>
    /// <param name="symbol">需要查询的交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public async Task<IActionResult> OnGetDataAsync(
        string? symbol,
        CancellationToken cancellationToken)
    {
        ApiResult result = await api.GetMarketIndicatorsAsync(symbol, cancellationToken);
        return result.ToContentResult();
    }

    /// <summary>将请求品种解析为白名单中的标准名称。</summary>
    /// <param name="requestedSymbol">请求传入的交易品种。</param>
    /// <param name="configuredSymbols">API 返回的交易品种白名单。</param>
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
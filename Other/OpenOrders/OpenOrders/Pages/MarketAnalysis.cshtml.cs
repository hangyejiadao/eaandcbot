using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>通过 API 读取 MT5 品种目录、用户收藏和 EA 指标数据，不在页面代码中直接访问 EA 通道或 MCP。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[AllowAnonymous]
public sealed class MarketAnalysisModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>获取或设置页面初始选择的品种，来自地址参数，供前端恢复之前的选择。</summary>
    [BindProperty(SupportsGet = true)]
    public string Symbol { get; set; } = string.Empty;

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

    /// <summary>调用 API 读取指定品种的服务端多因子面板 JSON。</summary>
    /// <param name="symbol">需要查询的交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和响应的内容结果。</returns>
    public async Task<IActionResult> OnGetFactorsAsync(
        string? symbol,
        CancellationToken cancellationToken)
    {
        ApiResult result = await api.GetMarketFactorsAsync(symbol, cancellationToken);
        return result.ToContentResult();
    }

    /// <summary>调用 API 读取 MT5 品种类型，并定位指定品种所属的类型。</summary>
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
}

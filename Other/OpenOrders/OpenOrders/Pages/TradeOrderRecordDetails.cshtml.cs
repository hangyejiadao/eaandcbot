using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages;

/// <summary>从 API 读取属于当前登录用户的单笔交易记录详情。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
[Authorize]
public sealed class TradeOrderRecordDetailsModel(OpenOrdersApiClient api) : PageModel
{
    /// <summary>获取当前交易记录详情。</summary>
    public TradeOrderRecordDto Record { get; private set; } = null!;

    /// <summary>获取按周期展示的全部截图，地址为空表示等待上传或自动重试。</summary>
    public IReadOnlyList<TradeOrderScreenshotView> Screenshots { get; private set; } = [];

    /// <summary>获取或设置返回列表时保留的页码。</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>获取或设置返回列表时保留的筛选文本。</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    /// <summary>调用 API 读取交易记录详情。</summary>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>详情页面；不存在或不属于当前用户时返回未找到。</returns>
    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        string? userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Challenge();
        }

        TradeOrderRecordDto? record = await api.GetTradeOrderAsync(id, cancellationToken);
        if (record == null)
        {
            return NotFound();
        }

        Record = record;
        Screenshots = BuildScreenshots(record);
        return Page();
    }

    /// <summary>读取本人记录的最新截图上传结果，供详情页面自动更新图片。</summary>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>周期图片集合；未登录或记录不属于本人时返回相应错误。</returns>
    public async Task<IActionResult> OnGetScreenshotsAsync(long id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(User.Identity?.Name))
        {
            return Unauthorized();
        }

        TradeOrderRecordDto? record = await api.GetTradeOrderAsync(id, cancellationToken);
        if (record == null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        return new JsonResult(BuildScreenshots(record));
    }

    /// <summary>合并新旧图片归档，仅将安全公开地址传给浏览器并保留待上传周期。</summary>
    /// <param name="record">已通过所属用户校验的交易记录。</param>
    /// <returns>按 H1、H4、D1 及其他周期排列的图片展示项。</returns>
    private static IReadOnlyList<TradeOrderScreenshotView> BuildScreenshots(TradeOrderRecordDto record)
    {
        Dictionary<string, string> paths = TradeOrderScreenshots.GetPaths(
            record.ChartScreenshotPathsJson, record.ScreenshotPath, record.EaResponse);
        string legacyTimeframe = paths.FirstOrDefault(item =>
            string.Equals(item.Value, record.ScreenshotPath, StringComparison.OrdinalIgnoreCase)).Key
            ?? paths.Keys.FirstOrDefault() ?? "H1";
        Dictionary<string, string> urls = TradeOrderScreenshots.GetUrls(
            record.ChartScreenshotUrlsJson, record.ScreenshotUrl, legacyTimeframe);
        return paths.Keys.Union(urls.Keys, StringComparer.OrdinalIgnoreCase)
            .OrderBy(key => key switch { "H1" => 0, "H4" => 1, "D1" => 2, _ => 3 })
            .ThenBy(key => key, StringComparer.OrdinalIgnoreCase)
            .Select(key => new TradeOrderScreenshotView(key, urls.GetValueOrDefault(key)))
            .ToArray();
    }
}

/// <summary>表示一个周期的截图展示状态，不向自动更新接口暴露服务器文件路径。</summary>
/// <param name="Timeframe">截图图表周期。</param>
/// <param name="Url">图床公开地址，为空时表示等待上传。</param>
public sealed record TradeOrderScreenshotView(string Timeframe, string? Url);

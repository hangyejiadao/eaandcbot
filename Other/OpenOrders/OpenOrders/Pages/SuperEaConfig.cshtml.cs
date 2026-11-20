using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;
using OpenOrders.Application.SuperEa;

namespace OpenOrders.Pages;

/// <summary>将 SuperEa 配置页面的请求转发到独立 OpenOrders API；导出下载由页面直接链接 API 的 export 接口，不经本页中转；手动开单的分析文档由本页校验并留存后，再经 API 把开单命令发给 EA。</summary>
/// <param name="api">OpenOrders API 客户端。</param>
/// <param name="analysisFiles">保存手动开单分析文档的服务。</param>
/// <param name="logger">记录分析文档保存失败及完整堆栈的诊断日志。</param>
[Authorize]
public sealed class SuperEaConfigModel(
    OpenOrdersApiClient api,
    SuperEaAnalysisFileService analysisFiles,
    ILogger<SuperEaConfigModel> logger) : PageModel
{
    /// <summary>读取当前用户指定品种的完整 SuperEa 配置。</summary>
    /// <param name="symbol">交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnGetStateAsync(string? symbol, CancellationToken cancellationToken)
    {
        string path = "api/superea-config?symbol=" + Uri.EscapeDataString(symbol ?? "");
        return ProxyAsync(api.GetRawAsync(path, cancellationToken));
    }

    /// <summary>保存当前用户指定品种的完整 SuperEa 配置。</summary>
    /// <param name="input">包含品种与完整配置的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应。</returns>
    public Task<IActionResult> OnPostSaveAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/superea-config", input, cancellationToken));
    }

    /// <summary>把当前用户指定品种已保存的配置经 WebSocket 发送到 EA。</summary>
    /// <param name="input">包含品种的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应，含发送结果与 EA 应答。</returns>
    public Task<IActionResult> OnPostPushAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/superea-config/push", input, cancellationToken));
    }

    /// <summary>把一条手动命令（买入、卖出、全部平仓、挂单、统一止盈）转发到 API 发送给 EA。</summary>
    /// <param name="input">包含命令名与可选数值参数的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应，含发送结果与 EA 应答。</returns>
    public Task<IActionResult> OnPostCommandAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/superea-config/command", input, cancellationToken));
    }

    /// <summary>把一次画线获取请求转发到 API：EA 读取图表上已画好的线并把线值作为应答返回。</summary>
    /// <param name="input">包含画线类型与策略编号的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应，EA 应答为获取到的线值。</returns>
    public Task<IActionResult> OnPostLineAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/superea-config/line", input, cancellationToken));
    }

    /// <summary>把一次批量设置止盈止损请求转发到 API：EA 把指定品种、指定方向的全部持仓逐笔改为同一组止盈止损，并回告成功与失败笔数。</summary>
    /// <param name="input">包含品种、方向与可选止损价、止盈价的原始 JSON。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 原始 JSON 响应，含发送结果、笔数统计与 EA 应答。</returns>
    public Task<IActionResult> OnPostBatchTpSlAsync(
        [FromBody] JsonElement input,
        CancellationToken cancellationToken)
    {
        return ProxyAsync(api.PostJsonRawAsync("api/superea-config/batch-tpsl", input, cancellationToken));
    }

    /// <summary>手动开单（复刻 WinForm 的 OpenOrderDialog）：实盘模式下先校验行情分析、盈亏比分析与分析文档并留存文档，再经 API 把买入或卖出命令发给 EA；回测模式跳过校验直接发送。</summary>
    /// <param name="direction">开单方向：buy 或 sell。</param>
    /// <param name="analysis">行情分析文本；实盘模式必填。</param>
    /// <param name="riskText">盈亏比分析文本；实盘模式必填。</param>
    /// <param name="backtest">是否为回测模式；回测模式跳过分析校验与文档留存。</param>
    /// <param name="file">分析文档；实盘模式必传，保存到应用数据目录备查。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 的发送结果 JSON；校验不通过时返回 400 与中文原因。</returns>
    public async Task<IActionResult> OnPostManualOrderAsync(
        string? direction,
        string? analysis,
        string? riskText,
        bool backtest,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        string? owner = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(owner))
        {
            return Unauthorized();
        }

        string normalizedDirection = (direction ?? "").Trim().ToLowerInvariant();
        if (normalizedDirection != "buy" && normalizedDirection != "sell")
        {
            return BadRequestResult("开单方向不合法。");
        }

        if (!backtest)
        {
            if (string.IsNullOrWhiteSpace(analysis))
            {
                return BadRequestResult("行情分析不能为空。");
            }

            if (string.IsNullOrWhiteSpace(riskText))
            {
                return BadRequestResult("盈亏比分析不能为空。");
            }

            if (file == null || file.Length == 0)
            {
                return BadRequestResult("请先上传分析文档。");
            }

            if (file.Length > SuperEaAnalysisFileService.MaxFileBytes)
            {
                return BadRequestResult("分析文档不能超过 10 MB。");
            }

            try
            {
                await using Stream stream = file.OpenReadStream();
                await analysisFiles.SaveAsync(owner, stream, cancellationToken);
            }
            catch (IOException exception)
            {
                logger.LogError(exception, "SuperEa 手动开单分析文档保存失败，用户={UserName}", owner);
                return BadRequestResult("分析文档保存失败，请稍后重试。");
            }
        }

        JsonElement payload = JsonSerializer.SerializeToElement(new { command = normalizedDirection });
        return await ProxyAsync(api.PostJsonRawAsync("api/superea-config/command", payload, cancellationToken));
    }

    /// <summary>构造手动开单校验失败的 JSON 响应（400），形状与 API 的统一反馈一致，页面按 message 字段展示。</summary>
    /// <param name="message">给用户看的中文原因。</param>
    /// <returns>状态码 400 的 JSON 响应。</returns>
    private static IActionResult BadRequestResult(string message)
    {
        return new JsonResult(new SuperEaConfigOperationDto(false, message))
        {
            StatusCode = StatusCodes.Status400BadRequest
        };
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

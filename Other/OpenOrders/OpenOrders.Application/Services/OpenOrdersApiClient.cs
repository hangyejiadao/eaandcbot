using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.RequestLogs;
using OpenOrders.Application.ScheduledTasks;
using OpenOrders.Application.Security;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Application.TradingStrategies;
using OpenOrders.Domain.Common;

namespace OpenOrders.Application.Services;

/// <summary>作为 Web 前端的后端调用客户端，将用户 Cookie 转发给独立 OpenOrders API。</summary>
/// <param name="httpClient">已配置 API 基址的 HTTP 客户端。</param>
/// <param name="httpContextAccessor">用于读取当前浏览器 Cookie 的访问器。</param>
public sealed class OpenOrdersApiClient(
    HttpClient httpClient,
    IHttpContextAccessor httpContextAccessor)
{
    /// <summary>验证管理员登录信息。</summary>
    /// <param name="input">待验证的用户名和密码。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 的验证响应。</returns>
    public Task<ApiResult> ValidateLoginAsync(
        LoginRequest input,
        CancellationToken cancellationToken)
    {
        return SendJsonAsync(HttpMethod.Post, "api/auth/validate", input, cancellationToken);
    }

    /// <summary>为当前登录账户修改密码，API 会先校验当前密码。</summary>
    /// <param name="input">当前密码与新密码。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>API 的修改结果；失败时响应正文包含 error 说明。</returns>
    public Task<ApiResult> ChangePasswordAsync(
        ChangePasswordRequest input,
        CancellationToken cancellationToken)
    {
        return SendJsonAsync(HttpMethod.Post, "api/auth/change-password", input, cancellationToken);
    }

    /// <summary>读取当前用户的一页交易记录。</summary>
    /// <param name="search">可选的品种或操作筛选文本。</param>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>交易记录分页结果。</returns>
    public Task<PagedResult<TradeOrderRecordDto>> GetTradeOrderPageAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        string path = $"api/trade-orders?search={Uri.EscapeDataString(search ?? string.Empty)}&pageNumber={pageNumber}&pageSize={pageSize}";
        return GetJsonAsync<PagedResult<TradeOrderRecordDto>>(path, cancellationToken);
    }

    /// <summary>读取当前用户的一笔交易记录详情。</summary>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>交易记录详情；API 返回未找到时为空。</returns>
    public Task<TradeOrderRecordDto?> GetTradeOrderAsync(
        long id,
        CancellationToken cancellationToken)
    {
        return GetOptionalJsonAsync<TradeOrderRecordDto>($"api/trade-orders/{id}", cancellationToken);
    }

    /// <summary>读取一页请求审计日志。</summary>
    /// <param name="search">可选的请求路径筛选文本。</param>
    /// <param name="traceId">可选的精确请求跟踪标识。</param>
    /// <param name="method">可选的 HTTP 方法。</param>
    /// <param name="errorsOnly">是否仅返回错误请求。</param>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页日志数。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>请求日志分页结果。</returns>
    public Task<PagedResult<RequestLogDto>> GetRequestLogPageAsync(
        string? search,
        string? traceId,
        string? method,
        bool errorsOnly,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        string path = $"api/request-logs?search={Uri.EscapeDataString(search ?? string.Empty)}&traceId={Uri.EscapeDataString(traceId ?? string.Empty)}&method={Uri.EscapeDataString(method ?? string.Empty)}&errorsOnly={errorsOnly}&pageNumber={pageNumber}&pageSize={pageSize}";
        return GetJsonAsync<PagedResult<RequestLogDto>>(path, cancellationToken);
    }

    /// <summary>读取 EA 返回的原始指标 JSON。</summary>
    /// <param name="symbol">需要查询的交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    public Task<ApiResult> GetMarketIndicatorsAsync(
        string? symbol,
        CancellationToken cancellationToken)
    {
        string path = $"api/market/indicators?symbol={Uri.EscapeDataString(symbol ?? string.Empty)}";
        return SendAsync(HttpMethod.Get, path, null, cancellationToken);
    }

    /// <summary>读取服务端多因子面板 JSON（技术因子与基本面）。</summary>
    /// <param name="symbol">需要查询的交易品种。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    public Task<ApiResult> GetMarketFactorsAsync(
        string? symbol,
        CancellationToken cancellationToken)
    {
        string path = $"api/market/factors?symbol={Uri.EscapeDataString(symbol ?? string.Empty)}";
        return SendAsync(HttpMethod.Get, path, null, cancellationToken);
    }

    /// <summary>读取黄金因子看板（因子卡、SHAP 归因、IC、体制、相关性与样本外回测）。</summary>
    /// <param name="symbol">交易品种代码。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>黄金看板接口结果。</returns>
    public Task<ApiResult> GetGoldDashboardAsync(
        string? symbol,
        CancellationToken cancellationToken)
    {
        string path = $"api/market/gold-dashboard?symbol={Uri.EscapeDataString(symbol ?? string.Empty)}";
        return SendAsync(HttpMethod.Get, path, null, cancellationToken);
    }

    /// <summary>读取当前用户的一页定时任务。</summary>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页任务数。</param>
    /// <param name="snapshotUtc">可选翻页快照。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>定时任务分页结果。</returns>
    public Task<ScheduledTaskPageDto> GetScheduledTaskPageAsync(
        int pageNumber,
        int pageSize,
        DateTimeOffset? snapshotUtc,
        CancellationToken cancellationToken)
    {
        string snapshot = snapshotUtc?.ToString("O", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        string path = $"api/scheduled-tasks?pageNumber={pageNumber}&pageSize={pageSize}&snapshotUtc={Uri.EscapeDataString(snapshot)}";
        return GetJsonAsync<ScheduledTaskPageDto>(path, cancellationToken);
    }

    /// <summary>立即执行应用内置的日志保留清理任务。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>本次清理结果反馈。</returns>
    public Task<ScheduledTaskOperationDto> RunLogRetentionAsync(CancellationToken cancellationToken)
    {
        return SendJsonForResultAsync<ScheduledTaskOperationDto>(
            HttpMethod.Post,
            "api/scheduled-tasks/system/log-retention/run-now",
            null,
            cancellationToken);
    }
    /// <summary>读取单个定时任务的最近结果和错误。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码的原始响应。</returns>
    public Task<ApiResult> GetScheduledTaskResultAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return SendAsync(HttpMethod.Get, $"api/scheduled-tasks/{id}/result", null, cancellationToken);
    }

    /// <summary>取消当前用户的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>任务操作反馈。</returns>
    public Task<ScheduledTaskOperationDto> CancelScheduledTaskAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return SendJsonForResultAsync<ScheduledTaskOperationDto>(
            HttpMethod.Post,
            $"api/scheduled-tasks/{id}/cancel",
            null,
            cancellationToken);
    }

    /// <summary>立即执行当前用户的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>任务操作反馈。</returns>
    public Task<ScheduledTaskOperationDto> RunScheduledTaskAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return SendJsonForResultAsync<ScheduledTaskOperationDto>(
            HttpMethod.Post,
            $"api/scheduled-tasks/{id}/run-now",
            null,
            cancellationToken);
    }

    /// <summary>永久删除当前用户的任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>任务操作反馈。</returns>
    public Task<ScheduledTaskOperationDto> DeleteScheduledTaskAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return SendJsonForResultAsync<ScheduledTaskOperationDto>(
            HttpMethod.Delete,
            $"api/scheduled-tasks/{id}",
            null,
            cancellationToken);
    }

    /// <summary>读取当前用户的一页定时微信消息任务。</summary>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页任务数。</param>
    /// <param name="snapshotUtc">可选翻页快照。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>只包含 message 类型任务的分页结果。</returns>
    public Task<ScheduledTaskPageDto> GetScheduledMessageTaskPageAsync(
        int pageNumber,
        int pageSize,
        DateTimeOffset? snapshotUtc,
        CancellationToken cancellationToken)
    {
        string snapshot = snapshotUtc?.ToString("O", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        string path = $"api/scheduled-message-tasks?pageNumber={pageNumber}&pageSize={pageSize}&snapshotUtc={Uri.EscapeDataString(snapshot)}";
        return GetJsonAsync<ScheduledTaskPageDto>(path, cancellationToken);
    }

    /// <summary>读取单个定时微信消息任务的完整配置，供配置界面编辑。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>任务详情；API 返回未找到时为空。</returns>
    public Task<ScheduledMessageTaskDetailDto?> GetScheduledMessageTaskDetailAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return GetOptionalJsonAsync<ScheduledMessageTaskDetailDto>(
            $"api/scheduled-message-tasks/{id}/detail",
            cancellationToken);
    }

    /// <summary>新增当前用户的定时微信消息任务。</summary>
    /// <param name="input">任务名称、消息内容和 Cron 表达式。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码的操作反馈。</returns>
    public Task<ApiResult> CreateScheduledMessageTaskAsync(
        ScheduledMessageTaskInputDto input,
        CancellationToken cancellationToken)
    {
        return SendJsonAsync(HttpMethod.Post, "api/scheduled-message-tasks", input, cancellationToken);
    }

    /// <summary>修改当前用户的定时微信消息任务。</summary>
    /// <param name="id">任务标识。</param>
    /// <param name="input">新的任务名称、消息内容、Cron 表达式和启用状态。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码的操作反馈。</returns>
    public Task<ApiResult> UpdateScheduledMessageTaskAsync(
        Guid id,
        ScheduledMessageTaskInputDto input,
        CancellationToken cancellationToken)
    {
        return SendJsonAsync(HttpMethod.Put, $"api/scheduled-message-tasks/{id}", input, cancellationToken);
    }

    /// <summary>读取开仓页面所需的交易品种和图表研究项设置。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>开仓页面设置。</returns>
    public Task<OpenPositionSettingsDto> GetOpenPositionSettingsAsync(CancellationToken cancellationToken)
    {
        return GetJsonAsync<OpenPositionSettingsDto>("api/open-position/settings", cancellationToken);
    }

    /// <summary>读取当前用户已启用的交易策略，供开仓页面渲染必选的多选列表。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>按名称排序的已启用策略。</returns>
    public Task<IReadOnlyList<TradingStrategyDto>> GetEnabledTradingStrategiesAsync(CancellationToken cancellationToken)
    {
        return GetJsonAsync<IReadOnlyList<TradingStrategyDto>>("api/trading-strategies?enabledOnly=true", cancellationToken);
    }

    /// <summary>保存当前用户选择的图表研究项。</summary>
    /// <param name="selectedStudies">需要保存的研究项标识。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码的原始响应。</returns>
    public Task<ApiResult> SaveChartStudiesAsync(
        IReadOnlyList<string> selectedStudies,
        CancellationToken cancellationToken)
    {
        return SendJsonAsync(
            HttpMethod.Put,
            "api/open-position/settings",
            new SaveChartStudiesRequest(selectedStudies),
            cancellationToken);
    }

    /// <summary>向 API 提交开仓请求并读取最终反馈。</summary>
    /// <param name="input">订单参数和页面状态。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>EA 响应和复盘保存状态。</returns>
    /// <exception cref="JsonException">API 返回无法解析的订单结果时抛出。</exception>
    public async Task<PlaceOrderResultDto> PlaceOrderAsync(
        PlaceOrderRequest input,
        CancellationToken cancellationToken)
    {
        ApiResult result = await SendJsonAsync(
            HttpMethod.Post,
            "api/open-position/orders",
            input,
            cancellationToken);
        return JsonSerializer.Deserialize<PlaceOrderResultDto>(result.Content, JsonSerializerOptions.Web)
            ?? throw new JsonException("OpenOrders API returned an empty order result.");
    }

    /// <summary>调用一个不需要请求正文的 API GET 接口。</summary>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    public Task<ApiResult> GetRawAsync(string path, CancellationToken cancellationToken)
    {
        return SendAsync(HttpMethod.Get, path, null, cancellationToken);
    }

    /// <summary>向 API POST 一个 JSON 正文。</summary>
    /// <typeparam name="TRequest">请求正文类型。</typeparam>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="input">待序列化的请求正文。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    public Task<ApiResult> PostJsonRawAsync<TRequest>(
        string path,
        TRequest input,
        CancellationToken cancellationToken)
    {
        return SendJsonAsync(HttpMethod.Post, path, input, cancellationToken);
    }

    /// <summary>向 API POST 一个没有正文的请求。</summary>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    public Task<ApiResult> PostRawAsync(string path, CancellationToken cancellationToken)
    {
        return SendAsync(HttpMethod.Post, path, null, cancellationToken);
    }

    /// <summary>向 API PUT 一个 JSON 正文。</summary>
    /// <typeparam name="TRequest">请求正文类型。</typeparam>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="input">待序列化的请求正文。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    public Task<ApiResult> PutJsonRawAsync<TRequest>(
        string path,
        TRequest input,
        CancellationToken cancellationToken)
    {
        return SendJsonAsync(HttpMethod.Put, path, input, cancellationToken);
    }

    /// <summary>向 API 发送一个没有正文的 DELETE 请求。</summary>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    public Task<ApiResult> DeleteRawAsync(string path, CancellationToken cancellationToken)
    {
        return SendAsync(HttpMethod.Delete, path, null, cancellationToken);
    }

    /// <summary>发送 JSON 请求并读取 API 原始响应。</summary>
    /// <typeparam name="TRequest">请求正文类型。</typeparam>
    /// <param name="method">HTTP 方法。</param>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="input">待序列化的请求正文。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    private Task<ApiResult> SendJsonAsync<TRequest>(
        HttpMethod method,
        string path,
        TRequest input,
        CancellationToken cancellationToken)
    {
        JsonContent content = JsonContent.Create(input);
        return SendAsync(method, path, content, cancellationToken);
    }

    /// <summary>发送请求、转发当前 Cookie，并读取 API 原始响应。</summary>
    /// <param name="method">HTTP 方法。</param>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="content">可选的 HTTP 正文。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保留 API 状态码和内容类型的响应。</returns>
    private async Task<ApiResult> SendAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = content;
        string? cookie = httpContextAccessor.HttpContext?.Request.Headers.Cookie.ToString();
        if (!string.IsNullOrWhiteSpace(cookie))
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        }

        using HttpResponseMessage response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        return new ApiResult(
            (int)response.StatusCode,
            responseContent,
            response.Content.Headers.ContentType?.ToString());
    }

    /// <summary>发送可选正文请求并反序列化必须成功的 JSON 响应。</summary>
    /// <typeparam name="TResponse">响应 JSON 类型。</typeparam>
    /// <param name="method">HTTP 方法。</param>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="content">可选的 HTTP 正文。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>反序列化后的响应。</returns>
    /// <exception cref="HttpRequestException">API 返回非成功状态码时抛出。</exception>
    /// <exception cref="JsonException">API 返回无法解析的 JSON 时抛出。</exception>
    private async Task<TResponse> SendJsonForResultAsync<TResponse>(
        HttpMethod method,
        string path,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        ApiResult result = await SendAsync(method, path, content, cancellationToken);
        if (result.StatusCode < 200 || result.StatusCode >= 300)
        {
            throw new HttpRequestException($"OpenOrders API returned HTTP {result.StatusCode}.");
        }

        return JsonSerializer.Deserialize<TResponse>(result.Content, JsonSerializerOptions.Web)
            ?? throw new JsonException("OpenOrders API returned an empty JSON response.");
    }

    /// <summary>读取并反序列化必须成功的 API JSON 响应。</summary>
    /// <typeparam name="TResponse">响应 JSON 类型。</typeparam>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>反序列化后的响应。</returns>
    /// <exception cref="HttpRequestException">API 返回非成功状态码时抛出。</exception>
    private async Task<TResponse> GetJsonAsync<TResponse>(
        string path,
        CancellationToken cancellationToken)
    {
        ApiResult result = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        if (result.StatusCode < 200 || result.StatusCode >= 300)
        {
            throw new HttpRequestException($"OpenOrders API returned HTTP {result.StatusCode}.");
        }

        return JsonSerializer.Deserialize<TResponse>(result.Content, JsonSerializerOptions.Web)
            ?? throw new JsonException("OpenOrders API returned an empty JSON response.");
    }

    /// <summary>读取可选 JSON 响应，并在 API 返回未找到时返回空。</summary>
    /// <typeparam name="TResponse">响应 JSON 类型。</typeparam>
    /// <param name="path">相对于 API 基址的路径。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>反序列化后的响应；HTTP 404 时为空。</returns>
    /// <exception cref="HttpRequestException">API 返回除 404 外的非成功状态码时抛出。</exception>
    private async Task<TResponse?> GetOptionalJsonAsync<TResponse>(
        string path,
        CancellationToken cancellationToken)
    {
        ApiResult result = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        if (result.StatusCode == StatusCodes.Status404NotFound)
        {
            return default;
        }

        if (result.StatusCode < 200 || result.StatusCode >= 300)
        {
            throw new HttpRequestException($"OpenOrders API returned HTTP {result.StatusCode}.");
        }

        return JsonSerializer.Deserialize<TResponse>(result.Content, JsonSerializerOptions.Web);
    }
}

/// <summary>保留 API 原始响应，供 Razor 页面原样转发给浏览器。</summary>
/// <param name="StatusCode">HTTP 状态码。</param>
/// <param name="Content">响应正文。</param>
/// <param name="ContentType">可选的内容类型。</param>
public sealed record ApiResult(int StatusCode, string Content, string? ContentType)
{
    /// <summary>获取 API 是否返回成功状态码。</summary>
    public bool IsSuccess => StatusCode is >= 200 and < 300;

    /// <summary>将 API 响应转换为 Razor Pages 内容结果。</summary>
    /// <returns>保留状态码和内容类型的 MVC 内容结果。</returns>
    public ContentResult ToContentResult()
    {
        return new ContentResult
        {
            StatusCode = StatusCode,
            Content = Content,
            ContentType = ContentType ?? "application/json; charset=utf-8"
        };
    }
}

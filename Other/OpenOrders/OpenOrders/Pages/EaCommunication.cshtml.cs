using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Pages;

/// <summary>EA 通信设置页：管理网站与 SuperEa 的 WebSocket 共享令牌与连接地址（主机、端口），展示网站与 EA 的连接状态并可发送只读测试请求；变更即时生效、无需重启网站。</summary>
/// <param name="eaCommunication">读写 EA 通信设置的服务。</param>
/// <param name="eaOrderClient">经 WebSocket 向 EA 发送请求的客户端，用于通道测试。</param>
/// <param name="eaClient">网站侧的 EA WebSocket 客户端服务，提供与 EA 的连接状态。</param>
/// <param name="logger">记录设置页保存异常的日志。</param>
[Authorize]
public sealed class EaCommunicationModel(
    EaCommunicationSettingsService eaCommunication,
    EaOrderClient eaOrderClient,
    EaWebSocketClientService eaClient,
    ILogger<EaCommunicationModel> logger) : PageModel
{
    /// <summary>把时间换算为北京时间展示时使用的时区。</summary>
    private static readonly TimeZoneInfo BeijingTimeZone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");

    /// <summary>表单中的 WebSocket 共享令牌；EA 的 WsToken 参数必须填相同值。</summary>
    [BindProperty]
    public string WsToken { get; set; } = "";

    /// <summary>表单中的 EA 主机（IP 地址或主机名）；留空表示使用默认回环地址 127.0.0.1，EA 的 WsHost 参数必须指向同一台机器。</summary>
    [BindProperty]
    public string WsHost { get; set; } = "";

    /// <summary>表单中的 EA WebSocket 监听端口文本；留空表示使用默认端口 5556，必须与 EA 的 WsPort 参数一致。</summary>
    [BindProperty]
    public string WsPort { get; set; } = "";

    /// <summary>当前生效的连接目标地址文本（主机:端口），供状态区展示。</summary>
    public string TargetAddressText { get; private set; } = "";

    /// <summary>连接目标是否来自页面保存的设置（而非默认回环地址与默认端口）。</summary>
    public bool TargetIsOverride { get; private set; }

    /// <summary>当前是否已保存页面设置（数据库里有设置行）；未保存时没有生效令牌，网站无法连接 EA。</summary>
    public bool UsesOverride { get; private set; }

    /// <summary>设置的最近保存说明（操作者与北京时间）；无设置行时为空。</summary>
    public string? OverrideUpdatedText { get; private set; }

    /// <summary>与 EA 的 WebSocket 连接状态说明（是否已连接、连接时间与对端）。</summary>
    public string WsStatusText { get; private set; } = "";

    /// <summary>网站是否已与 EA 建立 WebSocket 连接。</summary>
    public bool WsConnected { get; private set; }

    /// <summary>保存或操作失败时展示的错误说明。</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>保存或操作成功后展示的确认说明。</summary>
    public string? SuccessMessage { get; private set; }

    /// <summary>加载当前设置与 WebSocket 连接状态并显示页面。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>设置页面结果。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>校验并保存 EA 通信设置（令牌、主机与端口），保存成功后网站断开当前连接并按新设置自动重连。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含成功或错误提示。</returns>
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            string address = await eaCommunication.SaveSettingsAsync(WsToken, WsHost, WsPort, userName, cancellationToken);
            SuccessMessage = $"已保存：网站将按新设置连接 EA（{address}），令牌与地址即时生效。请确认已连接 EA（见上方连接状态）；若刚更换令牌或地址，需同步修改 EA 的 WsToken/WsHost/WsPort 参数并重启终端。";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "保存 EA 通信设置被拒绝。");
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "保存 EA 通信设置失败。");
            ErrorMessage = "保存失败，请稍后重试。";
        }

        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>生成一个新的 WebSocket 共享令牌并保存；新令牌会使 EA 端旧令牌立即失效，需同步修改 EA 的 WsToken 参数并重启终端。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，新令牌在成功提示中展示一次供复制。</returns>
    public async Task<IActionResult> OnPostGenerateTokenAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            string newToken = EaCommunicationSettingsService.GenerateWsToken();
            await eaCommunication.SaveTokenAsync(newToken, userName, cancellationToken);
            SuccessMessage = $"新令牌已生成并保存：{newToken}。请把这个值填入 EA 的 WsToken 参数并重启 MT5 终端，网站才能通过校验并连接 EA。";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "生成 EA WebSocket 令牌被拒绝。");
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "生成 EA WebSocket 令牌失败。");
            ErrorMessage = "生成令牌失败，请稍后重试。";
        }

        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>经 WebSocket 通道发送一次只读的指标请求（XAUUSD），验证与 EA 的连接与往返是否正常。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>设置页面结果，含测试结论。</returns>
    public async Task<IActionResult> OnPostTestWebSocketAsync(CancellationToken cancellationToken)
    {
        try
        {
            string payload = await eaOrderClient.SendAsync(
                "/api/GetIndicatorData?Symbol=XAUUSD",
                cancellationToken);
            SuccessMessage = $"WebSocket 通道测试成功：EA 已返回 XAUUSD 指标数据（{payload.Length} 字节）。";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "EA WebSocket 通道测试失败。");
            ErrorMessage = $"WebSocket 通道测试失败：{exception.Message}";
        }

        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>清除已保存的设置（令牌、主机与端口）：清除后站点没有生效令牌，将无法通过 EA 的校验，连接地址回退到默认回环地址与默认端口。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含清除结果提示。</returns>
    public async Task<IActionResult> OnPostResetAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            bool cleared = await eaCommunication.ClearAsync(userName, cancellationToken);
            SuccessMessage = cleared
                ? "已清除已保存的设置（令牌与连接地址）。网站将无法连接 EA，请重新设置令牌并同步到 EA 后再使用。"
                : "当前没有已保存的设置。";
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "清除 EA 通信设置失败。");
            ErrorMessage = "清除失败，请稍后重试。";
        }

        await LoadStateAsync(cancellationToken);
        return Page();
    }

    /// <summary>读取设置行与当前生效设置（令牌、主机与端口），组装页面展示所需的当前状态，并回填表单字段。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>状态加载完成后的任务。</returns>
    private async Task LoadStateAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? overrideSetting = await eaCommunication.GetOverrideAsync(cancellationToken);
        UsesOverride = overrideSetting != null;
        WsToken = await eaCommunication.GetWsTokenAsync(cancellationToken);
        WsHost = overrideSetting?.WsHost ?? "";
        WsPort = overrideSetting is { WsPort: > 0 }
            ? overrideSetting.WsPort.ToString()
            : "";
        (string targetHost, int targetPort) = await eaCommunication.GetWsEndpointAsync(cancellationToken);
        TargetAddressText = EaCommunicationSettingsService.FormatAddress(targetHost, targetPort);
        TargetIsOverride = overrideSetting != null
            && (!string.IsNullOrWhiteSpace(overrideSetting.WsHost) || overrideSetting.WsPort > 0);
        if (overrideSetting != null)
        {
            DateTime beijingTime = TimeZoneInfo.ConvertTimeFromUtc(overrideSetting.UpdatedUtc, BeijingTimeZone);
            OverrideUpdatedText = $"最近保存：{overrideSetting.UpdatedBy} · {beijingTime:yyyy-MM-dd HH:mm:ss}（北京时间）";
        }
        else
        {
            OverrideUpdatedText = null;
        }

        WsConnected = eaClient.IsConnected;
        if (WsConnected && eaClient.ConnectedAtUtc is DateTime connectedAtUtc)
        {
            DateTime beijingTime = TimeZoneInfo.ConvertTimeFromUtc(connectedAtUtc, BeijingTimeZone);
            WsStatusText = $"已连接 · {beijingTime:yyyy-MM-dd HH:mm:ss}（北京时间）· 对端 {eaClient.RemoteAddress}";
        }
        else
        {
            WsStatusText = "未连接（需 MT5 运行、EA 的 WsEnabled=true 且 WsToken 与本站一致，网站每 5 秒自动重连）";
        }
    }
}

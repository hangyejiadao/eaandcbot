using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Pages;

/// <summary>EA 通信设置页：管理网站与 SuperEa 的通信方式（NetMQ 或 WebSocket）、NetMQ 地址与 WebSocket 令牌，展示 EA 的 WebSocket 连接状态并可发送只读测试请求；变更即时生效、无需重启网站。</summary>
/// <param name="eaCommunication">读写 EA 通信设置的服务。</param>
/// <param name="eaOrderClient">经指定通道向 EA 发送请求的客户端，用于 WebSocket 通道测试。</param>
/// <param name="webSocketHub">EA 的 WebSocket 会话中枢，提供连接状态。</param>
/// <param name="logger">记录设置页保存异常的日志。</param>
[Authorize]
public sealed class EaCommunicationModel(
    EaCommunicationSettingsService eaCommunication,
    EaOrderClient eaOrderClient,
    EaWebSocketHub webSocketHub,
    ILogger<EaCommunicationModel> logger) : PageModel
{
    /// <summary>把时间换算为北京时间展示时使用的时区。</summary>
    private static readonly TimeZoneInfo BeijingTimeZone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");

    /// <summary>表单中待保存的 NetMQ 通信地址。</summary>
    [BindProperty]
    public string EaUrl { get; set; } = "";

    /// <summary>表单中选定的通信方式：netmq 或 websocket。</summary>
    [BindProperty]
    public string Transport { get; set; } = EaCommunicationSettingsService.TransportNetMq;

    /// <summary>表单中的 WebSocket 共享令牌；EA 的 WsToken 参数必须填相同值。</summary>
    [BindProperty]
    public string WsToken { get; set; } = "";

    /// <summary>当前生效的 NetMQ 通信地址。</summary>
    public string EffectiveUrl { get; private set; } = "";

    /// <summary>配置文件中的默认 NetMQ 通信地址，供对照展示。</summary>
    public string ConfiguredUrl { get; private set; } = "";

    /// <summary>当前生效的通信方式展示名。</summary>
    public string EffectiveTransportText { get; private set; } = "";

    /// <summary>当前设置是否来自页面保存的数据库覆盖值；否则来自配置文件与默认值。</summary>
    public bool UsesOverride { get; private set; }

    /// <summary>覆盖值的最近保存说明（操作者与北京时间）；无覆盖值时为空。</summary>
    public string? OverrideUpdatedText { get; private set; }

    /// <summary>EA 的 WebSocket 连接状态说明（是否已连入、连接时间与对端）。</summary>
    public string WsStatusText { get; private set; } = "";

    /// <summary>EA 是否已通过 WebSocket 连入。</summary>
    public bool WsConnected { get; private set; }

    /// <summary>保存或操作失败时展示的错误说明。</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>保存或操作成功后展示的确认说明。</summary>
    public string? SuccessMessage { get; private set; }

    /// <summary>加载当前生效设置、来源与 WebSocket 连接状态并显示页面。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>设置页面结果。</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadStateAsync(cancellationToken);
        EaUrl = EffectiveUrl;
        return Page();
    }

    /// <summary>校验并保存通信方式、NetMQ 地址与 WebSocket 令牌，保存成功后后续 EA 通信立即按新设置执行。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含成功或错误提示。</returns>
    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            EaCommunicationOptions saved = await eaCommunication.SaveAllAsync(
                EaUrl,
                Transport,
                WsToken,
                userName,
                cancellationToken);
            SuccessMessage = saved.UseWebSocket
                ? "已保存：通信方式为 WebSocket。请确认 EA 已连入（见上方连接状态），未连入前开仓与指标读取会失败，NetMQ 通道可随时切回。"
                : $"已保存：通信方式为 NetMQ，地址 {saved.NetMqUrl}，即时生效，无需重启。";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "保存 EA 通信设置被拒绝，地址={Url}，方式={Transport}", EaUrl, Transport);
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "保存 EA 通信设置失败，地址={Url}，方式={Transport}", EaUrl, Transport);
            ErrorMessage = "保存失败，请稍后重试。";
        }

        await LoadStateAsync(cancellationToken);
        if (SuccessMessage != null)
        {
            EaUrl = EffectiveUrl;
        }

        return Page();
    }

    /// <summary>生成一个新的 WebSocket 共享令牌并保存（其余设置保持现值）；新令牌会使 EA 端旧令牌立即失效，需同步修改 EA 的 WsToken 参数并重启终端。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，新令牌在成功提示中展示一次供复制。</returns>
    public async Task<IActionResult> OnPostGenerateTokenAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            EaCommunicationOptions current = await eaCommunication.GetOptionsAsync(cancellationToken);
            string newToken = EaCommunicationSettingsService.GenerateWsToken();
            await eaCommunication.SaveAllAsync(
                current.NetMqUrl,
                current.Transport,
                newToken,
                userName,
                cancellationToken);
            SuccessMessage = $"新令牌已生成并保存：{newToken}。请把这个值填入 EA 的 WsToken 参数并重启 MT5 终端，EA 才能连入。";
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
        EaUrl = EffectiveUrl;
        return Page();
    }

    /// <summary>经 WebSocket 通道发送一次只读的指标请求（XAUUSD），验证 EA 连入与往返是否正常；不影响当前选定的通信方式。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>设置页面结果，含测试结论。</returns>
    public async Task<IActionResult> OnPostTestWebSocketAsync(CancellationToken cancellationToken)
    {
        try
        {
            string payload = await eaOrderClient.SendViaWebSocketAsync(
                "/api/GetIndicatorData?Symbol=XAUUSD",
                cancellationToken);
            SuccessMessage = $"WebSocket 通道测试成功：EA 已返回 XAUUSD 指标数据（{payload.Length} 字节）。可以放心把通信方式切到 WebSocket。";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "EA WebSocket 通道测试失败。");
            ErrorMessage = $"WebSocket 通道测试失败：{exception.Message}";
        }

        await LoadStateAsync(cancellationToken);
        EaUrl = EffectiveUrl;
        return Page();
    }

    /// <summary>清除数据库覆盖值，恢复使用配置文件默认值（NetMQ 地址取配置 Url、通信方式回 NetMQ、令牌清空），清除后即时生效。</summary>
    /// <param name="cancellationToken">取消写入的标记。</param>
    /// <returns>设置页面结果，含恢复结果提示。</returns>
    public async Task<IActionResult> OnPostResetAsync(CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            bool cleared = await eaCommunication.ClearAsync(userName, cancellationToken);
            SuccessMessage = cleared
                ? "已清除页面保存的通信设置，恢复使用配置文件默认值，即时生效。"
                : "当前没有页面保存的通信设置，正在使用配置文件默认值。";
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "清除 EA 通信设置覆盖值失败。");
            ErrorMessage = "恢复默认失败，请稍后重试。";
        }

        await LoadStateAsync(cancellationToken);
        EaUrl = EffectiveUrl;
        return Page();
    }

    /// <summary>读取覆盖值与配置默认值，组装页面展示所需的当前状态，并回填表单字段。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>状态加载完成后的任务。</returns>
    private async Task LoadStateAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? overrideSetting = await eaCommunication.GetOverrideAsync(cancellationToken);
        EaCommunicationOptions options = await eaCommunication.GetOptionsAsync(cancellationToken);
        ConfiguredUrl = eaCommunication.GetConfiguredUrl();
        UsesOverride = overrideSetting != null;
        EffectiveUrl = options.NetMqUrl;
        EffectiveTransportText = options.UseWebSocket ? "WebSocket（EA 主动连入）" : "NetMQ（ZeroMQ）";
        Transport = options.Transport;
        WsToken = options.WsToken;
        if (overrideSetting != null)
        {
            DateTime beijingTime = TimeZoneInfo.ConvertTimeFromUtc(overrideSetting.UpdatedUtc, BeijingTimeZone);
            OverrideUpdatedText = $"最近保存：{overrideSetting.UpdatedBy} · {beijingTime:yyyy-MM-dd HH:mm:ss}（北京时间）";
        }
        else
        {
            OverrideUpdatedText = null;
        }

        WsConnected = webSocketHub.IsConnected;
        if (WsConnected && webSocketHub.ConnectedAtUtc is DateTime connectedAtUtc)
        {
            DateTime beijingTime = TimeZoneInfo.ConvertTimeFromUtc(connectedAtUtc, BeijingTimeZone);
            WsStatusText = $"已连入 · {beijingTime:yyyy-MM-dd HH:mm:ss}（北京时间）· 对端 {webSocketHub.RemoteAddress}";
        }
        else
        {
            WsStatusText = "未连入（需 MT5 运行且 EA 的 WsEnabled=true、WsToken 与本站一致）";
        }
    }
}

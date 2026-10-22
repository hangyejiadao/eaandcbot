namespace OpenOrders.Application.Services;

/// <summary>注册微信个人扫码接入及其后台接收器。</summary>
public static class WeixinRegistration
{
    /// <summary>使用禁止自动重定向、Cookie 和请求日志的专用客户端，避免扫码凭证进入日志或其他主机。</summary>
    /// <param name="services">网站服务集合。</param>
    /// <returns>包含微信扫码与后台接收服务的集合。</returns>
    public static IServiceCollection AddOpenOrdersWeixin(this IServiceCollection services)
    {
        services.AddSingleton<WeixinRuntime>();
        services.AddHttpClient("Weixin")
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        services.AddScoped<WeixinProtocolClient>();
        services.AddScoped<WeixinAccountService>();
        services.AddScoped<WeixinMessageService>();
        services.AddScoped<WeixinScheduledDeliveryService>();
        services.AddScoped<WeixinDirectDeliveryService>();
        services.AddSingleton<WeixinOutboundQueue>();
        services.AddHostedService<WeixinOutboundWorker>();
        services.AddHostedService<WeixinReceiver>();
        return services;
    }
}

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace OpenOrders.Application.Services;

/// <summary>授权闸门中间件：授权已过期（或从未取得有效授权）时，把已登录用户的页面请求重定向到授权过期说明页；接口、EA 中转、静态文件、授权设置页与 EA 通信设置页不受影响，自动交易等后台路径另有独立闸门。状态读取失败时放行，避免本地故障误锁全站。</summary>
/// <param name="next">管线中的下一个中间件。</param>
/// <param name="logger">记录闸门读取异常的日志。</param>
public sealed class LicenseGateMiddleware(RequestDelegate next, ILogger<LicenseGateMiddleware> logger)
{
    /// <summary>不受闸门拦截的路径前缀：授权设置与过期说明页是授权修复入口，EA 通信设置页是连接修复入口（无授权或授权过期时仍须能修改 EA 连接参数，才能恢复交易账号读取与授权复查），账户页承载登录与退出。</summary>
    private static readonly string[] AllowedPathPrefixes =
    {
        "/LicenseSettings",
        "/LicenseExpired",
        "/EaCommunication",
        "/Account"
    };

    /// <summary>检查当前请求是否被授权闸门放行：闸门状态为 Locked 或 NoLicense 时重定向到过期说明页，其余情况继续管线。</summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <param name="licenseSettings">读取授权状态缓存的服务。</param>
    /// <returns>本请求处理完成后的任务。</returns>
    public async Task InvokeAsync(HttpContext context, LicenseSettingsService licenseSettings)
    {
        if (!ShouldCheck(context))
        {
            await next(context);
            return;
        }

        LicenseGateState gateState;
        try
        {
            LicenseStatusView status = await licenseSettings.GetStatusAsync(context.RequestAborted);
            gateState = status.GateState;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "授权闸门读取授权状态失败，本次请求放行，路径={Path}", context.Request.Path.Value);
            await next(context);
            return;
        }

        if (gateState is LicenseGateState.Locked or LicenseGateState.NoLicense)
        {
            context.Response.Redirect("/LicenseExpired");
            return;
        }

        await next(context);
    }

    /// <summary>判断请求是否需要过闸门：仅已登录的页面请求参与；接口、EA 中转、Swagger 与带扩展名的静态文件请求直接跳过。</summary>
    /// <param name="context">当前 HTTP 上下文。</param>
    /// <returns>需要检查授权状态时为 true。</returns>
    private static bool ShouldCheck(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        string path = context.Request.Path.Value ?? "/";
        if (path.StartsWith("/api", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (path.StartsWith("/eawebsocket", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (string prefix in AllowedPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        string lastSegment = path[(path.LastIndexOf('/') + 1)..];
        if (lastSegment.Contains('.'))
        {
            return false;
        }

        return true;
    }
}

/// <summary>授权闸门中间件的注册扩展，供 Program.cs 在授权管线之后启用闸门。</summary>
public static class LicenseGateMiddlewareExtensions
{
    /// <summary>把授权闸门中间件加入管线：须放在认证与授权之后，闸门只处理已登录用户。</summary>
    /// <param name="app">应用构建器。</param>
    /// <returns>同一个应用构建器，便于链式调用。</returns>
    public static IApplicationBuilder UseLicenseGate(this IApplicationBuilder app)
    {
        return app.UseMiddleware<LicenseGateMiddleware>();
    }
}

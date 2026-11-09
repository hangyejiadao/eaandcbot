using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>管理员密码应急重置接口：把管理员账户密码直接重置为固定应急密码，账户不存在时新建。站点在公网可达，未加限制的重置接口等于把管理员账户交给任何人，故本接口只接受服务器回环地址发起的请求（须在服务器本机上调用），其余来源一律拒绝并记录日志。</summary>
/// <param name="userAccounts">执行管理员账户查找、密码重置与新建的账户服务。</param>
/// <param name="logger">记录被拒绝的外部调用。</param>
[ApiController]
[AllowAnonymous]
[Route("api/account/reset-admin-password")]
public sealed class AdminPasswordResetController(
    UserAccountService userAccounts,
    ILogger<AdminPasswordResetController> logger) : ControllerBase
{
    /// <summary>重置管理员账户密码（或在不存在时新建管理员账户）：仅回环地址可调用，非本机来源返回 403。</summary>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>成功返回实际账户名与是否新建；非本机调用返回 403。</returns>
    [HttpPost]
    public async Task<IActionResult> Reset(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        IPAddress? remoteAddress = HttpContext.Connection.RemoteIpAddress;
        if (remoteAddress is null || !IsLoopback(remoteAddress))
        {
            logger.LogWarning(
                "管理员密码重置被拒绝：调用来源不是服务器本机，来源={RemoteAddress}",
                remoteAddress);
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new { error = "该接口只能在服务器本机调用。" });
        }

        (bool created, string userName) = await userAccounts.ResetAdminPasswordAsync(cancellationToken);
        string message = created
            ? "管理员账户不存在，已新建并设置应急密码，请登录后立即修改密码。"
            : "管理员密码已重置为应急密码，请登录后立即修改密码。";
        return Ok(new { success = true, created, userName, message });
    }

    /// <summary>判断来源地址是否为回环地址，兼容 IPv4 映射成的 IPv6 形式。</summary>
    /// <param name="address">请求的来源 IP 地址。</param>
    /// <returns>回环地址时返回 true。</returns>
    private static bool IsLoopback(IPAddress address)
    {
        IPAddress normalized = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return IPAddress.IsLoopback(normalized);
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Security;
using OpenOrders.Application.Services;

namespace OpenOrders.Controllers;

/// <summary>基于用户表校验登录信息，并为已登录用户提供修改密码接口。</summary>
/// <param name="userAccounts">负责种子账户、凭据校验与密码修改的账户服务。</param>
/// <param name="logger">记录修改密码参数异常及完整堆栈的诊断日志。</param>
public sealed class AuthController(
    UserAccountService userAccounts,
    ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>校验用户名和密码是否与用户表中的账户匹配。</summary>
    /// <param name="input">待验证的用户名和密码。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>验证成功时返回账户用户名；凭据错误返回 401，用户表尚未初始化时返回 503。</returns>
    [HttpPost("api/auth/validate")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Validate([FromBody] LoginRequest input, CancellationToken cancellationToken)
    {
        if (!await userAccounts.HasAnyUserAsync(cancellationToken))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "账户尚未初始化，请联系管理员。"
            });
        }

        string? userName = await userAccounts.ValidateCredentialsAsync(input.UserName, input.Password, cancellationToken);
        if (userName is null)
        {
            return Unauthorized(new { error = "用户名或密码错误" });
        }

        return Ok(new { userName });
    }

    /// <summary>为当前登录账户修改密码，校验当前密码后才接受新密码。</summary>
    /// <param name="input">当前密码与新密码。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>修改成功时返回确认标记；当前密码错误或新密码不合规时返回 400 及原因。</returns>
    [HttpPost("api/auth/change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest input, CancellationToken cancellationToken)
    {
        string userName = User.Identity?.Name ?? string.Empty;
        try
        {
            await userAccounts.ChangePasswordAsync(userName, input.CurrentPassword, input.NewPassword, cancellationToken);
            return Ok(new { changed = true });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "修改密码参数无效，用户={UserName}", userName);
            return BadRequest(new { error = exception.Message });
        }
    }
}

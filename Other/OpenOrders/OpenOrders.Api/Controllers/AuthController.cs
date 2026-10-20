using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenOrders.Application.Security;

namespace OpenOrders.Api.Controllers;

/// <summary>验证前端提交的管理员登录信息。</summary>
/// <param name="configuration">包含管理员用户名和密码的部署配置。</param>
public sealed class AuthController(IConfiguration configuration) : ControllerBase
{
    /// <summary>验证用户名和密码是否与 API 部署配置一致。</summary>
    /// <param name="input">待验证的用户名和密码。</param>
    /// <returns>验证成功时返回用户名；凭据错误或未配置时返回错误状态。</returns>
    [HttpPost("api/auth/validate")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Validate([FromBody] LoginRequest input)
    {
        string expectedUserName = configuration["Authentication:UserName"] ?? string.Empty;
        string expectedPassword = configuration["Authentication:Password"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(expectedUserName) || string.IsNullOrEmpty(expectedPassword))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "API authentication is not configured."
            });
        }

        if (!string.Equals(input.UserName, expectedUserName, StringComparison.Ordinal)
            || !string.Equals(input.Password, expectedPassword, StringComparison.Ordinal))
        {
            return Unauthorized(new { error = "用户名或密码错误" });
        }

        return Ok(new { userName = expectedUserName });
    }
}

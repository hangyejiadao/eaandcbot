using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Security;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages.Account
{
    /// <summary>通过独立 API 校验管理员凭据，并在 Web 前端建立 Cookie 会话。</summary>
    /// <param name="api">OpenOrders API 客户端。</param>
    public class LoginModel(OpenOrdersApiClient api) : PageModel
    {
        /// <summary>获取或设置管理员用户名。</summary>
        [BindProperty]
        public string UserName { get; set; } = string.Empty;

        /// <summary>获取或设置管理员密码。</summary>
        [BindProperty]
        public string Password { get; set; } = string.Empty;

        /// <summary>获取或设置登录失败时显示的安全错误说明。</summary>
        public string ErrorMessage { get; set; } = string.Empty;

        /// <summary>显示登录页面。</summary>
        public void OnGet()
        {
        }

        /// <summary>调用 API 验证凭据，成功后签发 Web 前端 Cookie。</summary>
        /// <returns>成功时跳转开仓页面，失败时重新显示登录页面。</returns>
        public async Task<IActionResult> OnPostAsync()
        {
            ApiResult validation = await api.ValidateLoginAsync(
                new LoginRequest(UserName, Password),
                HttpContext.RequestAborted);
            if (!validation.IsSuccess)
            {
                ErrorMessage = "用户名或密码错误";
                return Page();
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, UserName)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = false,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(2)
                });
            return RedirectToPage("/OpenPosition");
        }
    }
}
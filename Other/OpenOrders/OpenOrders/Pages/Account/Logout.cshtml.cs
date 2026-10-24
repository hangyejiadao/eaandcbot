using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OpenOrders.Pages.Account
{
    /// <summary>清除 Web 前端 Cookie 会话并返回独立登录页。</summary>
    public class LogoutModel : PageModel
    {
        /// <summary>直接访问退出地址时返回控制台首页，不执行退出。</summary>
        /// <returns>指向开仓页面的重定向。</returns>
        public IActionResult OnGet()
        {
            return RedirectToPage("/OpenPosition");
        }

        /// <summary>注销当前 Cookie 会话并跳转登录页，重新登录前受保护页面不可访问。</summary>
        /// <returns>指向登录页面的重定向。</returns>
        public async Task<IActionResult> OnPostAsync()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToPage("/Account/Login");
        }
    }
}

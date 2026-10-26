using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenOrders.Application.Security;
using OpenOrders.Application.Services;

namespace OpenOrders.Pages.Account
{
    /// <summary>修改当前登录账户的密码，先校验当前密码和两次新密码输入再调用账户 API。</summary>
    /// <param name="api">转发当前登录 Cookie 调用账户 API 的客户端。</param>
    /// <param name="logger">记录 API 错误响应解析异常及完整堆栈的诊断日志。</param>
    [Authorize]
    public class ChangePasswordModel(OpenOrdersApiClient api, ILogger<ChangePasswordModel> logger) : PageModel
    {
        /// <summary>当前密码，用于确认操作来自账户本人。</summary>
        [BindProperty]
        public string CurrentPassword { get; set; } = "";

        /// <summary>希望设置的新密码。</summary>
        [BindProperty]
        public string NewPassword { get; set; } = "";

        /// <summary>重复输入的新密码，必须与新密码一致。</summary>
        [BindProperty]
        public string ConfirmPassword { get; set; } = "";

        /// <summary>校验失败或 API 拒绝时展示的错误说明。</summary>
        public string? ErrorMessage { get; set; }

        /// <summary>修改成功后展示的确认说明。</summary>
        public string? SuccessMessage { get; set; }

        /// <summary>显示空白的修改密码表单。</summary>
        public void OnGet()
        {
        }

        /// <summary>校验表单后调用账户 API 修改密码，成功后清空密码输入并提示使用新密码登录。</summary>
        /// <param name="cancellationToken">取消 API 请求的标记。</param>
        /// <returns>始终返回本页，错误与成功信息通过页内提示展示。</returns>
        public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
        {
            if (!string.Equals(NewPassword, ConfirmPassword, StringComparison.Ordinal))
            {
                ErrorMessage = "两次输入的新密码不一致。";
                return Page();
            }

            ApiResult result = await api.ChangePasswordAsync(
                new ChangePasswordRequest(CurrentPassword, NewPassword),
                cancellationToken);
            if (result.IsSuccess)
            {
                SuccessMessage = "密码已修改，下次登录请使用新密码。";
                CurrentPassword = "";
                NewPassword = "";
                ConfirmPassword = "";
                return Page();
            }

            ErrorMessage = ReadError(result) ?? "修改失败，请稍后重试。";
            return Page();
        }

        /// <summary>从 API 的 JSON 错误响应中提取 error 说明，响应格式异常时返回 null 并记录原始异常。</summary>
        /// <param name="result">账户 API 返回的失败响应。</param>
        /// <returns>API 提供的错误说明；无法解析时为 null。</returns>
        private string? ReadError(ApiResult result)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(result.Content);
                if (document.RootElement.TryGetProperty("error", out JsonElement error))
                {
                    return error.GetString();
                }
            }
            catch (JsonException exception)
            {
                logger.LogError(exception, "解析修改密码 API 错误响应失败，状态码={StatusCode}", result.StatusCode);
            }

            return null;
        }
    }
}

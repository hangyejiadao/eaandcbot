namespace OpenOrders.Application.Security;

/// <summary>表示已登录用户提交给 API 的修改密码请求。</summary>
/// <param name="CurrentPassword">当前密码，用于确认操作来自账户本人。</param>
/// <param name="NewPassword">希望设置的新密码。</param>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

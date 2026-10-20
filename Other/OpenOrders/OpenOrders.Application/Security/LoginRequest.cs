namespace OpenOrders.Application.Security;

/// <summary>表示前端提交给 API 的管理员登录验证请求。</summary>
/// <param name="UserName">管理员用户名。</param>
/// <param name="Password">管理员密码。</param>
public sealed record LoginRequest(string UserName, string Password);

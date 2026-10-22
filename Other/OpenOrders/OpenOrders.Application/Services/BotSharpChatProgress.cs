namespace OpenOrders.Application.Services;

/// <summary>描述流式对话中一个可安全展示给当前用户的执行步骤状态。</summary>
/// <param name="Id">本轮对话内稳定的步骤标识，用于把运行中状态更新为完成或失败。</param>
/// <param name="Kind">步骤类别，例如 system、model、tool 或 save。</param>
/// <param name="Status">状态值：running、completed 或 failed。</param>
/// <param name="Title">适合直接显示在聊天界面的步骤标题。</param>
/// <param name="Detail">可选的脱敏补充说明，不得包含凭证、完整工具参数或上游原始正文。</param>
public sealed record BotSharpChatProgress(
    string Id,
    string Kind,
    string Status,
    string Title,
    string? Detail = null);
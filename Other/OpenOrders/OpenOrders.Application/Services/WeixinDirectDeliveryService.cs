using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>直接向当前用户最近一次授权的微信私聊投递文字，不执行 AI 或创建新对话。</summary>
/// <param name="database">当前用户的微信账号和会话映射数据库。</param>
/// <param name="protocol">不自动重试的微信 iLink 协议客户端。</param>
/// <param name="protection">解密登录凭证及私聊上下文凭证的数据保护服务。</param>
/// <param name="logger">记录上下文凭证被确认失效及清理结果的诊断日志。</param>
public sealed class WeixinDirectDeliveryService(
    OpenOrdersDbContext database,
    WeixinProtocolClient protocol,
    IDataProtectionProvider protection,
    ILogger<WeixinDirectDeliveryService> logger)
{
    /// <summary>把一段文字按微信协议上限分段发送到当前用户已绑定的扫码私聊。</summary>
    /// <param name="owner">已经认证的网站用户名。</param>
    /// <param name="text">需要直接投递的文字；空值或超长内容会被明确处理。</param>
    /// <param name="clientId">可选的幂等调用标识，只允许字母、数字、下划线和连字符。</param>
    /// <param name="cancellationToken">调用取消标记。</param>
    /// <returns>微信接口确认接收的文字分段数。</returns>
    /// <exception cref="ArgumentException">文字为空或调用标识格式无效时抛出。</exception>
    /// <exception cref="InvalidOperationException">微信绑定或扫码私聊上下文不可用，或上下文凭证已被微信确认失效时抛出；确认失效时本地保存的凭证会被清除。</exception>
    /// <exception cref="CryptographicException">保存的凭证无法解密时抛出。</exception>
    public async Task<int> SendAsync(
        string owner,
        string text,
        string? clientId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(owner))
        {
            throw new ArgumentException("网站用户名不能为空。", nameof(owner));
        }
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("微信消息不能为空。", nameof(text));
        }
        string normalizedClientId = NormalizeClientId(clientId);
        string normalizedText = text.Trim();
        if (Encoding.UTF8.GetByteCount(normalizedText) > 27600)
        {
            throw new ArgumentException("微信消息最多约 27600 个 UTF-8 字节。", nameof(text));
        }
        var account = await database.WeixinAccounts.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.Status != "expired",
            cancellationToken) ?? throw new InvalidOperationException("当前用户没有可用的微信绑定，请先扫码登录。");
        if (string.IsNullOrWhiteSpace(account.AllowedUserId))
        {
            throw new InvalidOperationException("微信绑定缺少已授权的扫码人标识，请重新扫码登录。");
        }
        var mapping = await database.WeixinConversations.AsNoTracking().SingleOrDefaultAsync(
            item => item.UserName == owner && item.BotId == account.BotId && item.PeerId == account.AllowedUserId,
            cancellationToken);
        if (mapping == null || string.IsNullOrWhiteSpace(mapping.ProtectedContextToken))
        {
            throw new InvalidOperationException("尚无可用的微信私聊上下文，请先从该微信账号向机器人发送一条文字消息。");
        }

        IDataProtector accountProtector = protection.CreateProtector("OpenOrders.WeixinTokens.v1");
        IDataProtector contextProtector = protection.CreateProtector("OpenOrders.WeixinContextTokens.v1");
        string token = accountProtector.Unprotect(account.ProtectedToken);
        string contextToken = contextProtector.Unprotect(mapping.ProtectedContextToken);
        var parts = WeixinMessageService.SplitReply(normalizedText);
        try
        {
            for (var index = 0; index < parts.Count; index++)
            {
                await protocol.SendTextAsync(
                    account.BaseUrl,
                    token,
                    account.AllowedUserId,
                    contextToken,
                    $"{normalizedClientId}-{index}",
                    parts[index],
                    cancellationToken);
            }
        }
        catch (WeixinProtocolException exception) when (WeixinContextInvalidation.IsConfirmedDead(exception))
        {
            logger.LogError(exception, "微信上下文凭证已被确认失效，清除本地保存的上下文，用户={UserName}", owner);
            using var clearTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await WeixinContextInvalidation.ClearAsync(
                database, owner, account.BotId, account.AllowedUserId, clearTimeout.Token);
            throw new InvalidOperationException(WeixinContextInvalidation.UserMessage, exception);
        }
        return parts.Count;
    }

    /// <summary>校验调用方提供的幂等标识；未提供时生成新的安全标识。</summary>
    /// <param name="clientId">可选的调用方标识。</param>
    /// <returns>可直接拼接文字分段序号的稳定前缀。</returns>
    /// <exception cref="ArgumentException">标识过长或包含不安全字符时抛出。</exception>
    private static string NormalizeClientId(string? clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return $"openorders-direct-{Guid.NewGuid():N}";
        }
        string normalized = clientId.Trim();
        if (normalized.Length > 96 || normalized.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '_' and not '-'))
        {
            throw new ArgumentException("clientId 最多 96 个字符，只允许字母、数字、下划线和连字符。", nameof(clientId));
        }
        return normalized;
    }
}

/// <summary>直接微信投递接口的请求正文。</summary>
/// <param name="Text">需要发送的文字内容。</param>
/// <param name="ClientId">可选的幂等标识；重复调用时应复用同一标识并配合相同文字。</param>
public sealed record WeixinDirectMessageInput(string Text, string? ClientId = null);
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>管理网站与 SuperEa 的 WebSocket 通信设置：页面保存的共享令牌存入数据库单行设置，每次通信前现读现用，修改后即时生效、无需重启。</summary>
/// <param name="database">网站共用的数据库。</param>
/// <param name="logger">记录设置变更上下文的日志。</param>
public sealed class EaCommunicationSettingsService(
    OpenOrdersDbContext database,
    ILogger<EaCommunicationSettingsService> logger)
{
    /// <summary>解析当前生效的 WebSocket 共享令牌：取页面保存的值，未保存过时为空字符串（此时 WebSocket 端点拒绝一切连接）。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>当前生效的 WebSocket 共享令牌；未设置时为空字符串。</returns>
    public async Task<string> GetWsTokenAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await GetOverrideAsync(cancellationToken);
        string token = setting?.WsToken?.Trim() ?? string.Empty;
        return token;
    }

    /// <summary>校验 WebSocket 令牌：只允许字母、数字、连字符与下划线，最长 128 个字符；保存时另行要求非空，本方法本身允许空串（表示尚未设置）。</summary>
    /// <param name="token">待校验的令牌文本。</param>
    /// <returns>去空白后的令牌。</returns>
    /// <exception cref="ArgumentException">令牌过长或含不允许的字符时抛出。</exception>
    public static string ValidateWsToken(string? token)
    {
        string candidate = (token ?? string.Empty).Trim();
        if (candidate.Length > 128)
        {
            throw new ArgumentException("WebSocket 令牌过长，最多 128 个字符。", nameof(token));
        }

        foreach (char character in candidate)
        {
            bool allowed = char.IsAsciiLetterOrDigit(character) || character == '-' || character == '_';
            if (!allowed)
            {
                throw new ArgumentException("WebSocket 令牌只能包含字母、数字、连字符与下划线。", nameof(token));
            }
        }

        return candidate;
    }

    /// <summary>生成一个新的 WebSocket 共享令牌（32 位十六进制字符，密码学随机）。</summary>
    /// <returns>新令牌文本。</returns>
    public static string GenerateWsToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(16);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>读取页面保存的 EA 通信设置行，未保存过时返回空。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>设置记录；从未保存时为 null。</returns>
    public async Task<EaCommunicationSetting?> GetOverrideAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await database.EaCommunicationSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
        return setting;
    }

    /// <summary>保存 WebSocket 共享令牌：校验后写入单行设置，之后 EA 连入与既有连接的令牌校验立即改用新令牌。</summary>
    /// <param name="wsToken">WebSocket 共享令牌，必须非空。</param>
    /// <param name="updatedBy">执行保存的已认证用户名。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>规范化后实际保存的令牌。</returns>
    /// <exception cref="ArgumentException">操作者为空，或令牌为空、过长或含不允许的字符时抛出。</exception>
    public async Task<string> SaveTokenAsync(
        string? wsToken,
        string updatedBy,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("保存 EA 通信设置时操作者不能为空。", nameof(updatedBy));
        }

        string normalizedToken = ValidateWsToken(wsToken);
        if (normalizedToken.Length == 0)
        {
            throw new ArgumentException("请先设置 WebSocket 令牌，并把相同令牌填入 EA 的 WsToken 参数，EA 才能连入。", nameof(wsToken));
        }

        EaCommunicationSetting? setting = await database.EaCommunicationSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            setting = new EaCommunicationSetting();
            database.EaCommunicationSettings.Add(setting);
        }

        setting.WsToken = normalizedToken;
        setting.UpdatedBy = updatedBy;
        setting.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "EA WebSocket 令牌已保存，操作者={UserName}",
            updatedBy);
        return normalizedToken;
    }

    /// <summary>清除页面保存的设置行：清除后站点没有生效令牌，EA 将无法连入，直到重新保存令牌。</summary>
    /// <param name="updatedBy">执行清除的已认证用户名，仅用于日志记录。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>原本存在设置行并已清除时为 true；本来就没有设置行时为 false。</returns>
    /// <exception cref="ArgumentException">操作者为空时抛出。</exception>
    public async Task<bool> ClearAsync(string updatedBy, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("清除 EA 通信设置时操作者不能为空。", nameof(updatedBy));
        }

        EaCommunicationSetting? setting = await database.EaCommunicationSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            return false;
        }

        database.EaCommunicationSettings.Remove(setting);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "EA 通信设置已清除（WebSocket 令牌不再生效），操作者={UserName}",
            updatedBy);
        return true;
    }
}

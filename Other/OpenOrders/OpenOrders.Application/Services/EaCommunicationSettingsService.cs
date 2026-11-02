using System.Net;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>管理网站与 SuperEa 的 WebSocket 通信设置：页面保存的共享令牌与连接地址（主机、端口）存入数据库单行设置，每次通信前现读现用，修改后即时生效、无需重启。</summary>
/// <param name="database">网站共用的数据库。</param>
/// <param name="logger">记录设置变更上下文的日志。</param>
public sealed class EaCommunicationSettingsService(
    OpenOrdersDbContext database,
    ILogger<EaCommunicationSettingsService> logger)
{
    /// <summary>默认的 EA 主机：EA 与站点同机部署时使用的回环地址；页面未单独保存主机时用它拼连接地址。</summary>
    public const string DefaultWsHost = "127.0.0.1";

    /// <summary>默认的 EA WebSocket 监听端口，与 EA 预设 WsPort 的出厂值一致；页面未单独保存端口时用它拼连接地址。</summary>
    public const int DefaultWsPort = 5556;
    /// <summary>解析当前生效的 WebSocket 共享令牌：取页面保存的值，未保存过时为空字符串（此时 WebSocket 端点拒绝一切连接）。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>当前生效的 WebSocket 共享令牌；未设置时为空字符串。</returns>
    public async Task<string> GetWsTokenAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await GetOverrideAsync(cancellationToken);
        string token = setting?.WsToken?.Trim() ?? string.Empty;
        return token;
    }

    /// <summary>解析当前生效的 EA 连接端点：取页面保存的主机与端口，未保存或为空时逐项回退到默认回环地址与默认端口。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>生效的主机与端口组成的二元组。</returns>
    public async Task<(string Host, int Port)> GetWsEndpointAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await GetOverrideAsync(cancellationToken);
        string host = string.IsNullOrWhiteSpace(setting?.WsHost)
            ? DefaultWsHost
            : setting.WsHost.Trim();
        int port = setting is { WsPort: > 0 }
            ? setting.WsPort
            : DefaultWsPort;
        return (host, port);
    }

    /// <summary>把主机与端口拼成状态展示用的地址文本（主机:端口）。</summary>
    /// <param name="host">EA 主机（IP 地址或主机名）。</param>
    /// <param name="port">EA WebSocket 监听端口。</param>
    /// <returns>形如 127.0.0.1:5556 的地址文本。</returns>
    public static string FormatAddress(string host, int port)
    {
        return $"{host}:{port}";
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

    /// <summary>校验 EA 主机：允许为空（表示使用默认回环地址）；非空时必须是 IP 地址或主机名，最长 255 个字符，不得带协议、端口或路径。</summary>
    /// <param name="host">待校验的主机文本。</param>
    /// <returns>去空白后的主机文本；输入为空时返回空字符串。</returns>
    /// <exception cref="ArgumentException">主机过长或格式不合法时抛出。</exception>
    public static string ValidateWsHost(string? host)
    {
        string candidate = (host ?? string.Empty).Trim();
        if (candidate.Length == 0)
        {
            return string.Empty;
        }

        if (candidate.Length > 255)
        {
            throw new ArgumentException("EA 主机过长，最多 255 个字符。", nameof(host));
        }

        if (IPAddress.TryParse(candidate, out _))
        {
            return candidate;
        }

        foreach (char character in candidate)
        {
            bool allowed = char.IsAsciiLetterOrDigit(character)
                || character == '-'
                || character == '.';
            if (!allowed)
            {
                throw new ArgumentException("EA 主机只能填写 IP 地址或主机名，不要带协议、端口或路径。", nameof(host));
            }
        }

        if (candidate.StartsWith('.') || candidate.EndsWith('.') || candidate.StartsWith('-'))
        {
            throw new ArgumentException("EA 主机格式不正确，请填写 IP 地址或主机名。", nameof(host));
        }

        return candidate;
    }

    /// <summary>校验 EA WebSocket 监听端口：允许为空（表示使用默认端口）；非空时必须是 1–65535 的整数。</summary>
    /// <param name="portText">待校验的端口文本。</param>
    /// <returns>解析出的端口数值；输入为空时返回 0（表示使用默认端口）。</returns>
    /// <exception cref="ArgumentException">端口不是整数或超出 1–65535 时抛出。</exception>
    public static int ValidateWsPort(string? portText)
    {
        string candidate = (portText ?? string.Empty).Trim();
        if (candidate.Length == 0)
        {
            return 0;
        }

        if (!int.TryParse(candidate, out int port) || port < 1 || port > 65535)
        {
            throw new ArgumentException("EA 端口必须是 1–65535 之间的整数。", nameof(portText));
        }

        return port;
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

        string normalizedToken = ValidateNonEmptyToken(wsToken);
        EaCommunicationSetting setting = await UpsertRowAsync(cancellationToken);
        setting.WsToken = normalizedToken;
        setting.UpdatedBy = updatedBy;
        setting.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "EA WebSocket 令牌已保存，操作者={UserName}",
            updatedBy);
        return normalizedToken;
    }

    /// <summary>保存完整的 EA 通信设置（令牌、主机与端口）：逐项校验后写入单行设置，网站随后按新地址自动重连；主机或端口留空表示使用默认值。</summary>
    /// <param name="wsToken">WebSocket 共享令牌，必须非空。</param>
    /// <param name="wsHost">EA 主机（IP 地址或主机名），可为空（使用默认回环地址）。</param>
    /// <param name="wsPortText">EA WebSocket 监听端口文本，可为空（使用默认端口）。</param>
    /// <param name="updatedBy">执行保存的已认证用户名。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>保存后生效的连接地址文本（主机:端口）。</returns>
    /// <exception cref="ArgumentException">操作者为空，或任一设置项不合法时抛出。</exception>
    public async Task<string> SaveSettingsAsync(
        string? wsToken,
        string? wsHost,
        string? wsPortText,
        string updatedBy,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("保存 EA 通信设置时操作者不能为空。", nameof(updatedBy));
        }

        string normalizedToken = ValidateNonEmptyToken(wsToken);
        string normalizedHost = ValidateWsHost(wsHost);
        int normalizedPort = ValidateWsPort(wsPortText);
        EaCommunicationSetting setting = await UpsertRowAsync(cancellationToken);
        setting.WsToken = normalizedToken;
        setting.WsHost = normalizedHost;
        setting.WsPort = normalizedPort;
        setting.UpdatedBy = updatedBy;
        setting.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        string effectiveHost = normalizedHost.Length == 0 ? DefaultWsHost : normalizedHost;
        int effectivePort = normalizedPort == 0 ? DefaultWsPort : normalizedPort;
        string effectiveAddress = FormatAddress(effectiveHost, effectivePort);
        logger.LogInformation(
            "EA 通信设置已保存，连接地址={Address}，操作者={UserName}",
            effectiveAddress,
            updatedBy);
        return effectiveAddress;
    }

    /// <summary>校验保存用的令牌：先过通用令牌校验，再要求非空（空令牌会使 EA 无法连入）。</summary>
    /// <param name="wsToken">待校验的令牌文本。</param>
    /// <returns>规范化后的非空令牌。</returns>
    /// <exception cref="ArgumentException">令牌为空、过长或含不允许的字符时抛出。</exception>
    private static string ValidateNonEmptyToken(string? wsToken)
    {
        string normalizedToken = ValidateWsToken(wsToken);
        if (normalizedToken.Length == 0)
        {
            throw new ArgumentException("请先设置 WebSocket 令牌，并把相同令牌填入 EA 的 WsToken 参数，EA 才能连入。", nameof(wsToken));
        }

        return normalizedToken;
    }

    /// <summary>取出单行设置记录，不存在时新建一行并登记到数据库上下文（尚未落库）。</summary>
    /// <param name="cancellationToken">本次读写取消标记。</param>
    /// <returns>可供修改并保存的设置记录。</returns>
    private async Task<EaCommunicationSetting> UpsertRowAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await database.EaCommunicationSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            setting = new EaCommunicationSetting();
            database.EaCommunicationSettings.Add(setting);
        }

        return setting;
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

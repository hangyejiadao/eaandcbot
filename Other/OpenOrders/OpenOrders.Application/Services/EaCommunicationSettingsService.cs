using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>管理网站与 SuperEa 的通信设置：页面保存的覆盖值存入数据库并优先于配置文件默认值，每次通信前现读现用，修改后即时生效、无需重启。</summary>
/// <param name="database">网站共用的数据库。</param>
/// <param name="configuration">提供配置文件默认 Url 的配置。</param>
/// <param name="logger">记录设置变更上下文的日志。</param>
public sealed class EaCommunicationSettingsService(
    OpenOrdersDbContext database,
    IConfiguration configuration,
    ILogger<EaCommunicationSettingsService> logger)
{
    /// <summary>解析当前生效的 EA 通信地址：数据库存在覆盖值时用覆盖值，否则回退到配置文件中的 Url。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>当前生效的 EA 通信地址；数据库与配置都没有时为空字符串。</returns>
    public async Task<string> GetUrlAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await GetOverrideAsync(cancellationToken);
        if (setting != null && !string.IsNullOrWhiteSpace(setting.Url))
        {
            return setting.Url;
        }

        return configuration["Url"] ?? string.Empty;
    }

    /// <summary>通信方式常量：沿用 ZeroMQ（NetMQ）请求-应答通道。</summary>
    public const string TransportNetMq = "netmq";

    /// <summary>通信方式常量：经 EA 主动连入站点的 WebSocket 长连接通信。</summary>
    public const string TransportWebSocket = "websocket";

    /// <summary>解析当前生效的完整 EA 通信选项：通信方式、NetMQ 地址与 WebSocket 令牌都取数据库覆盖值（无覆盖时用默认值）。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>当前生效的 EA 通信选项。</returns>
    public async Task<EaCommunicationOptions> GetOptionsAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await GetOverrideAsync(cancellationToken);
        string netMqUrl = setting != null && !string.IsNullOrWhiteSpace(setting.Url)
            ? setting.Url
            : configuration["Url"] ?? string.Empty;
        string transport = NormalizeTransport(setting?.Transport);
        string wsToken = setting?.WsToken?.Trim() ?? string.Empty;
        return new EaCommunicationOptions
        {
            Transport = transport,
            NetMqUrl = netMqUrl,
            WsToken = wsToken
        };
    }

    /// <summary>把通信方式文本规范化为受支持的常量值：空或未知值一律回退为 NetMQ，保证既有行为不变。</summary>
    /// <param name="transport">待规范化的通信方式文本。</param>
    /// <returns>规范化后的通信方式：websocket 或 netmq。</returns>
    public static string NormalizeTransport(string? transport)
    {
        string candidate = (transport ?? string.Empty).Trim().ToLowerInvariant();
        return candidate == TransportWebSocket ? TransportWebSocket : TransportNetMq;
    }

    /// <summary>校验 WebSocket 令牌：可为空（表示尚未设置，此时 WebSocket 端点拒绝一切连接）；非空时只允许字母、数字、连字符与下划线，最长 128 个字符。</summary>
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

    /// <summary>读取页面保存的 EA 通信地址覆盖值，未保存过时返回空。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>覆盖值记录；从未保存时为 null。</returns>
    public async Task<EaCommunicationSetting?> GetOverrideAsync(CancellationToken cancellationToken)
    {
        EaCommunicationSetting? setting = await database.EaCommunicationSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
        return setting;
    }

    /// <summary>读取配置文件中的默认 EA 通信地址，供设置页展示对照。</summary>
    /// <returns>配置项 Url 的值；未配置时为空字符串。</returns>
    public string GetConfiguredUrl()
    {
        return configuration["Url"] ?? string.Empty;
    }

    /// <summary>保存 EA 通信地址覆盖值：校验并规范化后写入单行设置，之后发起的 EA 通信立即改用新地址。</summary>
    /// <param name="url">待保存的通信地址，形如 tcp://localhost:5556。</param>
    /// <param name="updatedBy">执行保存的已认证用户名。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>规范化后实际保存的通信地址。</returns>
    /// <exception cref="ArgumentException">操作者为空，或地址为空、过长、协议不是 tcp、缺少主机或端口时抛出。</exception>
    public async Task<string> SaveAsync(string? url, string updatedBy, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("保存 EA 通信设置时操作者不能为空。", nameof(updatedBy));
        }

        string normalizedUrl = ValidateUrl(url);
        EaCommunicationSetting? setting = await database.EaCommunicationSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            setting = new EaCommunicationSetting();
            database.EaCommunicationSettings.Add(setting);
        }

        setting.Url = normalizedUrl;
        setting.UpdatedBy = updatedBy;
        setting.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "EA 通信地址已保存为 {Url}，操作者={UserName}",
            normalizedUrl,
            updatedBy);
        return normalizedUrl;
    }

    /// <summary>保存完整的 EA 通信设置：NetMQ 地址、通信方式与 WebSocket 令牌一并校验后写入单行设置，之后发起的 EA 通信立即按新设置执行。</summary>
    /// <param name="url">NetMQ 通信地址，形如 tcp://localhost:5556。</param>
    /// <param name="transport">通信方式：netmq 或 websocket（不区分大小写，其余值视为不合法）。</param>
    /// <param name="wsToken">WebSocket 共享令牌；通信方式为 websocket 时必须非空。</param>
    /// <param name="updatedBy">执行保存的已认证用户名。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>实际保存后的完整通信选项。</returns>
    /// <exception cref="ArgumentException">操作者为空、地址不合法、通信方式不受支持，或选用 WebSocket 但令牌为空或不合法时抛出。</exception>
    public async Task<EaCommunicationOptions> SaveAllAsync(
        string? url,
        string? transport,
        string? wsToken,
        string updatedBy,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("保存 EA 通信设置时操作者不能为空。", nameof(updatedBy));
        }

        string normalizedUrl = ValidateUrl(url);
        string transportCandidate = (transport ?? string.Empty).Trim().ToLowerInvariant();
        if (transportCandidate != TransportNetMq && transportCandidate != TransportWebSocket)
        {
            throw new ArgumentException("通信方式不受支持，只能选择 NetMQ 或 WebSocket。", nameof(transport));
        }

        string normalizedToken = ValidateWsToken(wsToken);
        if (transportCandidate == TransportWebSocket && normalizedToken.Length == 0)
        {
            throw new ArgumentException("使用 WebSocket 通信前请先设置令牌，并把相同令牌填入 EA 的 WsToken 参数。", nameof(wsToken));
        }

        EaCommunicationSetting? setting = await database.EaCommunicationSettings
            .FirstOrDefaultAsync(cancellationToken);
        if (setting == null)
        {
            setting = new EaCommunicationSetting();
            database.EaCommunicationSettings.Add(setting);
        }

        setting.Url = normalizedUrl;
        setting.Transport = transportCandidate;
        setting.WsToken = normalizedToken;
        setting.UpdatedBy = updatedBy;
        setting.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "EA 通信设置已保存，方式={Transport}，地址={Url}，操作者={UserName}",
            transportCandidate,
            normalizedUrl,
            updatedBy);
        return new EaCommunicationOptions
        {
            Transport = transportCandidate,
            NetMqUrl = normalizedUrl,
            WsToken = normalizedToken
        };
    }

    /// <summary>清除页面保存的覆盖值，使 EA 通信地址恢复为配置文件中的 Url。</summary>
    /// <param name="updatedBy">执行清除的已认证用户名，仅用于日志记录。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>原本存在覆盖值并已清除时为 true；本来就没有覆盖值时为 false。</returns>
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
            "EA 通信地址覆盖值已清除，恢复使用配置文件地址，操作者={UserName}",
            updatedBy);
        return true;
    }

    /// <summary>校验并规范化 EA 通信地址：只接受带主机和端口的 tcp 地址，返回 tcp://主机:端口 形式。</summary>
    /// <param name="url">待校验的地址文本。</param>
    /// <returns>规范化后的通信地址。</returns>
    /// <exception cref="ArgumentException">地址为空、过长、无法解析、协议不是 tcp、缺少主机或端口，或夹带路径、查询等多余部分时抛出。</exception>
    public static string ValidateUrl(string? url)
    {
        string candidate = (url ?? string.Empty).Trim();
        if (candidate.Length == 0)
        {
            throw new ArgumentException("EA 通信地址不能为空。", nameof(url));
        }

        if (candidate.Length > 256)
        {
            throw new ArgumentException("EA 通信地址过长，最多 256 个字符。", nameof(url));
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri))
        {
            throw new ArgumentException("EA 通信地址格式不正确，应形如 tcp://localhost:5556。", nameof(url));
        }

        if (!string.Equals(uri.Scheme, "tcp", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("EA 通信地址必须使用 tcp 协议，应形如 tcp://localhost:5556。", nameof(url));
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new ArgumentException("EA 通信地址缺少主机，应形如 tcp://localhost:5556。", nameof(url));
        }

        if (uri.Port < 1 || uri.Port > 65535)
        {
            throw new ArgumentException("EA 通信地址必须带有效端口，应形如 tcp://localhost:5556。", nameof(url));
        }

        bool hasExtraParts = !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || (uri.AbsolutePath.Length > 0 && uri.AbsolutePath != "/");
        if (hasExtraParts)
        {
            throw new ArgumentException("EA 通信地址只应包含协议、主机和端口，应形如 tcp://localhost:5556。", nameof(url));
        }

        string normalizedUrl = "tcp://" + uri.Authority;
        return normalizedUrl;
    }
}

/// <summary>一次 EA 通信所需的完整选项快照：通信方式、NetMQ 地址与 WebSocket 令牌。</summary>
public sealed class EaCommunicationOptions
{
    /// <summary>获取或设置通信方式：netmq 或 websocket。</summary>
    public string Transport { get; set; } = EaCommunicationSettingsService.TransportNetMq;

    /// <summary>获取或设置 NetMQ 通信地址，形如 tcp://localhost:5556。</summary>
    public string NetMqUrl { get; set; } = "";

    /// <summary>获取或设置 WebSocket 共享令牌；未设置时为空字符串。</summary>
    public string WsToken { get; set; } = "";

    /// <summary>获取当前是否经 WebSocket 通道通信。</summary>
    public bool UseWebSocket => Transport == EaCommunicationSettingsService.TransportWebSocket;
}

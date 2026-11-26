using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.SuperEa;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>MT5 账号切换的对账结果：当前档案、终端实时账号、EA 连接状态与一致性结论。</summary>
/// <param name="Profile">当前生效的账号档案；未设置档案时为空（站点按旧方式使用第一个启用的 MCP 配置）。</param>
/// <param name="McpConfigurationName">当前档案绑定的 MCP 配置显示名称；配置已不存在时为空。</param>
/// <param name="McpAccount">经 MCP 实时查到的终端当前交易账号；未设置档案或查询失败时为空。</param>
/// <param name="EaConnected">EA WebSocket 当前是否已连接。</param>
/// <param name="EaEndpoint">当前生效的 EA 连接地址（主机:端口）。</param>
/// <param name="Consistent">终端实际账号与当前档案是否一致；不一致时 EA 下单会被拦截。</param>
/// <param name="Message">对账结论的中文说明，拦截时即拦截原因。</param>
public sealed record Mt5AccountStatus(
    Mt5AccountProfile? Profile,
    string? McpConfigurationName,
    TradeAccountDto? McpAccount,
    bool EaConnected,
    string EaEndpoint,
    bool Consistent,
    string Message);

/// <summary>管理 MT5 账号档案与终端账号切换：档案只保存登录号、服务器与到达终端的 MCP 配置，密码不落库——切换时由操作者在页面临时输入，经 MCP 的 login 工具把同一个终端登入目标账号，只用于当次调用、不写日志；切换后轮询终端实际账号确认生效，再等 EA 随账号变更自动重新初始化并重连，把已保存的 SuperEa 策略配置重新推给它；终端实际账号与当前档案不一致时（切换未生效、或终端被手动换号），下单闸门拦截一切 EA 下单，防止把单下到错误账号。</summary>
/// <param name="database">网站共用的数据库。</param>
/// <param name="protection">数据保护器，用于解开 MCP 配置里保存的密钥。</param>
/// <param name="eaSettings">EA 通信设置服务，对账状态里展示当前 EA 连接地址时用。</param>
/// <param name="mcp">MCP 客户端，切换时用它发现并调用 login 工具，对账时用它查询终端账号。</param>
/// <param name="eaClient">EA WebSocket 客户端，切换后等待它随 EA 重新初始化而重连。</param>
/// <param name="superEaConfigs">SuperEa 配置服务，切换生效后把已保存的策略配置重新推给 EA。</param>
/// <param name="logger">记录档案保存、切换与对账失败的日志（不记录密码）。</param>
/// <param name="switchVerifyTimeout">切换后等待终端确认登入的时限；为空时用默认 30 秒（仅测试需要改小）。</param>
/// <param name="eaReconnectTimeout">切换生效后等待 EA 重新连入的时限；为空时用默认 25 秒（仅测试需要改小）。</param>
public sealed class Mt5AccountService(
    OpenOrdersDbContext database,
    IDataProtectionProvider protection,
    EaCommunicationSettingsService eaSettings,
    McpClientService mcp,
    EaWebSocketClientService eaClient,
    SuperEaConfigService superEaConfigs,
    ILogger<Mt5AccountService> logger,
    TimeSpan? switchVerifyTimeout = null,
    TimeSpan? eaReconnectTimeout = null)
{
    /// <summary>查询终端当前交易账号的工具名，与 MT5 MCP 服务端约定一致。</summary>
    private const string AccountToolName = "get_trading_account_info";

    /// <summary>单次查询终端账号的超时秒数：设置页与下单闸门都不能被一个慢 MCP 长时间挂住。</summary>
    private const int AccountQueryTimeoutSeconds = 10;

    /// <summary>切换后等待终端登入新账号的确认时限：轮询账号信息直到登录号与服务器都对上。</summary>
    private readonly TimeSpan _switchVerifyTimeout = switchVerifyTimeout ?? TimeSpan.FromSeconds(30);

    /// <summary>切换生效后等待 EA 重新连入的时限：EA 随账号变更重新初始化需要几秒，网站连接本身每 5 秒自动重连一次。</summary>
    private readonly TimeSpan _eaReconnectTimeout = eaReconnectTimeout ?? TimeSpan.FromSeconds(25);

    /// <summary>下单闸门的对账结论缓存秒数：避免每笔下单都实时查一次 MCP；终端被手动换号后最迟在这段时间后被闸门发现。</summary>
    private const int GuardCacheSeconds = 30;

    /// <summary>下单闸门对账结论缓存的同步锁。</summary>
    private static readonly object GuardCacheLock = new();

    /// <summary>下单闸门的对账结论缓存（拦截原因；为空表示放行）与到期时间。</summary>
    private static (DateTime ExpiresUtc, string? BlockReason) GuardCache = (DateTime.MinValue, null);

    /// <summary>列出全部账号档案，按编号升序。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>全部账号档案。</returns>
    public async Task<IReadOnlyList<Mt5AccountProfile>> ListProfilesAsync(CancellationToken cancellationToken)
    {
        List<Mt5AccountProfile> profiles = await database.Mt5AccountProfiles
            .AsNoTracking()
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        return profiles;
    }

    /// <summary>读取当前生效的账号档案；从未切换过时返回空。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>当前生效的账号档案；没有时为 null。</returns>
    public async Task<Mt5AccountProfile?> GetActiveProfileAsync(CancellationToken cancellationToken)
    {
        Mt5AccountProfile? profile = await database.Mt5AccountProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.IsActive, cancellationToken);
        return profile;
    }

    /// <summary>列出全部 MCP 配置，供档案编辑表单选择绑定（含已停用的，页面上会标注）。</summary>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>全部 MCP 配置，按所属用户与编号排序。</returns>
    public async Task<IReadOnlyList<AiConfiguration>> ListMcpConfigurationsAsync(CancellationToken cancellationToken)
    {
        List<AiConfiguration> configurations = await database.AiConfigurations
            .AsNoTracking()
            .Where(item => item.Kind == "mcp")
            .OrderBy(item => item.UserName)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        return configurations;
    }

    /// <summary>新建或更新一个账号档案：校验名称、绑定的 MCP 配置、登录号（纯数字）与服务器名；档案不保存密码。</summary>
    /// <param name="profileId">要编辑的档案编号；为空表示新建。</param>
    /// <param name="name">档案显示名称，必填，最多 100 个字符。</param>
    /// <param name="mcpConfigurationId">绑定的 MCP 配置编号，必须是已存在的 MCP 类型配置。</param>
    /// <param name="login">MT5 登录号，必填，只能是数字。</param>
    /// <param name="server">MT5 服务器名，必填，例如 TTPMarkets-Server。</param>
    /// <param name="updatedBy">执行保存的已认证用户名。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>保存后的账号档案。</returns>
    /// <exception cref="ArgumentException">任一字段不合法或绑定的 MCP 配置不存在时抛出。</exception>
    public async Task<Mt5AccountProfile> SaveProfileAsync(
        int? profileId,
        string? name,
        int mcpConfigurationId,
        string? login,
        string? server,
        string updatedBy,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("保存账号档案时操作者不能为空。", nameof(updatedBy));
        }

        string normalizedName = (name ?? string.Empty).Trim();
        if (normalizedName.Length == 0)
        {
            throw new ArgumentException("请填写档案名称，例如「TTP 演示挑战号」。", nameof(name));
        }

        if (normalizedName.Length > 100)
        {
            throw new ArgumentException("档案名称过长，最多 100 个字符。", nameof(name));
        }

        AiConfiguration? configuration = await database.AiConfigurations
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == mcpConfigurationId && item.Kind == "mcp", cancellationToken);
        if (configuration == null)
        {
            throw new ArgumentException("所选 MCP 配置不存在或不是 MCP 类型配置。", nameof(mcpConfigurationId));
        }

        string normalizedLogin = (login ?? string.Empty).Trim();
        if (normalizedLogin.Length == 0
            || normalizedLogin.Length > 64
            || normalizedLogin.Any(character => !char.IsAsciiDigit(character)))
        {
            throw new ArgumentException("登录号只能填写数字，最多 64 位。", nameof(login));
        }

        string normalizedServer = (server ?? string.Empty).Trim();
        if (normalizedServer.Length == 0)
        {
            throw new ArgumentException("请填写 MT5 服务器名，例如 TTPMarkets-Server（在 MT5 登录窗口里能看到）。", nameof(server));
        }

        if (normalizedServer.Length > 128)
        {
            throw new ArgumentException("服务器名过长，最多 128 个字符。", nameof(server));
        }

        Mt5AccountProfile? profile = null;
        if (profileId != null)
        {
            profile = await database.Mt5AccountProfiles
                .SingleOrDefaultAsync(item => item.Id == profileId.Value, cancellationToken);
            if (profile == null)
            {
                throw new ArgumentException("要编辑的账号档案不存在。", nameof(profileId));
            }
        }

        profile ??= new Mt5AccountProfile();
        if (profile.Id == 0)
        {
            database.Mt5AccountProfiles.Add(profile);
        }

        profile.Name = normalizedName;
        profile.McpConfigurationId = mcpConfigurationId;
        profile.Login = normalizedLogin;
        profile.Server = normalizedServer;
        profile.UpdatedBy = updatedBy;
        profile.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        InvalidateGuardCache();
        logger.LogInformation(
            "MT5 账号档案已保存，档案={ProfileName}（编号 {ProfileId}），账号={Login}@{Server}，操作者={UserName}",
            profile.Name,
            profile.Id,
            profile.Login,
            profile.Server,
            updatedBy);
        return profile;
    }

    /// <summary>删除一个账号档案：当前生效的档案不能删除，必须先切换到其他档案。</summary>
    /// <param name="profileId">要删除的档案编号。</param>
    /// <param name="updatedBy">执行删除的已认证用户名，仅用于日志记录。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>异步任务。</returns>
    /// <exception cref="ArgumentException">档案不存在或正是当前生效档案时抛出。</exception>
    public async Task DeleteProfileAsync(int profileId, string updatedBy, CancellationToken cancellationToken)
    {
        Mt5AccountProfile? profile = await database.Mt5AccountProfiles
            .SingleOrDefaultAsync(item => item.Id == profileId, cancellationToken);
        if (profile == null)
        {
            throw new ArgumentException("要删除的账号档案不存在。", nameof(profileId));
        }

        if (profile.IsActive)
        {
            throw new ArgumentException("当前生效的账号档案不能删除，请先切换到其他档案。", nameof(profileId));
        }

        database.Mt5AccountProfiles.Remove(profile);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "MT5 账号档案已删除，档案={ProfileName}（编号 {ProfileId}），操作者={UserName}",
            profile.Name,
            profile.Id,
            updatedBy);
    }

    /// <summary>把终端切换到目标档案的账号：经档案绑定的 MCP 配置发现 login 工具并以档案的登录号、服务器加操作者临时输入的密码调用它（密码只用于这次调用，不落库、不写日志）；登录调用成功后把档案设为唯一当前档案、清掉指向旧账号的缓存，轮询终端实际账号确认生效，再等 EA 重连并把已保存的 SuperEa 策略配置重新推给它。</summary>
    /// <param name="profileId">要切换到的档案编号。</param>
    /// <param name="password">目标账号的 MT5 密码，操作者在切换时临时输入；只用于当次登录调用。</param>
    /// <param name="updatedBy">执行切换的已认证用户名。</param>
    /// <param name="cancellationToken">本次切换取消标记。</param>
    /// <returns>切换后的对账结论；登录确认或 EA 加载有问题时结论里会写明，EA 下单保持拦截直到对账通过。</returns>
    /// <exception cref="ArgumentException">档案不存在、绑定的 MCP 配置不存在或已被停用、或未输入密码时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 没有 login 工具或登录调用失败时抛出；此时当前档案不变，终端账号通常也未切换。</exception>
    public async Task<Mt5AccountStatus> SwitchAsync(
        int profileId,
        string? password,
        string updatedBy,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updatedBy))
        {
            throw new ArgumentException("切换账号时操作者不能为空。", nameof(updatedBy));
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException("请输入该账号的 MT5 密码（只用于这次切换，不会保存）。", nameof(password));
        }

        Mt5AccountProfile? profile = await database.Mt5AccountProfiles
            .SingleOrDefaultAsync(item => item.Id == profileId, cancellationToken);
        if (profile == null)
        {
            throw new ArgumentException("要切换的账号档案不存在。", nameof(profileId));
        }

        AiConfiguration? configuration = await database.AiConfigurations
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == profile.McpConfigurationId && item.Kind == "mcp", cancellationToken);
        if (configuration == null)
        {
            throw new ArgumentException("该档案绑定的 MCP 配置已不存在，请先编辑档案重新绑定。", nameof(profileId));
        }

        if (!configuration.Enabled)
        {
            throw new ArgumentException("该档案绑定的 MCP 配置已被停用，请先在「MCP 管理」中启用它再切换。", nameof(profileId));
        }

        string token = ReadSecret(protection, configuration);
        (string loginToolName, JsonElement loginArguments) = await BuildLoginCallAsync(
            configuration,
            token,
            profile,
            password,
            cancellationToken);
        await CallLoginToolAsync(configuration, token, loginToolName, loginArguments, cancellationToken);

        List<Mt5AccountProfile> profiles = await database.Mt5AccountProfiles.ToListAsync(cancellationToken);
        foreach (Mt5AccountProfile item in profiles)
        {
            item.IsActive = item.Id == profileId;
        }

        profile.UpdatedBy = updatedBy;
        profile.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
        Mt5TradeManagementService.ClearDiscoveryCache(configuration.UserName);
        Mt5SymbolCatalogService.ClearDiscoveryCache(configuration.UserName);
        MarketFactors.ClearCache();
        GoldDashboard.ClearCache();
        InvalidateGuardCache();
        logger.LogInformation(
            "MT5 终端账号切换已发起，档案={ProfileName}（编号 {ProfileId}），目标账号={Login}@{Server}，操作者={UserName}",
            profile.Name,
            profile.Id,
            profile.Login,
            profile.Server,
            updatedBy);

        var notes = new List<string>();
        bool verified = await WaitForAccountAsync(configuration, profile, cancellationToken);
        if (verified)
        {
            notes.Add($"终端已确认登入 {profile.Login}@{profile.Server}。");
            string eaNote = await ReloadEaAsync(configuration.UserName, cancellationToken);
            notes.Add(eaNote);
        }
        else
        {
            notes.Add("终端在时限内没有确认登入新账号（密码可能不正确，或终端繁忙）；EA 下单会保持拦截，请核对后重试切换。");
        }

        Mt5AccountStatus status = await GetStatusAsync(cancellationToken);
        string message = status.Message + string.Join("", notes.Select(note => " " + note));
        return status with { Message = message };
    }

    /// <summary>对账：读取当前档案，经其 MCP 配置实时查询终端账号，核对登录号与服务器是否与档案一致。未设置档案时返回旧方式说明且视为一致（不拦截）。</summary>
    /// <param name="cancellationToken">本次对账取消标记。</param>
    /// <returns>对账结论。</returns>
    public async Task<Mt5AccountStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        (string liveHost, int livePort) = await eaSettings.GetWsEndpointAsync(cancellationToken);
        string liveEndpoint = EaCommunicationSettingsService.FormatAddress(liveHost, livePort);
        Mt5AccountProfile? profile = await GetActiveProfileAsync(cancellationToken);
        if (profile == null)
        {
            lock (GuardCacheLock)
            {
                GuardCache = (DateTime.UtcNow.AddSeconds(GuardCacheSeconds), null);
            }

            return new Mt5AccountStatus(
                null,
                null,
                null,
                eaClient.IsConnected,
                liveEndpoint,
                true,
                "尚未设置当前账号档案：行情与订单管理按旧方式使用第一个启用的 MCP 配置，EA 下单不做账号对账。");
        }

        var problems = new List<string>();
        AiConfiguration? configuration = await database.AiConfigurations
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == profile.McpConfigurationId && item.Kind == "mcp", cancellationToken);
        TradeAccountDto? account = null;
        if (configuration == null)
        {
            problems.Add("当前档案绑定的 MCP 配置已不存在");
        }
        else if (!configuration.Enabled)
        {
            problems.Add("当前档案绑定的 MCP 配置已被停用");
        }
        else
        {
            (TradeAccountDto? queried, string? error) = await QueryAccountAsync(configuration, cancellationToken);
            account = queried;
            if (error != null)
            {
                problems.Add(error);
            }
            else if (account == null || string.IsNullOrWhiteSpace(account.Login))
            {
                problems.Add("MCP 未返回交易账号，请确认终端已打开并登录了交易账户");
            }
            else
            {
                if (!string.Equals(profile.Login, account.Login.Trim(), StringComparison.Ordinal))
                {
                    problems.Add($"终端当前登录号 {account.Login.Trim()} 与当前档案「{profile.Name}」的账号 {profile.Login} 不一致（终端可能被手动切换，或上次切换未生效）");
                }

                if (account.Server.Length > 0
                    && !string.Equals(profile.Server, account.Server.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    problems.Add($"终端当前服务器 {account.Server.Trim()} 与档案服务器 {profile.Server} 不一致");
                }
            }
        }

        bool consistent = problems.Count == 0;
        string message = consistent
            ? $"终端账号与当前档案一致：{account!.Login.Trim()}（{account.Server}），EA 端点 {liveEndpoint}。"
            : string.Join("；", problems) + "。";
        var status = new Mt5AccountStatus(
            profile,
            configuration?.Name,
            account,
            eaClient.IsConnected,
            liveEndpoint,
            consistent,
            message);
        lock (GuardCacheLock)
        {
            GuardCache = (
                DateTime.UtcNow.AddSeconds(GuardCacheSeconds),
                consistent ? null : ComposeBlockReason(status));
        }

        return status;
    }

    /// <summary>把对账未通过的结论组装成下单闸门的拦截原因。</summary>
    /// <param name="status">对账未通过的结论。</param>
    /// <returns>拦截原因文本。</returns>
    private static string ComposeBlockReason(Mt5AccountStatus status)
    {
        return "已拦截 EA 下单：终端实际账号与当前档案对账未通过——" + status.Message + "请先到「MT5 账号」页重新切换或处理后再下单。";
    }

    /// <summary>下单闸门：有当前档案且对账不一致时返回拦截原因，否则返回空（放行）；未设置档案时永远放行。对账结论缓存 30 秒，避免每笔下单都实时查一次 MCP。</summary>
    /// <param name="cancellationToken">本次检查取消标记。</param>
    /// <returns>拦截原因；放行时为 null。</returns>
    public async Task<string?> CheckEaTradingBlockAsync(CancellationToken cancellationToken)
    {
        lock (GuardCacheLock)
        {
            if (GuardCache.ExpiresUtc > DateTime.UtcNow)
            {
                return GuardCache.BlockReason;
            }
        }

        Mt5AccountStatus status = await GetStatusAsync(cancellationToken);
        if (status.Profile == null || status.Consistent)
        {
            return null;
        }

        string blockReason = ComposeBlockReason(status);
        logger.LogError(
            "EA 下单被账号对账拦截，档案={ProfileName}，原因={Reason}",
            status.Profile.Name,
            status.Message);
        return blockReason;
    }

    /// <summary>经指定 MCP 配置实时查询终端当前交易账号，供对账、切换确认与账号页展示使用；查询失败返回错误说明而不是抛异常。</summary>
    /// <param name="configuration">要查询的 MCP 配置。</param>
    /// <param name="cancellationToken">本次查询取消标记。</param>
    /// <returns>账号摘要与错误说明：成功时错误为空，失败时账号为空。</returns>
    public async Task<(TradeAccountDto? Account, string? Error)> QueryAccountAsync(
        AiConfiguration configuration,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(AccountQueryTimeoutSeconds));
        try
        {
            JsonElement arguments = JsonSerializer.SerializeToElement(new { });
            JsonNode result = await mcp.CallToolAsync(
                configuration,
                ReadSecret(protection, configuration),
                AccountToolName,
                arguments,
                timeout.Token);
            TradeAccountDto? account = Mt5TradeManagementService.ParseAccount(
                Mt5TradeManagementService.ExtractPayload(result));
            return (account, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                "查询 MT5 账号信息超时，配置编号={ConfigurationId}",
                configuration.Id);
            return (null, "MCP 查询超时，无法确认终端当前账号");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "查询 MT5 账号信息失败，配置编号={ConfigurationId}",
                configuration.Id);
            return (null, "MCP 查询失败，无法确认终端当前账号：" + exception.Message);
        }
    }

    /// <summary>解析当前档案钉住的 MCP 配置：存在当前档案、且其绑定配置属于该用户、类型为 MCP 并已启用时返回该配置与明文令牌；任何一环缺失时返回空，调用方回退到各自的旧解析方式。</summary>
    /// <param name="database">网站共用的数据库。</param>
    /// <param name="protection">数据保护器，用于解开配置里保存的密钥。</param>
    /// <param name="owner">已经认证的用户名，配置必须属于该用户。</param>
    /// <param name="cancellationToken">本次解析取消标记。</param>
    /// <returns>钉住的 MCP 配置与令牌；没有可用的当前档案时为 null。</returns>
    public static async Task<(AiConfiguration Configuration, string Token)?> ResolvePinnedMcpAsync(
        OpenOrdersDbContext database,
        IDataProtectionProvider protection,
        string owner,
        CancellationToken cancellationToken)
    {
        Mt5AccountProfile? profile = await database.Mt5AccountProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.IsActive, cancellationToken);
        if (profile == null)
        {
            return null;
        }

        AiConfiguration? configuration = await database.AiConfigurations
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.Id == profile.McpConfigurationId
                    && item.UserName == owner
                    && item.Kind == "mcp"
                    && item.Enabled,
                cancellationToken);
        if (configuration == null)
        {
            return null;
        }

        return (configuration, ReadSecret(protection, configuration));
    }

    /// <summary>解开 MCP 配置里保存的密钥：兼容数据保护密文与历史明文，不把明文写入日志。</summary>
    /// <param name="protection">数据保护器。</param>
    /// <param name="configuration">要读取密钥的 MCP 配置。</param>
    /// <returns>可用于本次请求的明文令牌。</returns>
    public static string ReadSecret(IDataProtectionProvider protection, AiConfiguration configuration)
    {
        string secret = configuration.Secret;
        if (secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            return protection.CreateProtector("OpenOrders.AiSecrets.v1").Unprotect(secret);
        }

        return secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? secret[7..].Trim() : secret.Trim();
    }

    /// <summary>发现 MCP 的 login 工具并按其参数声明组装登录调用：参数名在不同版本间有 login/account 两种叫法、登录号有整数与字符串两种类型，都以工具自带的参数声明为准；声明缺失时按 login 整数口径兜底。</summary>
    /// <param name="configuration">到达终端的 MCP 配置。</param>
    /// <param name="token">配置的明文令牌。</param>
    /// <param name="profile">目标账号档案，提供登录号与服务器。</param>
    /// <param name="password">目标账号密码，只进入这次调用的参数，不落库、不写日志。</param>
    /// <param name="cancellationToken">本次发现取消标记。</param>
    /// <returns>登录工具名与组装好的调用参数。</returns>
    /// <exception cref="InvalidOperationException">工具发现失败或该 MCP 没有 login 工具时抛出。</exception>
    private async Task<(string ToolName, JsonElement Arguments)> BuildLoginCallAsync(
        AiConfiguration configuration,
        string token,
        Mt5AccountProfile profile,
        string password,
        CancellationToken cancellationToken)
    {
        McpDiscoveryResult discovered;
        try
        {
            discovered = await mcp.DiscoverAsync(configuration, token, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "切换账号前读取 MCP 工具列表失败，配置编号={ConfigurationId}",
                configuration.Id);
            throw new InvalidOperationException("读取 MCP 工具列表失败，无法切换账号：" + exception.Message);
        }

        JsonNode? loginTool = discovered.Tools.FirstOrDefault(
            tool => string.Equals(tool["name"]?.GetValue<string>(), "login", StringComparison.OrdinalIgnoreCase));
        loginTool ??= discovered.Tools.FirstOrDefault(
            tool => (tool["name"]?.GetValue<string>() ?? string.Empty).Contains("login", StringComparison.OrdinalIgnoreCase));
        if (loginTool == null)
        {
            throw new InvalidOperationException("该 MCP 服务没有提供 login 工具，网站无法替终端切换账号；请升级 47 服务器上的 MT5 MCP 服务，或在终端里手动切换账号。");
        }

        string toolName = loginTool["name"]!.GetValue<string>();
        var arguments = new JsonObject();
        JsonNode? properties = loginTool["inputSchema"]?["properties"];
        if (properties is JsonObject schemaProperties && schemaProperties.Count > 0)
        {
            foreach ((string propertyName, JsonNode? propertySchema) in schemaProperties)
            {
                string lowered = propertyName.ToLowerInvariant();
                if (lowered == "password")
                {
                    arguments[propertyName] = password;
                }
                else if (lowered == "server")
                {
                    arguments[propertyName] = profile.Server;
                }
                else if (lowered is "login" or "account" or "username")
                {
                    string declaredType = propertySchema?["type"]?.GetValue<string>() ?? "integer";
                    if (declaredType is "integer" or "number" && long.TryParse(profile.Login, out long loginNumber))
                    {
                        arguments[propertyName] = loginNumber;
                    }
                    else
                    {
                        arguments[propertyName] = profile.Login;
                    }
                }
            }
        }

        if (arguments.Count == 0)
        {
            arguments["login"] = long.TryParse(profile.Login, out long fallbackLogin)
                ? fallbackLogin
                : profile.Login;
            arguments["password"] = password;
            arguments["server"] = profile.Server;
        }

        JsonElement argumentsElement = JsonSerializer.SerializeToElement(arguments);
        return (toolName, argumentsElement);
    }

    /// <summary>调用 login 工具并识别工具级失败：传输异常、结果标记 isError 或载荷 success=false 都视为登录失败（密码错误时 MT5 的 login 返回失败，工具通常以这几种形式上报）。</summary>
    /// <param name="configuration">到达终端的 MCP 配置。</param>
    /// <param name="token">配置的明文令牌。</param>
    /// <param name="toolName">登录工具名。</param>
    /// <param name="arguments">组装好的登录参数（含密码，不写日志）。</param>
    /// <param name="cancellationToken">本次调用取消标记。</param>
    /// <returns>异步任务。</returns>
    /// <exception cref="InvalidOperationException">登录调用失败时抛出，说明里带工具返回的原因摘要。</exception>
    private async Task CallLoginToolAsync(
        AiConfiguration configuration,
        string token,
        string toolName,
        JsonElement arguments,
        CancellationToken cancellationToken)
    {
        JsonNode result;
        try
        {
            result = await mcp.CallToolAsync(configuration, token, toolName, arguments, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "调用 MCP login 工具失败，配置编号={ConfigurationId}，工具={ToolName}",
                configuration.Id,
                toolName);
            throw new InvalidOperationException("调用 MCP 登录工具失败，账号未切换：" + exception.Message);
        }

        bool isError = result["isError"]?.GetValue<bool>() ?? false;
        JsonNode payload = Mt5TradeManagementService.ExtractPayload(result);
        bool successFalse = payload is JsonObject payloadObject
            && payloadObject["success"] is JsonValue successValue
            && successValue.TryGetValue<bool>(out bool success)
            && !success;
        if (isError || successFalse)
        {
            string detail = Limit(payload.ToJsonString(), 300);
            logger.LogError(
                "MCP login 工具返回失败，配置编号={ConfigurationId}，工具={ToolName}，返回={Detail}",
                configuration.Id,
                toolName,
                detail);
            throw new InvalidOperationException("MT5 登录失败（密码可能不正确，或服务器名不对）：工具返回 " + detail);
        }
    }

    /// <summary>轮询终端账号直到与目标档案的登录号、服务器都对上，或超过确认时限。</summary>
    /// <param name="configuration">到达终端的 MCP 配置。</param>
    /// <param name="profile">目标账号档案。</param>
    /// <param name="cancellationToken">本次等待取消标记。</param>
    /// <returns>终端确认登入目标账号时为 true；超时仍未对上时为 false。</returns>
    private async Task<bool> WaitForAccountAsync(
        AiConfiguration configuration,
        Mt5AccountProfile profile,
        CancellationToken cancellationToken)
    {
        DateTime deadline = DateTime.UtcNow.Add(_switchVerifyTimeout);
        while (true)
        {
            (TradeAccountDto? account, _) = await QueryAccountAsync(configuration, cancellationToken);
            if (account != null
                && string.Equals(profile.Login, account.Login.Trim(), StringComparison.Ordinal)
                && (account.Server.Length == 0
                    || string.Equals(profile.Server, account.Server.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
    }

    /// <summary>加载 EA：等 EA 随账号变更重新初始化后重新连入网站，再把该用户已保存的全部 SuperEa 策略配置逐个推给它；EA 没连入或没有已保存配置时返回相应说明，不视为切换失败（下单闸门另行把关）。</summary>
    /// <param name="owner">配置所属的已认证用户名（档案绑定配置的所属用户）。</param>
    /// <param name="cancellationToken">本次加载取消标记。</param>
    /// <returns>EA 加载结果的中文说明。</returns>
    private async Task<string> ReloadEaAsync(string owner, CancellationToken cancellationToken)
    {
        DateTime deadline = DateTime.UtcNow.Add(_eaReconnectTimeout);
        while (!eaClient.IsConnected && DateTime.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        if (!eaClient.IsConnected)
        {
            return "EA 尚未重新连入（可能还没挂在图表上，或正在重启）：请到终端确认 SuperEa 已挂载并运行，它连入后到「SuperEa 配置」页点一次发送即可。";
        }

        List<string> symbols = await database.SuperEaStrategyConfigs
            .AsNoTracking()
            .Where(item => item.UserName == owner)
            .Select(item => item.Symbol)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (symbols.Count == 0)
        {
            return "EA 已重新连入；没有已保存的 SuperEa 策略配置可推送。";
        }

        var pushed = new List<string>();
        var failed = new List<string>();
        foreach (string symbol in symbols)
        {
            SuperEaPushResultDto result = await superEaConfigs.PushAsync(owner, symbol, cancellationToken);
            if (result.Success)
            {
                pushed.Add(symbol);
            }
            else
            {
                failed.Add(symbol + "（" + result.Message + "）");
            }
        }

        if (failed.Count == 0)
        {
            return $"EA 已重新连入，并已把 {pushed.Count} 个品种的 SuperEa 策略配置重新推给它（{string.Join("、", pushed)}）。";
        }

        return $"EA 已重新连入；配置推送部分失败：{string.Join("；", failed)}。可到「SuperEa 配置」页手动重发。";
    }

    /// <summary>把文本截断到指定长度，供错误说明与日志摘要使用。</summary>
    /// <param name="text">原始文本。</param>
    /// <param name="maxLength">最大长度。</param>
    /// <returns>截断后的文本。</returns>
    private static string Limit(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..maxLength] + "…";
    }

    /// <summary>作废下单闸门的对账结论缓存：档案保存、删除或切换后调用，使闸门立即按新状态重新对账。</summary>
    private static void InvalidateGuardCache()
    {
        lock (GuardCacheLock)
        {
            GuardCache = (DateTime.MinValue, null);
        }
    }
}

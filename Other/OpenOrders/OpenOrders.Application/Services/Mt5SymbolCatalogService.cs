using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>通过站点已保存的 MT5 MCP 配置读取终端的全部交易品种，并按 MT5 的 sector 分类（类型）分组。</summary>
/// <param name="database">用户配置共用的数据库。</param>
/// <param name="mcp">发现和调用当前用户已启用 MCP 工具的客户端。</param>
/// <param name="protection">读取已有配置凭证的数据保护服务。</param>
/// <param name="logger">记录调用上下文、异常链和完整堆栈的日志。</param>
public sealed class Mt5SymbolCatalogService(
    OpenOrdersDbContext database,
    McpClientService mcp,
    IDataProtectionProvider protection,
    ILogger<Mt5SymbolCatalogService> logger)
{
    /// <summary>MT5 MCP 提供的市场报价品种工具名称；用它识别哪个 MCP 配置是 MT5 配置，也用它读取品种目录。</summary>
    private const string MarketWatchToolName = "get_marketwatch_symbols";

    /// <summary>MT5 MCP 提供的图表历史工具名称，用于读取指定品种与周期的 K 线。</summary>
    private const string ChartHistoryToolName = "get_chart_history";

    /// <summary>本站图表支持的周期与每个周期的分钟数；键为 MT5 周期代码。</summary>
    private static readonly IReadOnlyDictionary<string, int> ChartTimeframeMinutes = new Dictionary<string, int>
    {
        ["M1"] = 1,
        ["M5"] = 5,
        ["M15"] = 15,
        ["M30"] = 30,
        ["H1"] = 60,
        ["H4"] = 240,
        ["D1"] = 1440
    };

    /// <summary>MT5 服务器时间相对 UTC 的固定偏移秒数（UTC+3），与本站既有 K 线口径一致。</summary>
    private const long ServerUtcOffsetSeconds = 3 * 60 * 60;

    /// <summary>sector 缺失或为空时归入的类型名称，与 MT5 自身的未定义分类保持一致。</summary>
    private const string UndefinedCategory = "Undefined";

    /// <summary>单次目录读取允许的品种数量上限，覆盖当前终端的全部品种。</summary>
    private const int CatalogLimit = 2000;

    /// <summary>工具发现结果的缓存秒数；只缓存配置编号。</summary>
    private const int DiscoveryCacheSeconds = 60;

    /// <summary>品种目录的缓存秒数；目录变化不频繁，短时缓存可让类型与品种两次加载都快速返回。</summary>
    private const int CatalogCacheSeconds = 60;

    /// <summary>按用户缓存已发现的 MT5 MCP 配置编号，避免每次加载都重新做工具发现。</summary>
    private static readonly ConcurrentDictionary<string, (int ConfigurationId, DateTime ExpiresUtc)> DiscoveryCache = new();

    /// <summary>按用户缓存已解析的品种目录，避免类型与品种分步加载时重复调用 MT5。</summary>
    private static readonly ConcurrentDictionary<string, (SymbolCatalogDto Catalog, DateTime ExpiresUtc)> CatalogCache = new();

    /// <summary>读取全部类型名称，并可同时定位某个品种所属的类型，供页面初始化时恢复之前的选择。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="symbol">可选的待定位品种；为空时不做定位。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>类型名称列表与目标品种所属类型（未找到时为空）。</returns>
    /// <exception cref="ArgumentException">当前用户没有可用的 MT5 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败或未返回任何品种时抛出。</exception>
    public async Task<SymbolCategoriesDto> GetCategoriesAsync(string owner, string? symbol, CancellationToken cancellationToken)
    {
        SymbolCatalogDto catalog = await GetCatalogAsync(owner, cancellationToken);
        var names = new List<string>();
        foreach (SymbolCategoryDto category in catalog.Categories)
        {
            names.Add(category.Category);
        }

        string? symbolCategory = null;
        string target = symbol?.Trim() ?? "";
        if (target.Length > 0)
        {
            foreach (SymbolCategoryDto category in catalog.Categories)
            {
                bool contains = category.Symbols.Any(item => string.Equals(item, target, StringComparison.OrdinalIgnoreCase));
                if (contains)
                {
                    symbolCategory = category.Category;
                    break;
                }
            }
        }

        return new SymbolCategoriesDto
        {
            Categories = names,
            SymbolCategory = symbolCategory
        };
    }

    /// <summary>读取指定类型下的全部品种，类型名不区分大小写；类型不存在时返回空列表。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="category">类型名称（MT5 的 sector 值）。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>该类型下的品种名称列表，已按名称排序。</returns>
    /// <exception cref="ArgumentException">当前用户没有可用的 MT5 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败或未返回任何品种时抛出。</exception>
    public async Task<IReadOnlyList<string>> GetSymbolsAsync(string owner, string? category, CancellationToken cancellationToken)
    {
        SymbolCatalogDto catalog = await GetCatalogAsync(owner, cancellationToken);
        string target = category?.Trim() ?? "";
        foreach (SymbolCategoryDto item in catalog.Categories)
        {
            if (string.Equals(item.Category, target, StringComparison.OrdinalIgnoreCase))
            {
                return item.Symbols;
            }
        }

        return [];
    }

    /// <summary>读取指定品种的当前买价与卖价，供下单前校验止损与止盈方向使用；每次调用都实时查询，不走目录缓存。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="symbol">交易品种名称，不区分大小写。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>品种当前报价；品种不存在或买卖价无效时返回空。</returns>
    /// <exception cref="ArgumentException">当前用户没有可用的 MT5 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败时抛出。</exception>
    public async Task<SymbolQuoteDto?> GetQuoteAsync(string owner, string symbol, CancellationToken cancellationToken)
    {
        string target = symbol?.Trim() ?? "";
        if (target.Length == 0)
        {
            return null;
        }

        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        JsonNode result = await CallToolAsync(
            configuration,
            token,
            owner,
            MarketWatchToolName,
            new { symbol = target, include_hidden = true },
            cancellationToken);
        return ParseQuote(Mt5TradeManagementService.ExtractPayload(result), target);
    }

    /// <summary>把市场报价工具的业务载荷解析成单个品种的买价与卖价。</summary>
    /// <param name="payload">品种工具的业务载荷，顶层包含 symbols 数组，每项含 symbol、bid 与 ask 字段。</param>
    /// <param name="symbol">目标品种名称，不区分大小写。</param>
    /// <returns>目标品种报价；未找到该品种或买卖价无效时返回空。</returns>
    public static SymbolQuoteDto? ParseQuote(JsonNode payload, string symbol)
    {
        if (payload["symbols"] is not JsonArray array)
        {
            return null;
        }

        foreach (JsonNode? item in array)
        {
            if (item is not JsonObject entry)
            {
                continue;
            }

            string? name = GetText(entry, "symbol");
            if (name == null || !string.Equals(name.Trim(), symbol, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            double bid = GetNumber(entry, "bid");
            double ask = GetNumber(entry, "ask");
            if (bid <= 0 || ask <= 0)
            {
                return null;
            }

            return new SymbolQuoteDto
            {
                Symbol = name.Trim(),
                Bid = bid,
                Ask = ask
            };
        }

        return null;
    }

    /// <summary>读取指定品种与周期最近若干根 K 线，供开仓页图表使用；每次调用都实时经 MCP 查询，不走目录缓存。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="symbol">交易品种名称，不区分大小写。</param>
    /// <param name="timeframe">周期代码，仅支持 M1、M5、M15、M30、H1、H4、D1，不区分大小写。</param>
    /// <param name="count">期望返回的最近 K 线根数，内部限制在 10 到 1000 之间。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <param name="beforeUnixSeconds">可选的历史锚点（UTC 的 Unix 秒）：给出时返回该时间点之前最近的一批 K 线，供图表向左翻页补载更早历史；为空时返回最新的一批。</param>
    /// <returns>按时间升序排列的 K 线列表，时间已换算为 UTC 的 Unix 秒；无历史数据时为空列表。</returns>
    /// <exception cref="ArgumentException">品种为空、周期不受支持、历史锚点无效或当前用户没有可用的 MT5 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败时抛出。</exception>
    public async Task<IReadOnlyList<ChartBarDto>> GetBarsAsync(
        string owner,
        string symbol,
        string timeframe,
        int count,
        CancellationToken cancellationToken,
        long? beforeUnixSeconds = null)
    {
        string target = symbol?.Trim() ?? "";
        if (target.Length == 0)
        {
            throw new ArgumentException("请选择交易品种。");
        }

        string normalizedTimeframe = timeframe?.Trim().ToUpperInvariant() ?? "";
        if (!ChartTimeframeMinutes.TryGetValue(normalizedTimeframe, out int minutesPerBar))
        {
            throw new ArgumentException("图表周期不受支持，仅支持 M1、M5、M15、M30、H1、H4、D1。");
        }

        int barCount = Math.Clamp(count, 10, 1000);
        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        // 工具按 MT5 服务器时间（UTC+3）的字面标签筛选区间：窗口两端都必须换算成服务器时间，
        // 否则区间末端比服务器时间慢 1 小时，正在形成中的最新一根 K 线会被排除，看起来像数据延迟。
        // 给出历史锚点时以锚点为窗口末端（同样换算成服务器时间标签），返回锚点之前最近的一批。
        DateTime windowEndServer;
        if (beforeUnixSeconds != null)
        {
            if (beforeUnixSeconds.Value <= 0)
            {
                throw new ArgumentException("历史锚点时间无效。");
            }

            windowEndServer = DateTimeOffset
                .FromUnixTimeSeconds(beforeUnixSeconds.Value)
                .UtcDateTime
                .AddSeconds(ServerUtcOffsetSeconds);
        }
        else
        {
            windowEndServer = DateTime.UtcNow.AddSeconds(ServerUtcOffsetSeconds).AddHours(2);
        }

        double windowMinutes = minutesPerBar * (barCount * 1.6 + 120.0);
        var arguments = new
        {
            symbol = target,
            period = normalizedTimeframe,
            datetime_from = windowEndServer.AddMinutes(-windowMinutes).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            datetime_to = windowEndServer.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
        };
        JsonNode result = await CallToolAsync(
            configuration,
            token,
            owner,
            ChartHistoryToolName,
            arguments,
            cancellationToken);
        return ParseBars(Mt5TradeManagementService.ExtractPayload(result), barCount);
    }

    /// <summary>把图表历史工具的业务载荷解析成 K 线列表：跳过时间或价格无效的条目，按时间去重并升序，只保留最近的若干根。</summary>
    /// <param name="payload">图表历史工具的业务载荷，顶层包含 history 数组，每项含 time、open、high、low、close 与可选的成交量字段。</param>
    /// <param name="maxCount">最多保留的最近根数。</param>
    /// <returns>按 UTC 的 Unix 秒升序排列的 K 线列表；载荷没有 history 数组时为空列表。</returns>
    public static IReadOnlyList<ChartBarDto> ParseBars(JsonNode payload, int maxCount)
    {
        if (payload["history"] is not JsonArray history)
        {
            return [];
        }

        var byTime = new SortedDictionary<long, ChartBarDto>();
        foreach (JsonNode? item in history)
        {
            if (item is not JsonObject entry)
            {
                continue;
            }

            long? time = ParseBarTime(entry);
            if (time == null)
            {
                continue;
            }

            double open = GetNumber(entry, "open");
            double high = GetNumber(entry, "high");
            double low = GetNumber(entry, "low");
            double close = GetNumber(entry, "close");
            if (open <= 0 || high <= 0 || low <= 0 || close <= 0 || high < low)
            {
                continue;
            }

            double volume = GetNumber(entry, "tick_volume");
            if (volume <= 0)
            {
                volume = GetNumber(entry, "volume");
            }

            if (volume <= 0)
            {
                volume = GetNumber(entry, "real_volume");
            }

            byTime[time.Value] = new ChartBarDto
            {
                Time = time.Value,
                Open = open,
                High = high,
                Low = low,
                Close = close,
                Volume = volume
            };
        }

        var bars = new List<ChartBarDto>(byTime.Values);
        if (bars.Count > maxCount)
        {
            bars.RemoveRange(0, bars.Count - maxCount);
        }

        return bars;
    }

    /// <summary>把单根 K 线的时间字段换算为 UTC 的 Unix 秒：数值按 MT5 服务器时间（UTC+3）的 Unix 秒理解，带时区的文本按其时区解析，无时区的文本按服务器墙钟时间理解。</summary>
    /// <param name="entry">单根 K 线对象。</param>
    /// <returns>UTC 的 Unix 秒；字段缺失或无法解析时返回空。</returns>
    private static long? ParseBarTime(JsonObject entry)
    {
        if (entry["time"] is not JsonValue value)
        {
            return null;
        }

        if (value.TryGetValue<long>(out long epoch))
        {
            return epoch - ServerUtcOffsetSeconds;
        }

        if (value.TryGetValue<double>(out double epochDouble))
        {
            return (long)epochDouble - ServerUtcOffsetSeconds;
        }

        if (!value.TryGetValue<string>(out string? text) || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        text = text.Trim();
        bool hasZone = text.EndsWith("Z", StringComparison.OrdinalIgnoreCase)
            || text.Contains('+')
            || text.LastIndexOf('-') > 10;
        if (hasZone && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset withZone))
        {
            return withZone.ToUnixTimeSeconds();
        }

        string[] formats =
        [
            "yyyy.MM.dd HH:mm:ss",
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy.MM.ddTHH:mm:ss"
        ];
        if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime wallClock))
        {
            var serverTime = new DateTimeOffset(wallClock, TimeSpan.FromSeconds(ServerUtcOffsetSeconds));
            return serverTime.ToUnixTimeSeconds();
        }

        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fallback))
        {
            var serverTime = new DateTimeOffset(fallback, TimeSpan.FromSeconds(ServerUtcOffsetSeconds));
            return serverTime.ToUnixTimeSeconds();
        }

        return null;
    }

    /// <summary>把市场报价工具的业务载荷解析成按类型分组的品种目录：品种名去重，类型内按名称排序，类型间按名称排序。</summary>
    /// <param name="payload">品种工具的业务载荷，顶层包含 symbols 数组，每项含 symbol 与 sector 字段。</param>
    /// <returns>分组后的品种目录；载荷没有 symbols 数组时类型列表为空。</returns>
    public static SymbolCatalogDto ParseCatalog(JsonNode payload)
    {
        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (payload["symbols"] is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is not JsonObject entry)
                {
                    continue;
                }

                string? name = GetText(entry, "symbol");
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                name = name.Trim();
                if (!seen.Add(name))
                {
                    continue;
                }

                string category = GetText(entry, "sector")?.Trim() ?? "";
                if (category.Length == 0)
                {
                    category = UndefinedCategory;
                }

                if (!groups.TryGetValue(category, out List<string>? symbols))
                {
                    symbols = new List<string>();
                    groups[category] = symbols;
                }

                symbols.Add(name);
            }
        }

        var categories = new List<SymbolCategoryDto>();
        foreach (KeyValuePair<string, List<string>> pair in groups)
        {
            pair.Value.Sort(StringComparer.OrdinalIgnoreCase);
            categories.Add(new SymbolCategoryDto
            {
                Category = pair.Key,
                Symbols = pair.Value
            });
        }

        categories.Sort((left, right) => string.Compare(left.Category, right.Category, StringComparison.OrdinalIgnoreCase));
        return new SymbolCatalogDto
        {
            Categories = categories,
            FetchedAtUtc = DateTime.UtcNow
        };
    }

    /// <summary>读取当前用户的品种目录，优先使用短时缓存，过期后重新经 MCP 拉取并解析。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>按类型分组的品种目录。</returns>
    /// <exception cref="ArgumentException">当前用户没有可用的 MT5 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败或未返回任何品种时抛出。</exception>
    private async Task<SymbolCatalogDto> GetCatalogAsync(string owner, CancellationToken cancellationToken)
    {
        if (CatalogCache.TryGetValue(owner, out (SymbolCatalogDto Catalog, DateTime ExpiresUtc) cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            return cached.Catalog;
        }

        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        JsonNode result = await CallToolAsync(
            configuration,
            token,
            owner,
            MarketWatchToolName,
            new { include_hidden = true, limit = CatalogLimit },
            cancellationToken);
        SymbolCatalogDto catalog = ParseCatalog(Mt5TradeManagementService.ExtractPayload(result));
        if (catalog.Categories.Count == 0)
        {
            logger.LogError("MT5 MCP 未返回任何交易品种，用户={UserName}", owner);
            throw new InvalidOperationException("MT5 MCP 未返回任何交易品种，请确认 MT5 终端已启动并已登录。");
        }

        CatalogCache[owner] = (catalog, DateTime.UtcNow.AddSeconds(CatalogCacheSeconds));
        return catalog;
    }

    /// <summary>解析当前用户的 MT5 MCP 配置：取工具列表包含市场报价品种工具的已启用 MCP 配置，发现结果按配置编号短时缓存。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">发现操作取消标记。</param>
    /// <returns>MT5 MCP 配置及其明文令牌。</returns>
    /// <exception cref="ArgumentException">没有已启用的 MCP 配置、或没有任何配置提供市场报价品种工具时抛出。</exception>
    /// <summary>清除指定用户的工具发现与品种目录缓存：切换 MT5 账号后调用，使品种目录立即改走新账号的 MCP 配置，而不是等缓存自然过期。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    public static void ClearDiscoveryCache(string owner)
    {
        DiscoveryCache.TryRemove(owner, out _);
        CatalogCache.TryRemove(owner, out _);
    }

    private async Task<(AiConfiguration Configuration, string Token)> ResolveConfigurationAsync(string owner, CancellationToken cancellationToken)
    {
        (AiConfiguration Configuration, string Token)? pinned = await Mt5AccountService.ResolvePinnedMcpAsync(
            database,
            protection,
            owner,
            cancellationToken);
        if (pinned != null)
        {
            DiscoveryCache[owner] = (pinned.Value.Configuration.Id, DateTime.UtcNow.AddSeconds(DiscoveryCacheSeconds));
            return pinned.Value;
        }

        if (DiscoveryCache.TryGetValue(owner, out (int ConfigurationId, DateTime ExpiresUtc) cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            AiConfiguration? hit = await database.AiConfigurations.AsNoTracking().SingleOrDefaultAsync(
                item => item.Id == cached.ConfigurationId && item.UserName == owner && item.Kind == "mcp" && item.Enabled,
                cancellationToken);
            if (hit != null)
            {
                return (hit, ReadSecret(hit));
            }

            DiscoveryCache.TryRemove(owner, out _);
        }

        List<AiConfiguration> configurations = await database.AiConfigurations.AsNoTracking()
            .Where(item => item.UserName == owner && item.Kind == "mcp" && item.Enabled)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (configurations.Count == 0)
        {
            throw new ArgumentException("尚未配置 MT5 MCP：请先在「MCP 管理」中保存并启用 MT5 的 MCP 配置。");
        }

        foreach (AiConfiguration configuration in configurations)
        {
            string token = ReadSecret(configuration);
            McpDiscoveryResult discovered;
            try
            {
                discovered = await mcp.DiscoverAsync(configuration, token, cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException or CryptographicException or ArgumentException)
            {
                logger.LogError(
                    exception,
                    "品种目录跳过不可用的 MCP 配置，配置编号={ConfigurationId}",
                    configuration.Id);
                continue;
            }

            bool hasMarketWatchTool = discovered.Tools.Any(tool => tool["name"]?.GetValue<string>() == MarketWatchToolName);
            if (hasMarketWatchTool)
            {
                DiscoveryCache[owner] = (configuration.Id, DateTime.UtcNow.AddSeconds(DiscoveryCacheSeconds));
                return (configuration, token);
            }
        }

        throw new ArgumentException("已启用的 MCP 配置中没有 MT5 品种工具（get_marketwatch_symbols），请确认 MT5 MCP 配置正确并已启用。");
    }

    /// <summary>调用 MCP 工具并统一处理传输异常与工具级失败，失败原因以中文异常向上抛出。</summary>
    /// <param name="configuration">已解析的 MT5 MCP 配置。</param>
    /// <param name="token">配置的明文令牌，不写入日志。</param>
    /// <param name="owner">已经认证的用户名，用于日志上下文。</param>
    /// <param name="toolName">工具真实名称。</param>
    /// <param name="arguments">工具参数对象。</param>
    /// <param name="cancellationToken">本次调用取消标记。</param>
    /// <returns>MCP 工具结果（含 content 的原始结构）。</returns>
    /// <exception cref="InvalidOperationException">传输失败或工具返回 isError 时抛出。</exception>
    private async Task<JsonNode> CallToolAsync(
        AiConfiguration configuration,
        string token,
        string owner,
        string toolName,
        object arguments,
        CancellationToken cancellationToken)
    {
        JsonElement argumentsElement = JsonSerializer.SerializeToElement(arguments);
        JsonNode result;
        try
        {
            result = await mcp.CallToolAsync(configuration, token, toolName, argumentsElement, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "品种目录调用 MT5 MCP 工具失败，用户={UserName}，工具={ToolName}",
                owner,
                toolName);
            throw new InvalidOperationException("无法连接 MT5 MCP 服务，请检查 MCP 配置与 MT5 终端状态。", exception);
        }

        if (result["isError"]?.GetValue<bool>() == true)
        {
            string detail = ExtractContentText(result);
            if (detail.Length > 300)
            {
                detail = detail[..300];
            }

            logger.LogError(
                "品种目录 MT5 MCP 工具返回失败，用户={UserName}，工具={ToolName}，原因={Detail}",
                owner,
                toolName,
                detail);
            throw new InvalidOperationException($"MT5 工具执行失败：{detail}");
        }

        return result;
    }

    /// <summary>读取工具结果 content 里的第一段文本，用于失败原因展示。</summary>
    /// <param name="result">MCP 工具结果。</param>
    /// <returns>第一段文本；没有文本时返回通用说明。</returns>
    private static string ExtractContentText(JsonNode result)
    {
        if (result is JsonObject resultObject && resultObject["content"] is JsonArray content)
        {
            foreach (JsonNode? item in content)
            {
                if (item is JsonObject itemObject
                    && itemObject["text"] is JsonValue textValue
                    && textValue.TryGetValue<string>(out string? text)
                    && !string.IsNullOrWhiteSpace(text))
                {
                    return text.Trim();
                }
            }
        }

        return "MT5 终端未提供具体原因。";
    }

    /// <summary>读取品种条目里的字符串字段。</summary>
    /// <param name="entry">单个品种对象。</param>
    /// <param name="name">字段名。</param>
    /// <returns>字段文本；字段缺失或不是字符串时返回空。</returns>
    private static string? GetText(JsonObject entry, string name)
    {
        if (entry[name] is JsonValue value && value.TryGetValue<string>(out string? text))
        {
            return text;
        }

        return null;
    }

    /// <summary>读取品种条目里的数值字段。</summary>
    /// <param name="entry">单个品种对象。</param>
    /// <param name="name">字段名。</param>
    /// <returns>字段数值；字段缺失或不是数值时返回 0。</returns>
    private static double GetNumber(JsonObject entry, string name)
    {
        if (entry[name] is JsonValue value && value.TryGetValue<double>(out double number))
        {
            return number;
        }

        return 0;
    }

    /// <summary>兼容原有数据保护密文和历史明文凭证，不将明文写入日志。</summary>
    /// <param name="configuration">当前用户的 MCP 配置。</param>
    /// <returns>可用于本次请求的凭证。</returns>
    private string ReadSecret(AiConfiguration configuration)
    {
        string secret = configuration.Secret;
        if (secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            return protection.CreateProtector("OpenOrders.AiSecrets.v1").Unprotect(secret);
        }

        return secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? secret[7..].Trim() : secret.Trim();
    }
}

/// <summary>一个类型（MT5 的 sector）及其下的全部品种。</summary>
public sealed class SymbolCategoryDto
{
    /// <summary>获取或设置类型名称，即 MT5 返回的 sector 原值。</summary>
    public string Category { get; set; } = "";

    /// <summary>获取或设置该类型下的品种名称，已去重并按名称排序。</summary>
    public IReadOnlyList<string> Symbols { get; set; } = [];
}

/// <summary>按类型分组的完整品种目录。</summary>
public sealed class SymbolCatalogDto
{
    /// <summary>获取或设置全部类型分组，已按类型名称排序。</summary>
    public IReadOnlyList<SymbolCategoryDto> Categories { get; set; } = [];

    /// <summary>获取或设置本次目录拉取完成的 UTC 时间。</summary>
    public DateTime FetchedAtUtc { get; set; }
}

/// <summary>单个品种的当前报价。</summary>
public sealed class SymbolQuoteDto
{
    /// <summary>获取或设置品种名称（MT5 返回的原名）。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>获取或设置当前买价（bid）。</summary>
    public double Bid { get; set; }

    /// <summary>获取或设置当前卖价（ask）。</summary>
    public double Ask { get; set; }
}

/// <summary>单根 K 线：时间为 UTC 的 Unix 秒，价格为品种计价单位，成交量为 MT5 的 tick 量（终端未提供时为 0）。</summary>
public sealed class ChartBarDto
{
    /// <summary>获取或设置 K 线起始时间，UTC 的 Unix 秒。</summary>
    public long Time { get; set; }

    /// <summary>获取或设置开盘价。</summary>
    public double Open { get; set; }

    /// <summary>获取或设置最高价。</summary>
    public double High { get; set; }

    /// <summary>获取或设置最低价。</summary>
    public double Low { get; set; }

    /// <summary>获取或设置收盘价（当前未收盘的 K 线为最新价）。</summary>
    public double Close { get; set; }

    /// <summary>获取或设置成交量（tick 量）；终端未提供成交量时为 0。</summary>
    public double Volume { get; set; }
}

/// <summary>类型列表接口结果：全部类型名称，以及被定位品种所属的类型。</summary>
public sealed class SymbolCategoriesDto
{
    /// <summary>获取或设置全部类型名称（MT5 的 sector 原值），已按名称排序。</summary>
    public IReadOnlyList<string> Categories { get; set; } = [];

    /// <summary>获取或设置被定位品种所属的类型；未请求定位或品种不存在时为空。</summary>
    public string? SymbolCategory { get; set; }
}

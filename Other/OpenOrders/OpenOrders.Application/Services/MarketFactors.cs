using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>行情分析页面的服务端多因子数据源：经 MT5 MCP 拉取 K 线后用与 AI 决策相同的口径计算技术因子（AutoTradeFactors），黄金品种再附 FRED 基本面行；结果按用户与品种缓存 5 分钟，单个周期失败只降级该周期。</summary>
public static class MarketFactors
{
    /// <summary>单个周期的因子结果：周期代码与因子快照（拉取或计算失败时快照为空）。</summary>
    /// <param name="Timeframe">周期代码（M30、H1、H4、D1）。</param>
    /// <param name="Snapshot">因子快照；不可用时为空。</param>
    public sealed record TimeframeFactors(string Timeframe, AutoTradeFactors.FactorSnapshot? Snapshot);

    /// <summary>多因子面板的完整响应：技术因子（四周期）、基本面行（仅黄金类品种）与整体错误说明。</summary>
    /// <param name="Symbol">交易品种。</param>
    /// <param name="IsGold">是否为黄金类品种（决定是否附带黄金基本面）。</param>
    /// <param name="Timeframes">各周期的因子结果。</param>
    /// <param name="Fundamentals">基本面面板的逐行文本（不含标题行）；不可用时为空列表。</param>
    /// <param name="Error">整体不可用时的说明（如未配置 MCP）；可用时为空。</param>
    /// <param name="GeneratedAt">本响应的生成时刻（UTC），命中缓存时为缓存生成时刻。</param>
    public sealed record FactorsPayload(
        string Symbol,
        bool IsGold,
        IReadOnlyList<TimeframeFactors> Timeframes,
        IReadOnlyList<string> Fundamentals,
        string? Error,
        DateTimeOffset GeneratedAt);

    /// <summary>页面展示的固定周期集合，与 EA 指标矩阵的四列一致。</summary>
    private static readonly string[] PageTimeframes = ["M30", "H1", "H4", "D1"];

    /// <summary>每个周期拉取的 K 线根数：因子需要 ROC168 与 MA200 的长窗口，与自动交易引擎同口径。</summary>
    private const int MaxBars = 320;

    /// <summary>面板缓存有效期；因子变化慢，5 分钟足够，也避免页面 30 秒刷新反复打 MCP。</summary>
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    /// <summary>保护缓存字典的锁。</summary>
    private static readonly object CacheLock = new();

    /// <summary>按“用户|品种”缓存的面板响应。</summary>
    private static readonly Dictionary<string, (DateTimeOffset At, FactorsPayload Payload)> Cache = new();

    /// <summary>清空因子面板缓存：切换 MT5 账号后调用，避免短时间内继续展示旧账号终端算出的因子。</summary>
    public static void ClearCache()
    {
        lock (CacheLock)
        {
            Cache.Clear();
        }
    }

    /// <summary>取得指定品种的多因子面板：优先返回 5 分钟内的缓存；MCP 未配置时返回带错误说明的响应（基本面仍尽量附带）。</summary>
    /// <param name="database">读取用户 MCP 配置的数据库上下文。</param>
    /// <param name="mcp">调用 MT5 MCP 工具的客户端。</param>
    /// <param name="protection">解开 MCP 凭证的数据保护服务。</param>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="owner">已认证用户名（MCP 配置按用户隔离）。</param>
    /// <param name="symbol">交易品种（须已经过 ValidateSymbol 校验）。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>多因子面板响应。</returns>
    public static async Task<FactorsPayload> GetFactorsAsync(
        OpenOrdersDbContext database,
        McpClientService mcp,
        IDataProtectionProvider protection,
        ILogger logger,
        string owner,
        string symbol,
        CancellationToken cancellationToken)
    {
        bool isGold = symbol.Contains("XAU", StringComparison.OrdinalIgnoreCase)
            || symbol.Contains("GOLD", StringComparison.OrdinalIgnoreCase);
        string cacheKey = owner + "|" + symbol.ToUpperInvariant();
        lock (CacheLock)
        {
            if (Cache.TryGetValue(cacheKey, out (DateTimeOffset At, FactorsPayload Payload) cached)
                && DateTimeOffset.UtcNow - cached.At < CacheLifetime)
            {
                return cached.Payload;
            }
        }

        Task<IReadOnlyList<string>> fundamentalsTask = isGold
            ? LoadFundamentalLinesAsync(logger, cancellationToken)
            : Task.FromResult<IReadOnlyList<string>>([]);
        AiConfiguration configuration;
        string token;
        try
        {
            (configuration, token) = await ResolveMcpAsync(database, protection, owner, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "行情分析多因子解析 MCP 配置失败，用户={Owner}", owner);
            string message = exception is ArgumentException
                ? exception.Message
                : "MCP 配置不可用，多因子暂时无法计算。";
            return new FactorsPayload(symbol, isGold, [], await fundamentalsTask, message, DateTimeOffset.UtcNow);
        }

        var snapshotTasks = new List<Task<AutoTradeFactors.FactorSnapshot?>>();
        foreach (string timeframe in PageTimeframes)
        {
            snapshotTasks.Add(LoadTimeframeSnapshotAsync(
                mcp,
                configuration,
                token,
                symbol,
                timeframe,
                logger,
                cancellationToken));
        }

        AutoTradeFactors.FactorSnapshot?[] snapshots = await Task.WhenAll(snapshotTasks);
        var timeframes = new List<TimeframeFactors>();
        for (int i = 0; i < PageTimeframes.Length; i++)
        {
            timeframes.Add(new TimeframeFactors(PageTimeframes[i], snapshots[i]));
        }

        IReadOnlyList<string> fundamentals = await fundamentalsTask;
        var payload = new FactorsPayload(symbol, isGold, timeframes, fundamentals, null, DateTimeOffset.UtcNow);
        lock (CacheLock)
        {
            Cache[cacheKey] = (payload.GeneratedAt, payload);
        }

        return payload;
    }

    /// <summary>读取 FRED 基本面面板并拆成逐行文本（去掉标题行）；不可用时返回空列表。</summary>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>基本面逐行文本。</returns>
    private static async Task<IReadOnlyList<string>> LoadFundamentalLinesAsync(
        ILogger logger,
        CancellationToken cancellationToken)
    {
        string panel;
        try
        {
            panel = await FundamentalFactors.GetPanelTextAsync(logger, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // 基本面只是面板的补充行：任何失败都降级为空，绝不能拖垮整个因子接口。
            logger.LogError(exception, "行情多因子面板读取基本面失败，已降级为仅技术因子");
            return [];
        }
        if (panel.StartsWith("（基本面因子不可用", StringComparison.Ordinal))
        {
            return [];
        }

        var lines = new List<string>();
        foreach (string rawLine in panel.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length > 0)
            {
                lines.Add(line);
            }
        }

        if (lines.Count > 0)
        {
            lines.RemoveAt(0);
        }

        return lines;
    }

    /// <summary>找到当前用户启用中的第一个 MT5 MCP 配置并读出其凭证（与自动交易引擎同一解析口径）。</summary>
    /// <param name="database">数据库上下文。</param>
    /// <param name="protection">数据保护服务。</param>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>MCP 配置与明文凭证。</returns>
    /// <exception cref="ArgumentException">尚未配置任何启用的 MCP 时抛出。</exception>
    private static async Task<(AiConfiguration Configuration, string Token)> ResolveMcpAsync(
        OpenOrdersDbContext database,
        IDataProtectionProvider protection,
        string owner,
        CancellationToken cancellationToken)
    {
        (AiConfiguration Configuration, string Token)? pinned = await Mt5AccountService.ResolvePinnedMcpAsync(
            database,
            protection,
            owner,
            cancellationToken);
        if (pinned != null)
        {
            return pinned.Value;
        }

        AiConfiguration? configuration = await database.AiConfigurations
            .AsNoTracking()
            .Where(item => item.UserName == owner && item.Kind == "mcp" && item.Enabled)
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (configuration == null)
        {
            throw new ArgumentException("尚未配置 MT5 MCP：请先在「MCP 管理」中保存并启用 MT5 的 MCP 配置。");
        }

        return (configuration, ReadSecret(protection, configuration));
    }

    /// <summary>兼容数据保护密文和历史明文凭证，不将明文写入日志（与自动交易引擎同一口径）。</summary>
    /// <param name="protection">数据保护服务。</param>
    /// <param name="configuration">当前用户的 MCP 配置。</param>
    /// <returns>可用于本次请求的凭证。</returns>
    private static string ReadSecret(IDataProtectionProvider protection, AiConfiguration configuration)
    {
        string secret = configuration.Secret;
        if (secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            return protection.CreateProtector("OpenOrders.AiSecrets.v1").Unprotect(secret);
        }

        return secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? secret[7..].Trim() : secret.Trim();
    }

    /// <summary>拉取单个周期的 K 线并计算因子快照；失败时记录异常并返回空（该周期在页面上标注不可用）。</summary>
    /// <param name="mcp">MCP 客户端。</param>
    /// <param name="configuration">已解析的 MT5 MCP 配置。</param>
    /// <param name="token">MCP 凭证。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="timeframe">周期代码。</param>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>因子快照；失败或数据不足时为空。</returns>
    private static async Task<AutoTradeFactors.FactorSnapshot?> LoadTimeframeSnapshotAsync(
        McpClientService mcp,
        AiConfiguration configuration,
        string token,
        string symbol,
        string timeframe,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            // 与自动交易引擎同口径：工具按 MT5 服务器时间（UTC+3）字面标签筛选，窗口换算成服务器时间。
            var serverNow = DateTime.UtcNow.AddHours(3);
            double windowMinutes = AutoTradeMath.TimeframeMinutes(timeframe) * (double)MaxBars;
            var arguments = new
            {
                symbol,
                period = timeframe,
                datetime_from = serverNow.AddMinutes(-windowMinutes).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                datetime_to = serverNow.AddHours(2).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
            };
            JsonNode result = await mcp.CallToolAsync(
                configuration,
                token,
                "get_chart_history",
                JsonSerializer.SerializeToElement(arguments),
                cancellationToken);
            JsonNode payload = Mt5TradeManagementService.ExtractPayload(result);
            if (payload["history"] is not JsonArray history || history.Count == 0)
            {
                return null;
            }

            var bars = new List<AutoTradeFactors.Bar>();
            foreach (JsonNode? item in history)
            {
                if (item is not JsonObject barObject)
                {
                    continue;
                }

                bars.Add(new AutoTradeFactors.Bar(
                    ReadValue(barObject, "open"),
                    ReadValue(barObject, "high"),
                    ReadValue(barObject, "low"),
                    ReadValue(barObject, "close")));
            }

            return AutoTradeFactors.BuildSnapshot(bars);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "行情分析多因子读取 K 线失败，品种={Symbol}，周期={Timeframe}",
                symbol,
                timeframe);
            return null;
        }
    }

    /// <summary>读取 K 线 JSON 对象中的数值字段。</summary>
    /// <param name="entry">单根 K 线对象。</param>
    /// <param name="name">字段名。</param>
    /// <returns>数值；缺失或不可解析时返回 0。</returns>
    private static double ReadValue(JsonObject entry, string name)
    {
        return entry[name] is JsonValue value && value.TryGetValue<double>(out double parsed) ? parsed : 0;
    }
}

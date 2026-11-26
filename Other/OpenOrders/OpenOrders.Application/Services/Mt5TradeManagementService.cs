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

/// <summary>通过站点已保存的 MT5 MCP 配置读取账户、持仓与挂单，并执行平仓、删单和止盈止损修改。</summary>
/// <param name="database">用户配置共用的数据库。</param>
/// <param name="mcp">发现和调用当前用户已启用 MCP 工具的客户端。</param>
/// <param name="protection">读取已有配置凭证的数据保护服务。</param>
/// <param name="logger">记录操作上下文、异常链和完整堆栈的日志。</param>
public sealed class Mt5TradeManagementService(
    OpenOrdersDbContext database,
    McpClientService mcp,
    IDataProtectionProvider protection,
    ILogger<Mt5TradeManagementService> logger)
{
    /// <summary>MT5 MCP 提供的持仓与挂单查询工具名称；用它识别哪个 MCP 配置是交易配置。</summary>
    private const string PositionsToolName = "get_trading_open_positions";

    /// <summary>MT5 MCP 提供的账户信息工具名称。</summary>
    private const string AccountToolName = "get_trading_account_info";

    /// <summary>MT5 MCP 提供的单持仓平仓工具名称。</summary>
    private const string ClosePositionToolName = "trade_close_single_position";

    /// <summary>MT5 MCP 提供的止盈止损修改工具名称，持仓与挂单共用。</summary>
    private const string ModifySlTpToolName = "trade_modify_sl_tp";

    /// <summary>MT5 MCP 提供的挂单删除工具名称。</summary>
    private const string DeleteOrderToolName = "trade_delete_order";

    /// <summary>工具发现结果的缓存秒数；只缓存配置编号，账户与持仓数据每次都实时拉取。</summary>
    private const int DiscoveryCacheSeconds = 60;

    /// <summary>按用户缓存已发现的交易 MCP 配置编号，避免每次刷新都重新做工具发现。</summary>
    private static readonly ConcurrentDictionary<string, (int ConfigurationId, DateTime ExpiresUtc)> DiscoveryCache = new();

    /// <summary>读取账户摘要、当前持仓与挂单，并由服务端汇总总手数、多空手数和持仓浮盈。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>账户、持仓、挂单与聚合字段组成的总览。</returns>
    /// <exception cref="ArgumentException">当前用户没有可用的 MT5 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败或未返回账户信息时抛出。</exception>
    public async Task<TradeOverviewDto> GetOverviewAsync(string owner, CancellationToken cancellationToken)
    {
        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        JsonNode accountResult = await CallToolAsync(configuration, token, owner, AccountToolName, new { }, cancellationToken);
        TradeAccountDto? account = ParseAccount(ExtractPayload(accountResult));
        if (account == null)
        {
            logger.LogError("MT5 MCP 未返回账户信息，用户={UserName}", owner);
            throw new InvalidOperationException("MT5 MCP 未返回账户信息，请确认 MT5 终端已登录交易账户。");
        }
        JsonNode positionsResult = await CallToolAsync(
            configuration,
            token,
            owner,
            PositionsToolName,
            new { include_orders = true },
            cancellationToken);
        JsonNode positionsPayload = ExtractPayload(positionsResult);
        IReadOnlyList<TradePositionDto> positions = ParsePositions(positionsPayload);
        IReadOnlyList<TradePendingOrderDto> orders = ParseOrders(positionsPayload);
        TradeSummaryDto summary = AggregatePositions(positions);
        return new TradeOverviewDto
        {
            Account = account,
            Positions = positions,
            Orders = orders,
            TotalVolume = summary.TotalVolume,
            BuyVolume = summary.BuyVolume,
            SellVolume = summary.SellVolume,
            PositionsProfit = summary.PositionsProfit,
            FetchedAtUtc = DateTime.UtcNow
        };
    }

    /// <summary>只读取当前 MT5 交易账号的登录名（不拉持仓与挂单），供授权按账号校验等只需要账号的场景使用。</summary>
    /// <param name="owner">已经认证的用户名，用于配置归属校验与日志。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>当前交易账号的登录名字符串。</returns>
    /// <exception cref="ArgumentException">当前用户没有可用的 MT5 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败或未返回账户信息时抛出。</exception>
    public async Task<string> GetAccountLoginAsync(string owner, CancellationToken cancellationToken)
    {
        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        JsonNode accountResult = await CallToolAsync(configuration, token, owner, AccountToolName, new { }, cancellationToken);
        TradeAccountDto? account = ParseAccount(ExtractPayload(accountResult));
        if (account == null || string.IsNullOrWhiteSpace(account.Login))
        {
            logger.LogError("MT5 MCP 未返回交易账号，用户={UserName}", owner);
            throw new InvalidOperationException("MT5 MCP 未返回交易账号，请确认 MT5 终端已登录交易账户。");
        }

        return account.Login.Trim();
    }

    /// <summary>平仓指定票号的单个持仓。</summary>
    /// <param name="owner">已经认证的用户名，用于操作日志与配置归属校验。</param>
    /// <param name="symbol">持仓品种。</param>
    /// <param name="positionTicket">持仓票号，纯数字字符串。</param>
    /// <param name="cancellationToken">本次操作取消标记。</param>
    /// <returns>平仓调用任务。</returns>
    /// <exception cref="ArgumentException">票号或品种不合法、或没有可用 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败时抛出。</exception>
    public async Task ClosePositionAsync(string owner, string symbol, string positionTicket, CancellationToken cancellationToken)
    {
        string validSymbol = ValidateSymbol(symbol);
        string validTicket = ValidateTicket(positionTicket);
        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        await CallToolAsync(
            configuration,
            token,
            owner,
            ClosePositionToolName,
            new { symbol = validSymbol, position_ticket = validTicket },
            cancellationToken);
        logger.LogInformation(
            "订单管理平仓成功，用户={UserName}，票号={Ticket}，品种={Symbol}",
            owner,
            validTicket,
            validSymbol);
    }

    /// <summary>删除指定票号的挂单。</summary>
    /// <param name="owner">已经认证的用户名，用于操作日志与配置归属校验。</param>
    /// <param name="symbol">挂单品种。</param>
    /// <param name="orderTicket">挂单票号，纯数字字符串。</param>
    /// <param name="cancellationToken">本次操作取消标记。</param>
    /// <returns>删单调用任务。</returns>
    /// <exception cref="ArgumentException">票号或品种不合法、或没有可用 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败时抛出。</exception>
    public async Task DeleteOrderAsync(string owner, string symbol, string orderTicket, CancellationToken cancellationToken)
    {
        string validSymbol = ValidateSymbol(symbol);
        string validTicket = ValidateTicket(orderTicket);
        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        await CallToolAsync(
            configuration,
            token,
            owner,
            DeleteOrderToolName,
            new { symbol = validSymbol, order_ticket = validTicket },
            cancellationToken);
        logger.LogInformation(
            "订单管理删除挂单成功，用户={UserName}，票号={Ticket}，品种={Symbol}",
            owner,
            validTicket,
            validSymbol);
    }

    /// <summary>修改持仓或挂单的止盈止损；参数为空表示保持不变，0 表示清除该项。</summary>
    /// <param name="owner">已经认证的用户名，用于操作日志与配置归属校验。</param>
    /// <param name="symbol">持仓或挂单品种。</param>
    /// <param name="ticket">持仓或挂单票号，纯数字字符串。</param>
    /// <param name="ticketKind">票号类型：position 表示持仓，order 表示挂单。</param>
    /// <param name="stopLoss">新止损价；为空保持不变，0 清除。</param>
    /// <param name="takeProfit">新止盈价；为空保持不变，0 清除。</param>
    /// <param name="cancellationToken">本次操作取消标记。</param>
    /// <returns>改单调用任务。</returns>
    /// <exception cref="ArgumentException">入参不合法、或没有可用 MCP 配置时抛出。</exception>
    /// <exception cref="InvalidOperationException">MCP 调用失败时抛出。</exception>
    public async Task ModifySlTpAsync(
        string owner,
        string symbol,
        string ticket,
        string ticketKind,
        double? stopLoss,
        double? takeProfit,
        CancellationToken cancellationToken)
    {
        string validSymbol = ValidateSymbol(symbol);
        string validTicket = ValidateTicket(ticket);
        ValidateSlTp(stopLoss, takeProfit);
        bool isPosition = ticketKind switch
        {
            "position" => true,
            "order" => false,
            _ => throw new ArgumentException("票号类型必须是 position（持仓）或 order（挂单）。")
        };
        (AiConfiguration configuration, string token) = await ResolveConfigurationAsync(owner, cancellationToken);
        var arguments = new JsonObject
        {
            ["symbol"] = validSymbol
        };
        if (isPosition)
        {
            arguments["position_ticket"] = validTicket;
        }
        else
        {
            arguments["order_ticket"] = validTicket;
        }

        if (stopLoss.HasValue)
        {
            arguments["sl"] = stopLoss.Value;
        }

        if (takeProfit.HasValue)
        {
            arguments["tp"] = takeProfit.Value;
        }

        await CallToolAsync(configuration, token, owner, ModifySlTpToolName, arguments, cancellationToken);
        logger.LogInformation(
            "订单管理修改止盈止损成功，用户={UserName}，票号={Ticket}，票号类型={TicketKind}，品种={Symbol}，止损={StopLoss}，止盈={TakeProfit}",
            owner,
            validTicket,
            ticketKind,
            validSymbol,
            stopLoss?.ToString("0.#####", CultureInfo.InvariantCulture) ?? "不变",
            takeProfit?.ToString("0.#####", CultureInfo.InvariantCulture) ?? "不变");
    }

    /// <summary>校验票号：必须是纯数字字符串。</summary>
    /// <param name="ticket">待校验的票号。</param>
    /// <returns>去除首尾空白后的票号。</returns>
    /// <exception cref="ArgumentException">票号为空或包含非数字字符时抛出。</exception>
    public static string ValidateTicket(string? ticket)
    {
        string value = ticket?.Trim() ?? "";
        if (value.Length == 0 || value.Length > 20 || !value.All(char.IsDigit))
        {
            throw new ArgumentException("票号必须是纯数字字符串。");
        }

        return value;
    }

    /// <summary>校验品种：不能为空且长度受限。</summary>
    /// <param name="symbol">待校验的品种名称。</param>
    /// <returns>去除首尾空白后的品种名称。</returns>
    /// <exception cref="ArgumentException">品种为空或过长时抛出。</exception>
    public static string ValidateSymbol(string? symbol)
    {
        string value = symbol?.Trim() ?? "";
        if (value.Length == 0 || value.Length > 32)
        {
            throw new ArgumentException("品种不能为空。");
        }

        return value;
    }

    /// <summary>校验止盈止损：至少填写一项，每项必须是有限数且不小于 0。</summary>
    /// <param name="stopLoss">止损价；为空保持不变，0 清除。</param>
    /// <param name="takeProfit">止盈价；为空保持不变，0 清除。</param>
    /// <exception cref="ArgumentException">两项都为空、或任一项为负数或非有限数时抛出。</exception>
    public static void ValidateSlTp(double? stopLoss, double? takeProfit)
    {
        if (!stopLoss.HasValue && !takeProfit.HasValue)
        {
            throw new ArgumentException("止盈和止损至少填写一项（留空表示保持不变，填 0 表示清除）。");
        }

        if (stopLoss.HasValue && (!double.IsFinite(stopLoss.Value) || stopLoss.Value < 0))
        {
            throw new ArgumentException("止损必须是大于等于 0 的数字。");
        }

        if (takeProfit.HasValue && (!double.IsFinite(takeProfit.Value) || takeProfit.Value < 0))
        {
            throw new ArgumentException("止盈必须是大于等于 0 的数字。");
        }
    }

    /// <summary>从 MCP 工具结果中剥出业务载荷：优先解析 content 文本里嵌的 JSON，没有 content 时原样返回。</summary>
    /// <param name="result">McpClientService 返回的工具结果。</param>
    /// <returns>业务载荷 JSON；文本不是 JSON 时返回原始结果。</returns>
    public static JsonNode ExtractPayload(JsonNode result)
    {
        if (result is JsonObject resultObject && resultObject["content"] is JsonArray content)
        {
            foreach (JsonNode? item in content)
            {
                if (item is not JsonObject itemObject)
                {
                    continue;
                }

                if (itemObject["text"] is not JsonValue textValue)
                {
                    continue;
                }

                if (!textValue.TryGetValue<string>(out string? text) || string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                try
                {
                    JsonNode? parsed = JsonNode.Parse(text);
                    if (parsed != null)
                    {
                        return parsed;
                    }
                }
                catch (JsonException)
                {
                    return result;
                }
            }
        }

        return result;
    }

    /// <summary>解析账户信息载荷，字段缺失时按 0 或空字符串处理。</summary>
    /// <param name="payload">账户工具的业务载荷。</param>
    /// <returns>账户摘要；载荷里没有账户对象时返回空。</returns>
    public static TradeAccountDto? ParseAccount(JsonNode payload)
    {
        JsonNode? accountNode = payload["account"];
        if (accountNode == null && payload["balance"] != null)
        {
            accountNode = payload;
        }

        if (accountNode is not JsonObject account)
        {
            return null;
        }

        return new TradeAccountDto
        {
            Server = GetText(account, "server") ?? "",
            Login = GetText(account, "login") ?? "",
            Balance = GetNumber(account, "balance") ?? 0,
            Equity = GetNumber(account, "equity") ?? 0,
            Margin = GetNumber(account, "margin") ?? 0,
            MarginFree = GetNumber(account, "margin_free") ?? 0,
            Profit = GetNumber(account, "profit") ?? 0,
            Currency = GetText(account, "currency") ?? ""
        };
    }

    /// <summary>解析持仓列表，按别名容错读取各字段。</summary>
    /// <param name="payload">持仓工具的业务载荷。</param>
    /// <returns>持仓列表；载荷没有 positions 数组时为空列表。</returns>
    public static IReadOnlyList<TradePositionDto> ParsePositions(JsonNode payload)
    {
        var positions = new List<TradePositionDto>();
        if (payload["positions"] is not JsonArray array)
        {
            return positions;
        }

        foreach (JsonNode? item in array)
        {
            if (item is not JsonObject entry)
            {
                continue;
            }

            positions.Add(new TradePositionDto
            {
                Ticket = GetText(entry, "position_id", "ticket", "position_ticket", "id") ?? "",
                Symbol = GetText(entry, "symbol") ?? "",
                Type = (GetText(entry, "type") ?? "").ToLowerInvariant(),
                Volume = GetNumber(entry, "volume", "open_volume", "current_volume") ?? 0,
                OpenPrice = GetNumber(entry, "open_price", "price_open") ?? 0,
                CurrentPrice = GetNumber(entry, "current_price", "price_current"),
                StopLoss = GetNumber(entry, "stop_loss", "sl") ?? 0,
                TakeProfit = GetNumber(entry, "take_profit", "tp") ?? 0,
                Profit = GetNumber(entry, "profit") ?? 0,
                OpenTime = GetTimeText(entry, "open_time", "setup_time", "time") ?? "",
                Magic = GetText(entry, "magic_number", "magic") ?? "",
                Comment = GetText(entry, "comment") ?? ""
            });
        }

        return positions;
    }

    /// <summary>解析挂单列表，按别名容错读取各字段。</summary>
    /// <param name="payload">持仓工具的业务载荷（orders 与 positions 在同一载荷内）。</param>
    /// <returns>挂单列表；载荷没有 orders 数组时为空列表。</returns>
    public static IReadOnlyList<TradePendingOrderDto> ParseOrders(JsonNode payload)
    {
        var orders = new List<TradePendingOrderDto>();
        if (payload["orders"] is not JsonArray array)
        {
            return orders;
        }

        foreach (JsonNode? item in array)
        {
            if (item is not JsonObject entry)
            {
                continue;
            }

            orders.Add(new TradePendingOrderDto
            {
                Ticket = GetText(entry, "ticket", "order_ticket", "order_id", "id") ?? "",
                Symbol = GetText(entry, "symbol") ?? "",
                Type = (GetText(entry, "type") ?? "").ToLowerInvariant(),
                Volume = GetNumber(entry, "volume", "open_volume", "volume_initial", "current_volume") ?? 0,
                Price = GetNumber(entry, "open_price", "price_open", "price") ?? 0,
                CurrentPrice = GetNumber(entry, "current_price", "price_current"),
                StopLoss = GetNumber(entry, "stop_loss", "sl") ?? 0,
                TakeProfit = GetNumber(entry, "take_profit", "tp") ?? 0,
                SetupTime = GetTimeText(entry, "setup_time", "open_time", "time_setup", "time") ?? "",
                Magic = GetText(entry, "magic_number", "magic") ?? "",
                Comment = GetText(entry, "comment") ?? ""
            });
        }

        return orders;
    }

    /// <summary>汇总持仓手数与盈亏：总手数、多空分别合计、持仓盈亏合计，结果保留两位小数。</summary>
    /// <param name="positions">当前持仓列表。</param>
    /// <returns>聚合结果。</returns>
    public static TradeSummaryDto AggregatePositions(IReadOnlyList<TradePositionDto> positions)
    {
        double totalVolume = 0;
        double buyVolume = 0;
        double sellVolume = 0;
        double positionsProfit = 0;
        foreach (TradePositionDto position in positions)
        {
            totalVolume += position.Volume;
            if (position.Type == "buy")
            {
                buyVolume += position.Volume;
            }
            else if (position.Type == "sell")
            {
                sellVolume += position.Volume;
            }

            positionsProfit += position.Profit;
        }

        return new TradeSummaryDto
        {
            TotalVolume = Math.Round(totalVolume, 2),
            BuyVolume = Math.Round(buyVolume, 2),
            SellVolume = Math.Round(sellVolume, 2),
            PositionsProfit = Math.Round(positionsProfit, 2)
        };
    }

    /// <summary>解析当前用户的交易 MCP 配置：取工具列表包含持仓查询工具的已启用 MCP 配置，发现结果按配置编号短时缓存。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">发现操作取消标记。</param>
    /// <returns>交易 MCP 配置及其明文令牌。</returns>
    /// <exception cref="ArgumentException">没有已启用的 MCP 配置、或没有任何配置提供交易查询工具时抛出。</exception>
    /// <summary>清除指定用户的工具发现缓存：切换 MT5 账号后调用，使订单管理立即改走新账号的 MCP 配置，而不是等缓存自然过期。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    public static void ClearDiscoveryCache(string owner)
    {
        DiscoveryCache.TryRemove(owner, out _);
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
                    "订单管理跳过不可用的 MCP 配置，配置编号={ConfigurationId}",
                    configuration.Id);
                continue;
            }

            bool hasPositionsTool = discovered.Tools.Any(tool => tool["name"]?.GetValue<string>() == PositionsToolName);
            if (hasPositionsTool)
            {
                DiscoveryCache[owner] = (configuration.Id, DateTime.UtcNow.AddSeconds(DiscoveryCacheSeconds));
                return (configuration, token);
            }
        }

        throw new ArgumentException("已启用的 MCP 配置中没有 MT5 交易查询工具（get_trading_open_positions），请确认 MT5 MCP 配置正确并已启用。");
    }

    /// <summary>调用 MCP 工具并统一处理传输异常与工具级失败，失败原因以中文异常向上抛出。</summary>
    /// <param name="configuration">已解析的交易 MCP 配置。</param>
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
                "订单管理调用 MT5 MCP 工具失败，用户={UserName}，工具={ToolName}",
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
                "订单管理 MT5 MCP 工具返回失败，用户={UserName}，工具={ToolName}，原因={Detail}",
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

    /// <summary>按别名顺序读取字符串字段，兼容数字形式的票号与 Magic。</summary>
    /// <param name="entry">持仓或挂单对象。</param>
    /// <param name="names">候选字段名，按优先级排列。</param>
    /// <returns>第一个存在的字段文本；都不存在时返回空。</returns>
    private static string? GetText(JsonObject entry, params string[] names)
    {
        foreach (string name in names)
        {
            if (entry[name] is not JsonValue value)
            {
                continue;
            }

            if (value.TryGetValue<string>(out string? text))
            {
                return text;
            }

            if (value.TryGetValue<long>(out long integer))
            {
                return integer.ToString(CultureInfo.InvariantCulture);
            }

            if (value.TryGetValue<double>(out double number))
            {
                return number.ToString("0.#####", CultureInfo.InvariantCulture);
            }
        }

        return null;
    }

    /// <summary>按别名顺序读取数值字段，兼容数字与字符串两种写法。</summary>
    /// <param name="entry">持仓或挂单对象。</param>
    /// <param name="names">候选字段名，按优先级排列。</param>
    /// <returns>第一个能解析的数值；都不存在时返回空。</returns>
    private static double? GetNumber(JsonObject entry, params string[] names)
    {
        foreach (string name in names)
        {
            if (entry[name] is not JsonValue value)
            {
                continue;
            }

            if (value.TryGetValue<double>(out double number))
            {
                return number;
            }

            if (value.TryGetValue<string>(out string? text)
                && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    /// <summary>按别名顺序读取时间字段：字符串原样返回，数字按 Unix 秒转换为标准时间文本。</summary>
    /// <param name="entry">持仓或挂单对象。</param>
    /// <param name="names">候选字段名，按优先级排列。</param>
    /// <returns>时间文本；都不存在时返回空。</returns>
    private static string? GetTimeText(JsonObject entry, params string[] names)
    {
        foreach (string name in names)
        {
            if (entry[name] is not JsonValue value)
            {
                continue;
            }

            if (value.TryGetValue<string>(out string? text) && !string.IsNullOrWhiteSpace(text))
            {
                return text;
            }

            if (value.TryGetValue<long>(out long seconds) && seconds > 0)
            {
                return DateTimeOffset.FromUnixTimeSeconds(seconds).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }
        }

        return null;
    }
}

/// <summary>MT5 交易账户摘要。</summary>
public sealed class TradeAccountDto
{
    /// <summary>获取或设置交易服务器名称。</summary>
    public string Server { get; set; } = "";

    /// <summary>获取或设置交易账号。</summary>
    public string Login { get; set; } = "";

    /// <summary>获取或设置账户余额。</summary>
    public double Balance { get; set; }

    /// <summary>获取或设置账户净值。</summary>
    public double Equity { get; set; }

    /// <summary>获取或设置已占用保证金。</summary>
    public double Margin { get; set; }

    /// <summary>获取或设置可用保证金。</summary>
    public double MarginFree { get; set; }

    /// <summary>获取或设置账户级浮动盈亏。</summary>
    public double Profit { get; set; }

    /// <summary>获取或设置账户币种。</summary>
    public string Currency { get; set; } = "";
}

/// <summary>一条 MT5 当前持仓。</summary>
public sealed class TradePositionDto
{
    /// <summary>获取或设置持仓票号。</summary>
    public string Ticket { get; set; } = "";

    /// <summary>获取或设置品种。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>获取或设置方向：buy 为多，sell 为空。</summary>
    public string Type { get; set; } = "";

    /// <summary>获取或设置手数。</summary>
    public double Volume { get; set; }

    /// <summary>获取或设置开仓价。</summary>
    public double OpenPrice { get; set; }

    /// <summary>获取或设置现价；上游未提供时为空。</summary>
    public double? CurrentPrice { get; set; }

    /// <summary>获取或设置止损价；0 表示未设置。</summary>
    public double StopLoss { get; set; }

    /// <summary>获取或设置止盈价；0 表示未设置。</summary>
    public double TakeProfit { get; set; }

    /// <summary>获取或设置浮动盈亏。</summary>
    public double Profit { get; set; }

    /// <summary>获取或设置开仓时间文本。</summary>
    public string OpenTime { get; set; } = "";

    /// <summary>获取或设置 Magic 编号文本。</summary>
    public string Magic { get; set; } = "";

    /// <summary>获取或设置备注。</summary>
    public string Comment { get; set; } = "";
}

/// <summary>一条 MT5 当前挂单。</summary>
public sealed class TradePendingOrderDto
{
    /// <summary>获取或设置挂单票号。</summary>
    public string Ticket { get; set; } = "";

    /// <summary>获取或设置品种。</summary>
    public string Symbol { get; set; } = "";

    /// <summary>获取或设置挂单类型原始值，如 buy_limit、sell_stop。</summary>
    public string Type { get; set; } = "";

    /// <summary>获取或设置手数。</summary>
    public double Volume { get; set; }

    /// <summary>获取或设置挂单价。</summary>
    public double Price { get; set; }

    /// <summary>获取或设置现价；上游未提供时为空。</summary>
    public double? CurrentPrice { get; set; }

    /// <summary>获取或设置止损价；0 表示未设置。</summary>
    public double StopLoss { get; set; }

    /// <summary>获取或设置止盈价；0 表示未设置。</summary>
    public double TakeProfit { get; set; }

    /// <summary>获取或设置挂单设置时间文本。</summary>
    public string SetupTime { get; set; } = "";

    /// <summary>获取或设置 Magic 编号文本。</summary>
    public string Magic { get; set; } = "";

    /// <summary>获取或设置备注。</summary>
    public string Comment { get; set; } = "";
}

/// <summary>持仓聚合结果：总手数、多空手数与持仓盈亏合计。</summary>
public sealed class TradeSummaryDto
{
    /// <summary>获取或设置全部持仓手数合计。</summary>
    public double TotalVolume { get; set; }

    /// <summary>获取或设置多头持仓手数合计。</summary>
    public double BuyVolume { get; set; }

    /// <summary>获取或设置空头持仓手数合计。</summary>
    public double SellVolume { get; set; }

    /// <summary>获取或设置全部持仓盈亏合计（持仓浮盈）。</summary>
    public double PositionsProfit { get; set; }
}

/// <summary>订单管理页总览：账户、持仓、挂单与服务端聚合字段。</summary>
public sealed class TradeOverviewDto
{
    /// <summary>获取或设置账户摘要。</summary>
    public TradeAccountDto Account { get; set; } = new();

    /// <summary>获取或设置当前持仓列表。</summary>
    public IReadOnlyList<TradePositionDto> Positions { get; set; } = [];

    /// <summary>获取或设置当前挂单列表。</summary>
    public IReadOnlyList<TradePendingOrderDto> Orders { get; set; } = [];

    /// <summary>获取或设置全部持仓手数合计。</summary>
    public double TotalVolume { get; set; }

    /// <summary>获取或设置多头持仓手数合计。</summary>
    public double BuyVolume { get; set; }

    /// <summary>获取或设置空头持仓手数合计。</summary>
    public double SellVolume { get; set; }

    /// <summary>获取或设置全部持仓盈亏合计（持仓浮盈）。</summary>
    public double PositionsProfit { get; set; }

    /// <summary>获取或设置本次数据拉取完成的 UTC 时间。</summary>
    public DateTime FetchedAtUtc { get; set; }
}

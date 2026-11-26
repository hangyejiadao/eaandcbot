using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BotSharp.Abstraction.Agents.Models;
using BotSharp.Abstraction.Conversations.Models;
using BotSharp.Abstraction.MLTasks.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.OpenPositions;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>执行一轮大模型自动交易决策：采集报价、K 线、账户与持仓组装上下文，调用绑定 Skill 的大模型产出决策，经确定性风控后通过 SuperEa 的 WebSocket 通道下单，并完整记录本轮。</summary>
/// <param name="database">自动交易配置、运行记录与交易记录数据库。</param>
/// <param name="catalog">读取 MT5 实时报价的品种目录服务。</param>
/// <param name="tradeManagement">读取 MT5 账户与持仓总览的服务。</param>
/// <param name="mcp">调用 MT5 MCP 工具读取 K 线历史的客户端。</param>
/// <param name="completion">BotSharp 一次性补全提供器，本引擎以无工具的代理调用，避免模型在决策轮中自行调用任何工具。</param>
/// <param name="providers">当前执行范围独享的模型配置集合，与对话服务同一注册方式。</param>
/// <param name="protection">读取已保存模型与 MCP 凭证的数据保护服务。</param>
/// <param name="eaClient">向 SuperEa 发送下单指令的 WebSocket 客户端。</param>
/// <param name="clock">UTC 时钟。</param>
/// <param name="logger">自动交易引擎诊断日志。</param>
/// <param name="weixinDelivery">向配置所有者微信私聊推送成交与暂停通知的服务；未绑定微信时内部跳过。</param>
public sealed class AutoTradeEngine(
OpenOrdersDbContext database,
Mt5SymbolCatalogService catalog,
Mt5TradeManagementService tradeManagement,
McpClientService mcp,
BotSharpCompletionProvider completion,
List<LlmProviderSetting> providers,
IDataProtectionProvider protection,
EaOrderClient eaClient,
TimeProvider clock,
ILogger<AutoTradeEngine> logger,
WeixinDirectDeliveryService? weixinDelivery = null)
{
    /// <summary>一轮决策的最长执行时间，超时按失败收尾，避免占用调度租约。</summary>
    private static readonly TimeSpan RunTimeout = TimeSpan.FromSeconds(240);

    /// <summary>连续失败达到该轮数后自动暂停调度。</summary>
    private const int MaxConsecutiveFailures = 3;

    /// <summary>上下文里最多附带的已收盘 K 线根数，控制模型输入长度。</summary>
    private const int MaxContextBars = 40;

    /// <summary>由调度器触发一轮：配置未启用或已被自动暂停时直接跳过。</summary>
    /// <param name="configId">自动交易配置编号。</param>
    /// <param name="executionId">调度器给出的本次执行编号，用于租约认领。</param>
    /// <param name="cancellationToken">宿主取消标记。</param>
    /// <returns>是否真正执行了本轮（被跳过或已被其他执行认领时返回 false）。</returns>
    public Task<bool> RunScheduledAsync(int configId, Guid executionId, CancellationToken cancellationToken)
    {
        return RunOnceAsync(configId, executionId, manual: false, cancellationToken);
    }

    /// <summary>由页面手动触发一轮：忽略启用与自动暂停状态，便于保存前验证整条链路。</summary>
    /// <param name="configId">自动交易配置编号。</param>
    /// <param name="executionId">本次手动执行的编号，用于租约认领。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>是否真正执行了本轮（配置不存在或已被其他执行认领时返回 false）。</returns>
    public Task<bool> RunManualAsync(int configId, Guid executionId, CancellationToken cancellationToken)
    {
        return RunOnceAsync(configId, executionId, manual: true, cancellationToken);
    }

    /// <summary>执行一轮完整决策并落库；同一配置同一时刻只允许一轮在跑（租约认领），异常一律收敛为失败记录而不是抛出。</summary>
    /// <param name="configId">自动交易配置编号。</param>
    /// <param name="executionId">本次执行编号，收尾更新只认领与自己编号一致的那一轮。</param>
    /// <param name="manual">是否为页面手动触发；手动触发忽略启用与自动暂停。</param>
    /// <param name="cancellationToken">宿主或请求取消标记。</param>
    /// <returns>是否真正执行了本轮。</returns>
    private async Task<bool> RunOnceAsync(
    int configId,
    Guid executionId,
    bool manual,
    CancellationToken cancellationToken)
    {
        AutoTradeConfig? config = await database.AutoTradeConfigs
        .AsNoTracking()
        .SingleOrDefaultAsync(item => item.Id == configId, cancellationToken);
        if (config == null)
        {
            return false;
        }

        if (!manual && (!config.Enabled || config.AutoPaused))
        {
            return false;
        }

        var startedUtc = clock.GetUtcNow().UtcDateTime;
        var expiredLease = startedUtc.AddMinutes(-5);
        var claimed = await database.AutoTradeConfigs
        .Where(item => item.Id == configId
        && item.LastExecutionId != executionId
        && (item.Status != "running" || item.LastRunUtc < expiredLease))
        .ExecuteUpdateAsync(update => update
        .SetProperty(item => item.Status, "running")
        .SetProperty(item => item.LastRunUtc, startedUtc)
        .SetProperty(item => item.LastExecutionId, executionId), cancellationToken);
        if (claimed == 0)
        {
            return false;
        }

        var log = new AutoTradeRunLog
        {
            ConfigId = config.Id,
            UserName = config.UserName,
            StartedUtc = startedUtc,
            Outcome = "failed"
        };
        bool failureCounted = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RunTimeout);
        try
        {
            await ExecuteCycleAsync(config, log, timeout.Token);
            failureCounted = log.Outcome == "failed";
        }
        catch (OperationCanceledException exception)
        {
            logger.LogError(exception, "自动交易一轮执行超时或被取消，配置={ConfigId}", configId);
            log.Outcome = "failed";
            log.Error = "本轮执行超时或被取消，未自动重试；若已发出下单请求，请先在终端核对订单，勿重复运行。";
            failureCounted = true;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "自动交易一轮执行异常，配置={ConfigId}", configId);
            log.Outcome = "failed";
            log.Error = "本轮执行异常，详情见服务日志。";
            failureCounted = true;
        }

        var finishedUtc = clock.GetUtcNow().UtcDateTime;
        log.FinishedUtc = finishedUtc;
        int failures = failureCounted ? config.ConsecutiveFailures + 1 : 0;
        bool autoPaused = config.AutoPaused || failures >= MaxConsecutiveFailures;
        if (!manual && autoPaused && !config.AutoPaused)
        {
            await NotifyAsync(
            config,
            $"自动交易「{config.Name}」已连续失败 {failures} 轮，已自动暂停调度，请到自动交易页面查看运行日志后恢复。",
            cancellationToken);
        }

        using var saveTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await database.AutoTradeConfigs
        .Where(item => item.Id == configId && item.LastExecutionId == executionId)
        .ExecuteUpdateAsync(update => update
        .SetProperty(item => item.Status, "idle")
        .SetProperty(item => item.LastFinishedUtc, finishedUtc)
        .SetProperty(item => item.ConsecutiveFailures, failures)
        .SetProperty(item => item.AutoPaused, autoPaused), saveTimeout.Token);
        database.AutoTradeRunLogs.Add(log);
        await database.SaveChangesAsync(saveTimeout.Token);
        return true;
    }

    /// <summary>完成一轮决策的主流程：采集、组装、决策、风控、执行与核对，结果全部写入运行记录。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="log">本轮的运行记录（原地填充）。</param>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    private async Task ExecuteCycleAsync(
    AutoTradeConfig config,
    AutoTradeRunLog log,
    CancellationToken cancellationToken)
    {
        string owner = config.UserName;
        SymbolQuoteDto? quote;
        try
        {
            quote = await catalog.GetQuoteAsync(owner, config.Symbol, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "自动交易读取报价失败，配置={ConfigId}，品种={Symbol}", config.Id, config.Symbol);
            quote = null;
        }

        if (quote == null || quote.Bid <= 0 || quote.Ask <= 0)
        {
            log.Error = $"未能取得 {config.Symbol} 的 MT5 实时报价，本轮作废（未调用模型、未下单）。请确认 MT5 已登录且 MCP 配置可用。";
            return;
        }

        TradeOverviewDto overview;
        try
        {
            overview = await tradeManagement.GetOverviewAsync(owner, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "自动交易读取账户与持仓失败，配置={ConfigId}", config.Id);
            log.Error = "未能读取 MT5 账户与持仓，本轮作废（未调用模型、未下单）。请确认 MT5 MCP 配置可用。";
            return;
        }

        string barsText = await LoadBarsTextAsync(config, cancellationToken);
        string fundamentalsText = await LoadFundamentalsTextAsync(cancellationToken);
        List<TradePositionDto> symbolPositions = overview.Positions
        .Where(item => string.Equals(item.Symbol, config.Symbol, StringComparison.OrdinalIgnoreCase))
        .ToList();
        string context = BuildContext(config, quote, overview, symbolPositions, barsText, fundamentalsText);
        log.ContextText = Limit(context, 32000);

        AiConfiguration? provider = await database.AiConfigurations
        .AsNoTracking()
        .Include(item => item.ProviderModels)
        .SingleOrDefaultAsync(
        item => item.Id == config.ProviderId && item.UserName == owner && item.Kind == "provider",
        cancellationToken);
        AiConfiguration? skill = await database.AiConfigurations
        .AsNoTracking()
        .SingleOrDefaultAsync(
        item => item.Id == config.SkillId && item.UserName == owner && item.Kind == "skill",
        cancellationToken);
        if (provider == null || skill == null || string.IsNullOrWhiteSpace(skill.Content))
        {
            log.Error = "绑定的大模型配置或 Skill 已不存在或内容为空，本轮作废。请到自动交易页面重新保存配置。";
            return;
        }

        string modelName = ResolveModelName(config, provider);
        if (modelName.Length == 0)
        {
            log.Error = "绑定的大模型配置没有可用模型，本轮作废。请在配置管理中为该提供商设置默认模型。";
            return;
        }

        string rawOutput = await CallModelAsync(config, provider, skill, modelName, context, cancellationToken);
        log.ModelOutput = Limit(rawOutput, 16000);
        AutoTradeDecision? decision = AutoTradeMath.ParseDecision(rawOutput);
        if (decision == null)
        {
            log.Error = "模型输出无法解析为决策 JSON，本轮按失败处理（未下单）。";
            return;
        }

        log.Action = decision.Action;
        log.Confidence = decision.Confidence;
        log.Reason = decision.Reason;
        if (decision.Action == "hold")
        {
            log.Outcome = "hold";
            log.RiskNote = "模型决定观望，本轮不开仓。";
            return;
        }

        if (decision.Confidence < config.ConfidenceThreshold)
        {
            log.Outcome = "rejected";
            log.RiskNote = $"置信度 {decision.Confidence:F2} 低于阈值 {config.ConfidenceThreshold:F2}，按拒绝处理。";
            return;
        }

        if (symbolPositions.Count > 0)
        {
            log.Outcome = "rejected";
            log.RiskNote = $"账户已有 {config.Symbol} 持仓 {symbolPositions.Count} 笔（票号 {string.Join("、", symbolPositions.Select(item => item.Ticket))}），为避免叠加仓位本轮不开新仓。";
            return;
        }

        bool isBuy = decision.Action == "buy";
        var prices = AutoTradeMath.ComputePrices(
        isBuy,
        quote.Bid,
        quote.Ask,
        config.StopLossDistance,
        config.TakeProfitDistance);
        string? directionError = OrderDirectionValidator.ValidateMarketOrder(
        isBuy,
        config.Symbol,
        prices.StopLoss,
        prices.TakeProfit,
        quote.Bid,
        quote.Ask);
        if (directionError != null)
        {
            log.Outcome = "rejected";
            log.RiskNote = "止盈止损方向校验未通过：" + directionError;
            return;
        }

        string operation = isBuy ? "Buy" : "Sell";
        string path = isBuy ? "/api/Buy" : "/api/Sell";
        string request = path
        + $"?Symbol={Uri.EscapeDataString(config.Symbol)}"
        + $"&Lot={((double)config.Lot).ToString(CultureInfo.InvariantCulture)}"
        + $"&Sl={prices.StopLoss.ToString(CultureInfo.InvariantCulture)}";
        if (prices.TakeProfit > 0)
        {
            request += $"&Tp={prices.TakeProfit.ToString(CultureInfo.InvariantCulture)}";
        }

        request += $"&Comment=OOAI-{config.Id}";
        log.EaRequest = request;
        string response;
        try
        {
            response = await eaClient.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.Error = "EA 通信失败：" + exception.Message + "。下单结果未知，请先在终端核对，勿重复运行。";
            return;
        }

        log.EaResponse = Limit(response, 16000);
        bool succeeded = response.Contains("成功") && !response.Contains("失败");
        long? recordId = await SaveTradeRecordAsync(
        config,
        operation,
        prices.StopLoss,
        decision,
        request,
        response,
        cancellationToken);
        log.TradeOrderRecordId = recordId;
        if (!succeeded)
        {
            log.Outcome = "failed";
            log.Error = "EA 拒绝或未能确认下单：" + Limit(response.Trim(), 300);
            return;
        }

        log.Outcome = "executed";
        var notes = new StringBuilder("方向校验通过；已按入场参考价 "
        + prices.Entry.ToString(CultureInfo.InvariantCulture)
        + " 计算止损 "
        + prices.StopLoss.ToString(CultureInfo.InvariantCulture));
        if (prices.TakeProfit > 0)
        {
            notes.Append("、止盈 ");
            notes.Append(prices.TakeProfit.ToString(CultureInfo.InvariantCulture));
        }

        notes.Append('。');
        notes.Append(await VerifyTakeProfitAsync(config, prices.TakeProfit, cancellationToken));
        log.RiskNote = notes.ToString();
        await NotifyAsync(
        config,
        $"自动交易「{config.Name}」已下单：{config.Symbol} {(isBuy ? "买入" : "卖出")} {config.Lot} 手，止损 {prices.StopLoss}"
        + (prices.TakeProfit > 0 ? $"，止盈 {prices.TakeProfit}" : "")
        + $"。理由：{decision.Reason}",
        cancellationToken);
    }

    /// <summary>按配置所选的每个 K 线周期各读取最近一段并加工为紧凑文本；单个周期失败只降级该段，MCP 整体不可用时返回统一说明（报价与持仓才是硬门槛）。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    /// <returns>各周期 K 线文本（每行一根，时间为 MT5 服务器时间）。</returns>
    private async Task<string> LoadBarsTextAsync(AutoTradeConfig config, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> timeframes = AutoTradeMath.ParseTimeframes(config.TimeframesJson);
        AiConfiguration configuration;
        string token;
        try
        {
            (configuration, token) = await ResolveMcpAsync(config.UserName, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "自动交易解析 MCP 配置失败，配置={ConfigId}", config.Id);
            return "（K 线不可用：MCP 配置不可用，仅凭报价与持仓决策时请更保守。）";
        }

        var sections = new List<string>();
        foreach (string timeframe in timeframes)
        {
            sections.Add(await LoadTimeframeBarsAsync(configuration, token, config, timeframe, cancellationToken));
        }

        return string.Join("\n\n", sections);
    }

    /// <summary>读取基本面因子面板（FRED 宏观读数，带 30 分钟缓存）；整体失败时降级为不可用说明，不影响本轮决策（报价与持仓才是硬门槛）。</summary>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    /// <returns>基本面面板文本或不可用说明。</returns>
    private async Task<string> LoadFundamentalsTextAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await FundamentalFactors.GetPanelTextAsync(logger, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "自动交易读取基本面因子失败");
            return "（基本面因子不可用：读取失败，本轮仅凭技术面与持仓决策。）";
        }
    }

    /// <summary>读取单个周期的最近 K 线并格式化为一段文本；窗口按周期长度推算，保证能覆盖足够根数。</summary>
    /// <param name="configuration">已解析的 MT5 MCP 配置。</param>
    /// <param name="token">MCP 凭证。</param>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="timeframe">K 线周期代码。</param>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    /// <returns>该周期的 K 线文本或不可用说明。</returns>
    private async Task<string> LoadTimeframeBarsAsync(
        AiConfiguration configuration,
        string token,
        AutoTradeConfig config,
        string timeframe,
        CancellationToken cancellationToken)
    {
        try
        {
            // 与图表接口同口径：工具按 MT5 服务器时间（UTC+3）字面标签筛选，窗口必须换算成服务器时间，
            // 否则模型上下文会缺失正在形成中的最新 K 线。
            var serverNow = DateTime.UtcNow.AddHours(3);
            // 窗口取 320 根：模型只看最近 40 根，但多因子面板需要 ROC168 与 MA200 的长窗口。
            double windowMinutes = AutoTradeMath.TimeframeMinutes(timeframe) * 320.0;
            var arguments = new
            {
                symbol = config.Symbol,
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
                return $"（{timeframe} K 线不可用：MCP 未返回历史数据。）";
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

            string? factorPanel = AutoTradeFactors.BuildPanelText(timeframe, bars);
            var builder = new StringBuilder();
            if (factorPanel != null)
            {
                builder.AppendLine(factorPanel);
                builder.AppendLine();
            }

            builder.AppendLine(timeframe + " K 线（最近 " + Math.Min(MaxContextBars, history.Count) + " 根，时间为 MT5 服务器时间）：");
            foreach (JsonNode? item in history.TakeLast(MaxContextBars))
            {
                if (item is not JsonObject bar)
                {
                    continue;
                }

                builder.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} O={1} H={2} L={3} C={4}",
                    ReadText(bar, "time"),
                    ReadNumber(bar, "open"),
                    ReadNumber(bar, "high"),
                    ReadNumber(bar, "low"),
                    ReadNumber(bar, "close")));
            }

            return builder.ToString().TrimEnd();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "自动交易读取 K 线失败，配置={ConfigId}，周期={Timeframe}", config.Id, timeframe);
            return $"（{timeframe} K 线不可用：读取失败。）";
        }
    }

    /// <summary>组装发送给模型的行情上下文：报价、K 线与多因子面板、基本面因子面板（均含使用规则）、账户、同品种持仓与本轮固定执行参数；组装结果会随运行记录落库，因子快照因此一并留存。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="quote">当前报价。</param>
    /// <param name="overview">账户与持仓总览。</param>
    /// <param name="symbolPositions">同品种的现有持仓。</param>
    /// <param name="barsText">K 线文本段。</param>
    /// <param name="fundamentalsText">基本面因子面板文本。</param>
    /// <returns>完整的用户消息文本。</returns>
    private static string BuildContext(
    AutoTradeConfig config,
    SymbolQuoteDto quote,
    TradeOverviewDto overview,
    IReadOnlyList<TradePositionDto> symbolPositions,
    string barsText,
    string fundamentalsText)
    {
        var builder = new StringBuilder();
        builder.AppendLine("现在执行一轮自动交易决策。请依据你的策略指令与下面的实时数据，只输出一个决策 JSON。");
        builder.AppendLine();
        builder.AppendLine("多因子面板使用规则：以动量（ROC）与 MA200 趋势背景定方向，两者冲突时降低置信度；RSI 仅作背景参考，不得单独作为开仓依据；ATR 只用于评估波动与止损尺度，不定方向。");
        builder.AppendLine();
        builder.AppendLine("");
        builder.AppendLine(string.Format(
        CultureInfo.InvariantCulture,
        "品种：{0}；Bid={1}；Ask={2}；点差={3}",
        config.Symbol,
        quote.Bid,
        quote.Ask,
        (quote.Ask - quote.Bid).ToString("0.#####", CultureInfo.InvariantCulture)));
        builder.AppendLine();
        builder.AppendLine("");
        builder.AppendLine(barsText);
        builder.AppendLine();
        builder.AppendLine(fundamentalsText);
        builder.AppendLine();
        builder.AppendLine("基本面面板使用规则：实际利率下行、美元走弱通常利多黄金，实际利率上行、美元走强通常利空；基本面定背景方向、技术因子定入场时机，两者冲突时降低置信度。");
        builder.AppendLine();
        builder.AppendLine("");
        builder.AppendLine(string.Format(
        CultureInfo.InvariantCulture,
        "余额={0}；净值={1}；可用保证金={2}；浮动盈亏={3}；币种={4}",
        overview.Account.Balance,
        overview.Account.Equity,
        overview.Account.MarginFree,
        overview.Account.Profit,
        overview.Account.Currency));
        builder.AppendLine();
        builder.AppendLine("");
        if (symbolPositions.Count == 0)
        {
            builder.AppendLine("无。注意：只要已有同品种持仓，系统本轮就不会开新仓，你仍可按策略判断给出动作，系统会记录并拦截。");
        }
        else
        {
            foreach (TradePositionDto position in symbolPositions)
            {
                builder.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "票号 {0}；方向 {1}；手数 {2}；开仓价 {3}；现价 {4}；止损 {5}；止盈 {6}；浮盈 {7}",
                position.Ticket,
                position.Type,
                position.Volume,
                position.OpenPrice,
                position.CurrentPrice,
                position.StopLoss,
                position.TakeProfit,
                position.Profit));
            }
        }

        builder.AppendLine();
        builder.AppendLine("");
        builder.AppendLine(string.Format(
        CultureInfo.InvariantCulture,
        "仓位大小：{0} 手；止损距离：{1}（价格单位）；止盈距离：{2}（0 表示不设止盈）；置信度低于 {3:F2} 的开仓决策会被系统拒绝。",
        config.Lot,
        config.StopLossDistance,
        config.TakeProfitDistance,
        config.ConfidenceThreshold));
        builder.AppendLine();
        builder.AppendLine("只输出一个 JSON 对象，不要输出任何其他文字：");
        builder.AppendLine("{\"action\":\"buy|sell|hold\",\"confidence\":0到1的小数,\"reason\":\"不超过200字的理由\"}");
        return builder.ToString().TrimEnd();
    }

    /// <summary>以无工具的一次性补全调用绑定的大模型：Skill 内容作策略指令，行情上下文作用户消息。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="provider">绑定的大模型地址项目。</param>
    /// <param name="skill">绑定的 Skill，其内容为策略指令。</param>
    /// <param name="modelName">已解析出的实际模型名。</param>
    /// <param name="context">行情上下文文本。</param>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    /// <returns>模型返回的原始文本。</returns>
    private async Task<string> CallModelAsync(
    AutoTradeConfig config,
    AiConfiguration provider,
    AiConfiguration skill,
    string modelName,
    string context,
    CancellationToken cancellationToken)
    {
        string key = ReadSecret(provider);
        var model = new LlmModelSetting
        {
            Id = modelName,
            Name = modelName,
            ApiKey = key,
            Endpoint = BotSharpChatService.NormalizeEndpoint(provider.Url).AbsoluteUri
        };
        if (string.IsNullOrEmpty(model.ApiKey))
        {
            model.ApiKey = "not-required";
        }

        providers.Clear();
        providers.Add(new LlmProviderSetting { Provider = "openai", Models = [model]});
        var agent = new Agent
        {
            Id = "openorders-auto-trade",
            Name = "OpenOrders 自动交易",
            Disabled = false,
            Instruction = skill.Content
            + "\n\n你只负责判断方向：输出 buy、sell 或 hold。"
            + "仓位大小、止损与止盈由系统按固定参数执行，你不要在输出里给价格或手数。"
            + "已有同品种持仓时系统不会开新仓。数据不足或信号不明确时输出 hold。",
            LlmConfig = new AgentLlmConfig { Provider = "openai", Model = model.Name}
        };
        var history = new List<RoleDialogModel> { new("user", context)};
        return await completion.ReplyAsync(
        agent,
        history,
        model,
        static (_, _, _, _) => Task.FromResult("{\"success\":false,\"error\":\"自动交易决策轮不提供工具调用。\"}"),
        cancellationToken);
    }

    /// <summary>解析本轮实际使用的模型名：配置指定优先，其次提供商默认模型，最后取模型列表第一个。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="provider">绑定的大模型地址项目（已包含模型列表）。</param>
    /// <returns>模型名；无任何可用模型时返回空字符串。</returns>
    private static string ResolveModelName(AutoTradeConfig config, AiConfiguration provider)
    {
        if (!string.IsNullOrWhiteSpace(config.ModelName))
        {
            return config.ModelName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(provider.Model))
        {
            return provider.Model.Trim();
        }

        return provider.ProviderModels.FirstOrDefault()?.Name?? "";
    }

    /// <summary>下单后回读持仓核对止盈是否真正挂上（按订单备注 OOAI-配置编号 识别本系统仓位）。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="expectedTakeProfit">期望的止盈价；0 表示本轮未设置止盈，无需核对。</param>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    /// <returns>核对结论文本，追加到风控说明末尾。</returns>
    private async Task<string> VerifyTakeProfitAsync(
    AutoTradeConfig config,
    double expectedTakeProfit,
    CancellationToken cancellationToken)
    {
        if (expectedTakeProfit <= 0)
        {
            return "";
        }

        try
        {
            TradeOverviewDto overview = await tradeManagement.GetOverviewAsync(config.UserName, cancellationToken);
            string marker = $"OOAI-{config.Id}";
            TradePositionDto? position = overview.Positions
            .Where(item => string.Equals(item.Symbol, config.Symbol, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.Ticket)
            .FirstOrDefault(item => item.Comment.Contains(marker, StringComparison.OrdinalIgnoreCase))
            ?? overview.Positions
            .Where(item => string.Equals(item.Symbol, config.Symbol, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.Ticket)
            .FirstOrDefault();
            if (position == null)
            {
                return "下单后未能在持仓中找到新仓位，请人工核对终端。";
            }

            return position.TakeProfit > 0
            ? $"下单后核对：新仓位（票号 {position.Ticket}）止盈已挂上（{position.TakeProfit}）。"
            : "下单后核对：新仓位未带止盈，EA 可能尚未支持 Tp 参数（需更新 SuperEa），请人工核对并补设止盈。";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "自动交易下单后核对止盈失败，配置={ConfigId}", config.Id);
            return "下单后核对止盈时读取持仓失败，请人工核对终端。";
        }
    }

    /// <summary>把自动下单写入交易记录，失败时只记日志不影响本轮结论（EA 已实际下单）。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="operation">操作名：Buy 或 Sell。</param>
    /// <param name="stopLossPrice">本轮计算出的止损价。</param>
    /// <param name="decision">模型决策。</param>
    /// <param name="request">发送给 EA 的请求文本。</param>
    /// <param name="response">EA 的响应文本。</param>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    /// <returns>交易记录编号；保存失败时返回空。</returns>
    private async Task<long?> SaveTradeRecordAsync(
    AutoTradeConfig config,
    string operation,
    double stopLossPrice,
    AutoTradeDecision decision,
    string request,
    string response,
    CancellationToken cancellationToken)
    {
        Dictionary<string, string> screenshotPaths = TradeOrderScreenshots.ExtractPaths(response);
        string reason = $"自动交易「{config.Name}」：{decision.Reason}";
        if (reason.Length > 500)
        {
            reason = reason[..500];
        }

        var record = new TradeOrderRecord
        {
            UserName = config.UserName,
            Operation = operation,
            Symbol = config.Symbol,
            Lot = (double)config.Lot,
            StopLossPrice = stopLossPrice,
            PendingPrice = null,
            ProfitPoint = null,
            Reason = reason,
            News = "",
            ChartInterval = "60",
            StudiesJson = "[]",
            EaRequest = request,
            EaResponse = response,
            ScreenshotPath = screenshotPaths.Values.FirstOrDefault(),
            ChartScreenshotPathsJson = JsonSerializer.Serialize(screenshotPaths)
        };
        database.TradeOrderRecords.Add(record);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return record.Id;
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "自动交易已下单但复盘记录保存失败，配置={ConfigId}", config.Id);
            return null;
        }
    }

    /// <summary>向配置所有者的微信私聊推送一条通知；未绑定微信或投递失败时只记日志，不影响本轮结果。</summary>
    /// <param name="config">本轮的配置快照。</param>
    /// <param name="text">通知正文。</param>
    /// <param name="cancellationToken">取消标记。</param>
    private async Task NotifyAsync(AutoTradeConfig config, string text, CancellationToken cancellationToken)
    {
        if (weixinDelivery == null)
        {
            return;
        }

        try
        {
            using var notifyTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            notifyTimeout.CancelAfter(TimeSpan.FromSeconds(20));
            await weixinDelivery.SendAsync(config.UserName, text, null, notifyTimeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "自动交易微信通知未确认，配置={ConfigId}", config.Id);
        }
    }

    /// <summary>找到当前用户启用中的 MT5 MCP 配置（按编号顺序取第一个），并读出其凭证。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="cancellationToken">带总超时的取消标记。</param>
    /// <returns>MCP 配置与明文凭证。</returns>
    /// <exception cref="ArgumentException">尚未配置任何启用的 MCP 时抛出。</exception>
    private async Task<(AiConfiguration Configuration, string Token)> ResolveMcpAsync(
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

        return (configuration, ReadSecret(configuration));
    }

    /// <summary>兼容原有数据保护密文和历史明文凭证，不将明文写入日志。</summary>
    /// <param name="configuration">当前用户的模型或 MCP 配置。</param>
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

    /// <summary>读取 K 线 JSON 对象中的字符串字段。</summary>
    /// <param name="entry">单根 K 线对象。</param>
    /// <param name="name">字段名。</param>
    /// <returns>字段文本；缺失或类型不符时返回空字符串。</returns>
    private static string ReadText(JsonObject entry, string name)
    {
        return entry[name] is JsonValue value && value.TryGetValue<string>(out string? text) ? text : "";
    }

    /// <summary>读取 K 线 JSON 对象中的数值字段（因子计算用）。</summary>
    /// <param name="entry">单根 K 线对象。</param>
    /// <param name="name">字段名。</param>
    /// <returns>数值；缺失或不可解析时返回 0。</returns>
    private static double ReadValue(JsonObject entry, string name)
    {
        return entry[name] is JsonValue value && value.TryGetValue<double>(out double parsed) ? parsed : 0;
    }

    /// <summary>读取 K 线 JSON 对象中的数值字段并按不变文化格式化。</summary>
    /// <param name="entry">单根 K 线对象。</param>
    /// <param name="name">字段名。</param>
    /// <returns>格式化后的数值文本；缺失时返回 0。</returns>
    private static string ReadNumber(JsonObject entry, string name)
    {
        double number = entry[name] is JsonValue value && value.TryGetValue<double>(out double parsed) ? parsed : 0;
        return number.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>限制落库文本长度，超出时截断并注明。</summary>
    /// <param name="value">原始文本。</param>
    /// <param name="maximum">允许保存的最大字符数。</param>
    /// <returns>原始文本或带截断说明的文本。</returns>
    private static string Limit(string value, int maximum)
    {
        const string suffix = "\n（内容过长，已截断。）";
        return value.Length <= maximum ? value : value[..(maximum - suffix.Length)] + suffix;
    }
}

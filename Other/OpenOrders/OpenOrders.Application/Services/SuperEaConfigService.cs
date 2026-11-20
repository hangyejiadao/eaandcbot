using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenOrders.Application.SuperEa;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>SuperEa 配置服务：按用户与品种把一份 StrategySummary 配置以「头记录 + 每策略一行」的关系方式保存，提供与 DLL 同形的 JSON 导出，并经网站与 EA 的 WebSocket 长连接把配置 JSON 发送给 EA。</summary>
/// <param name="database">保存配置头记录与策略行的数据库上下文。</param>
/// <param name="clock">提供 UTC 当前时间的时间源。</param>
/// <param name="eaClient">网站侧的 EA WebSocket 客户端服务，配置经其请求/应答通道发送。</param>
/// <param name="logger">记录发送失败与应答解析异常的诊断日志；日志只记用户与品种，不记配置正文。</param>
public sealed class SuperEaConfigService(
    OpenOrdersDbContext database,
    TimeProvider clock,
    EaWebSocketClientService eaClient,
    ILogger<SuperEaConfigService> logger)
{
    /// <summary>EA 侧接收配置的路由（ApiHelper.Execute 的扩展路由）；请求文本为该路由加品种查询参数、换行、配置 JSON 正文。</summary>
    public const string SetConfigRoute = "/api/SetStrategyConfig";

    /// <summary>发送配置后等待 EA 应答的最长时长，与下单通道的等待口径一致。</summary>
    private static readonly TimeSpan PushTimeout = TimeSpan.FromSeconds(30);

    /// <summary>读取指定品种的配置并组装为完整 StrategySummary；尚未保存时返回与 WinForm 初始状态一致的默认配置（一条已启用、无任何条件启用的策略，止损 800 点、止盈 1500 点）。</summary>
    /// <param name="owner">配置所属的已认证用户名。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>组装好的完整配置。</returns>
    /// <exception cref="ArgumentException">品种为空或过长时抛出。</exception>
    public async Task<StrategySummary> GetAsync(
        string owner,
        string symbol,
        CancellationToken cancellationToken)
    {
        string normalizedSymbol = NormalizeSymbol(symbol);
        SuperEaStrategyConfig? header = await LoadHeaderAsync(owner, normalizedSymbol, cancellationToken);
        if (header == null)
        {
            return CreateDefaultSummary();
        }

        return Assemble(header);
    }

    /// <summary>保存指定品种的配置：头记录写入全局字段，每条策略拆为一行，条件组以与配置文件同形的 JSON 列保存；重复保存时整体替换原策略行。</summary>
    /// <param name="owner">配置所属的已认证用户名。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="config">编辑页提交的完整配置。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>保存完成的任务。</returns>
    /// <exception cref="ArgumentException">品种或配置内容不合法时抛出。</exception>
    public async Task SaveAsync(
        string owner,
        string symbol,
        StrategySummary config,
        CancellationToken cancellationToken)
    {
        string normalizedSymbol = NormalizeSymbol(symbol);
        Validate(config);
        DateTime now = clock.GetUtcNow().UtcDateTime;
        SuperEaStrategyConfig? header = await LoadHeaderAsync(owner, normalizedSymbol, cancellationToken);
        if (header == null)
        {
            header = new SuperEaStrategyConfig
            {
                UserName = owner,
                Symbol = normalizedSymbol,
                CreatedUtc = now
            };
            database.SuperEaStrategyConfigs.Add(header);
        }

        ApplyHeader(header, config);
        header.UpdatedUtc = now;
        database.SuperEaStrategyEntries.RemoveRange(header.Entries);
        header.Entries.Clear();
        int sortOrder = 0;
        foreach (Strategy strategy in config.Strategies)
        {
            SuperEaStrategyEntry entry = SplitStrategy(strategy, sortOrder);
            sortOrder++;
            header.Entries.Add(entry);
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>读取已保存配置的导出 JSON：内容与 DLL 写盘的 {品种}Config.json 逐字同形，可直接放入 MQL5\Libraries\SuperEa 后由 EA 启动时读入。</summary>
    /// <param name="owner">配置所属的已认证用户名。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>导出 JSON 文本；尚未保存该品种配置时为 null。</returns>
    /// <exception cref="ArgumentException">品种为空或过长时抛出。</exception>
    public async Task<string?> GetStoredJsonAsync(
        string owner,
        string symbol,
        CancellationToken cancellationToken)
    {
        string normalizedSymbol = NormalizeSymbol(symbol);
        SuperEaStrategyConfig? header = await LoadHeaderAsync(owner, normalizedSymbol, cancellationToken);
        if (header == null)
        {
            return null;
        }

        return SuperEaConfigJson.Serialize(Assemble(header));
    }

    /// <summary>把已保存的配置经 WebSocket 发送给 EA：请求文本为「/api/SetStrategyConfig?Symbol=品种」加换行加配置 JSON，等待 EA 以 {"Success":true} 应答确认；未保存、未连通 EA、超时或 EA 未确认时均以失败结果返回并写明原因。</summary>
    /// <param name="owner">配置所属的已认证用户名。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="cancellationToken">取消发送的标记。</param>
    /// <returns>发送结果：是否被 EA 接受、中文说明与 EA 原始应答。</returns>
    /// <exception cref="ArgumentException">品种为空或过长时抛出。</exception>
    public async Task<SuperEaPushResultDto> PushAsync(
        string owner,
        string symbol,
        CancellationToken cancellationToken)
    {
        string normalizedSymbol = NormalizeSymbol(symbol);
        SuperEaStrategyConfig? header = await LoadHeaderAsync(owner, normalizedSymbol, cancellationToken);
        if (header == null)
        {
            return new SuperEaPushResultDto(false, "该品种尚未保存 SuperEa 配置，请先保存后再发送到 EA。", null);
        }

        string json = SuperEaConfigJson.Serialize(Assemble(header));
        string request = SetConfigRoute + "?Symbol=" + Uri.EscapeDataString(normalizedSymbol) + "\n" + json;
        string response;
        try
        {
            response = await eaClient.SendRequestAsync(request, PushTimeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "SuperEa 配置发送到 EA 失败，用户={UserName}，品种={Symbol}", owner, normalizedSymbol);
            return new SuperEaPushResultDto(false, "发送失败：" + exception.Message, null);
        }

        if (string.IsNullOrWhiteSpace(response))
        {
            return new SuperEaPushResultDto(
                false,
                "EA 返回空应答：当前 EA 版本可能尚未支持 " + SetConfigRoute + " 路由。可改用「导出 JSON」放入 MQL5\\Libraries\\SuperEa 后重启 EA，或按迁移说明为 EA/DLL 增加该路由后再发送。",
                response);
        }

        bool accepted = false;
        try
        {
            JObject parsed = JObject.Parse(response);
            JToken? successToken = parsed["Success"];
            if (successToken != null && successToken.Type == JTokenType.Boolean)
            {
                accepted = successToken.Value<bool>();
            }
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "EA 对 SuperEa 配置的应答不是合法 JSON，用户={UserName}，品种={Symbol}", owner, normalizedSymbol);
        }

        if (accepted)
        {
            return new SuperEaPushResultDto(true, "配置已发送到 EA 并被接受。", response);
        }

        return new SuperEaPushResultDto(
            false,
            "EA 未确认接受配置（可能尚未支持 " + SetConfigRoute + " 路由）。可改用「导出 JSON」放入 MQL5\\Libraries\\SuperEa 后重启 EA。",
            response);
    }

    /// <summary>把一条已由白名单构造好的命令文本经 WebSocket 发送给 EA 并返回其应答：用于手动买入/卖出、全部平仓、挂单、统一止盈与画线获取等复刻 WinForm 窗体的即时命令；这些命令没有配置下发的 {"Success":true} 确认约定，收到非空应答即视为已送达，EA 的原始应答一并返回供页面展示。</summary>
    /// <param name="owner">发起命令的已认证用户名；仅用于日志定位。</param>
    /// <param name="requestText">完整请求文本（路由或路由加问号加参数），由 SuperEaCommands 白名单构造。</param>
    /// <param name="cancellationToken">取消发送的标记。</param>
    /// <returns>发送结果：是否收到 EA 应答、中文说明与 EA 原始应答。</returns>
    public async Task<SuperEaPushResultDto> SendCommandAsync(
        string owner,
        string requestText,
        CancellationToken cancellationToken)
    {
        string response;
        try
        {
            response = await eaClient.SendRequestAsync(requestText, PushTimeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "SuperEa 命令发送到 EA 失败，用户={UserName}，命令={Request}", owner, requestText);
            return new SuperEaPushResultDto(false, "发送失败：" + exception.Message, null);
        }

        if (string.IsNullOrWhiteSpace(response))
        {
            return new SuperEaPushResultDto(
                false,
                "EA 返回空应答：EA 可能未运行、未连接，或当前 EA 版本尚未支持该命令路由。",
                response);
        }

        return new SuperEaPushResultDto(true, "命令已发送到 EA。", response);
    }

    /// <summary>把一条已由白名单构造好的批量止盈止损请求经 WebSocket 发送给 EA 并解析其结构化应答：EA 逐笔修改指定品种、指定方向的全部持仓后以 JSON 返回匹配、成功与失败笔数，本方法据此组装中文反馈；EA 返回空应答时提示当前 EA 版本可能尚未支持该路由（需要为 EA 增加 /api/SetBatchTpSl 并重新编译）。</summary>
    /// <param name="owner">发起操作的已认证用户名；仅用于日志定位。</param>
    /// <param name="requestText">完整请求文本（批量止盈止损路由加问号加 JSON 参数），由 SuperEaCommands 白名单构造。</param>
    /// <param name="cancellationToken">取消发送的标记。</param>
    /// <returns>发送结果：EA 是否全部修改成功、含笔数统计的中文说明与 EA 原始应答。</returns>
    public async Task<SuperEaPushResultDto> SendBatchTpSlAsync(
        string owner,
        string requestText,
        CancellationToken cancellationToken)
    {
        string response;
        try
        {
            response = await eaClient.SendRequestAsync(requestText, PushTimeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "SuperEa 批量止盈止损发送到 EA 失败，用户={UserName}，请求={Request}", owner, requestText);
            return new SuperEaPushResultDto(false, "发送失败：" + exception.Message, null);
        }

        if (string.IsNullOrWhiteSpace(response))
        {
            return new SuperEaPushResultDto(
                false,
                "EA 返回空应答：当前 EA 版本可能尚未支持 " + SuperEaCommands.BatchTpSlRoute + " 路由，需要为 EA 增加该路由并重新编译 SuperEa.mq5 后才能使用批量设置。",
                response);
        }

        try
        {
            JObject parsed = JObject.Parse(response);
            JToken? successToken = parsed["Success"];
            bool success = successToken != null
                && successToken.Type == JTokenType.Boolean
                && successToken.Value<bool>();
            int matched = ReadBatchCount(parsed, "Matched");
            int modified = ReadBatchCount(parsed, "Modified");
            int failed = ReadBatchCount(parsed, "Failed");
            string detail = "";
            JToken? messageToken = parsed["Message"];
            if (messageToken != null && messageToken.Type == JTokenType.String)
            {
                detail = messageToken.Value<string>() ?? "";
            }

            string summary = $"EA 已处理：匹配 {matched} 笔，成功修改 {modified} 笔，失败 {failed} 笔。";
            if (detail.Length > 0)
            {
                summary += " " + detail;
            }

            return new SuperEaPushResultDto(success, summary, response);
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "EA 对批量止盈止损的应答不是合法 JSON，用户={UserName}", owner);
            return new SuperEaPushResultDto(true, "命令已发送到 EA。", response);
        }
    }

    /// <summary>从 EA 的批量止盈止损应答 JSON 中读取一个整数统计字段；缺失或不是整数时为 0。</summary>
    /// <param name="parsed">EA 应答的 JSON 对象。</param>
    /// <param name="name">统计字段名（Matched、Modified 或 Failed）。</param>
    /// <returns>字段整数值；缺失时为 0。</returns>
    private static int ReadBatchCount(JObject parsed, string name)
    {
        JToken? token = parsed[name];
        if (token != null && token.Type == JTokenType.Integer)
        {
            return token.Value<int>();
        }

        return 0;
    }

    /// <summary>按用户与品种读取配置头记录及其全部策略行。</summary>
    /// <param name="owner">配置所属的已认证用户名。</param>
    /// <param name="symbol">已规范化的交易品种。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>头记录；不存在时为 null。</returns>
    private async Task<SuperEaStrategyConfig?> LoadHeaderAsync(
        string owner,
        string symbol,
        CancellationToken cancellationToken)
    {
        return await database.SuperEaStrategyConfigs
            .Include(item => item.Entries)
            .FirstOrDefaultAsync(
                item => item.UserName == owner && item.Symbol == symbol,
                cancellationToken);
    }

    /// <summary>生成与 WinForm 初始状态一致的默认配置：一条策略（已启用、无条件启用），止损 800 点、止盈 1500 点。</summary>
    /// <returns>默认配置。</returns>
    private static StrategySummary CreateDefaultSummary()
    {
        var summary = new StrategySummary();
        var strategy = new Strategy
        {
            Id = NewStrategyId()
        };
        summary.Strategies.Add(strategy);
        return summary;
    }

    /// <summary>生成一个新的策略编号：以毫秒时间戳为主体拼接随机尾数，量级与雪花编号相近且为正数。</summary>
    /// <returns>新的策略编号。</returns>
    private static long NewStrategyId()
    {
        long milliseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long tail = Random.Shared.Next(0, 1024);
        return milliseconds * 1024 + tail;
    }

    /// <summary>规范化品种文本：去首尾空白；为空或超过 64 个字符时视为参数错误。</summary>
    /// <param name="symbol">页面提交的交易品种。</param>
    /// <returns>规范化后的品种。</returns>
    /// <exception cref="ArgumentException">品种为空或过长时抛出。</exception>
    private static string NormalizeSymbol(string? symbol)
    {
        string normalized = (symbol ?? "").Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("请填写交易品种。");
        }

        if (normalized.Length > 64)
        {
            throw new ArgumentException("交易品种不能超过 64 个字符。");
        }

        return normalized;
    }

    /// <summary>按 WinForm 版的口径校验配置：止损不得为负，百分比仓位不得大于 10，策略名称长度受限。</summary>
    /// <param name="config">待保存的完整配置。</param>
    /// <exception cref="ArgumentException">配置为空或任一字段不合法时抛出。</exception>
    private static void Validate(StrategySummary? config)
    {
        if (config == null)
        {
            throw new ArgumentException("配置内容为空。");
        }

        if (config.StopLossPoint < 0)
        {
            throw new ArgumentException("止损不能小于0。");
        }

        ValidatePositionSet(config.PositionSet, "全局仓位设置");
        foreach (Strategy strategy in config.Strategies)
        {
            if ((strategy.StrategyName ?? "").Length > 200)
            {
                throw new ArgumentException("策略名称不能超过 200 个字符。");
            }

            ValidatePositionSet(strategy.PositionSet, "策略仓位设置");
        }
    }

    /// <summary>校验一处仓位设置：百分比模式下百分比值不得大于 10，与 WinForm 的 PositionsSet 校验一致。</summary>
    /// <param name="positionSet">待校验的仓位设置。</param>
    /// <param name="scope">出错信息中标注的设置范围。</param>
    /// <exception cref="ArgumentException">百分比值大于 10 时抛出。</exception>
    private static void ValidatePositionSet(PositionSetEntity? positionSet, string scope)
    {
        if (positionSet == null)
        {
            return;
        }

        if (positionSet.IsPercentage && positionSet.PercentageValue > 10)
        {
            throw new ArgumentException(scope + "：固定百分比不能大于10。");
        }
    }

    /// <summary>把完整配置的全局字段写入头记录。</summary>
    /// <param name="header">待写入的头记录。</param>
    /// <param name="config">完整配置。</param>
    private static void ApplyHeader(SuperEaStrategyConfig header, StrategySummary config)
    {
        header.StopLossPoint = config.StopLossPoint;
        header.ProfitPoint = config.ProfitPoint;
        PositionSetEntity positionSet = config.PositionSet ?? new PositionSetEntity();
        header.PositionIsFixedPosition = positionSet.IsFixedPosition;
        header.PositionIsPercentage = positionSet.IsPercentage;
        header.PositionFixedValue = positionSet.FixedPositionValue;
        header.PositionPercentageValue = positionSet.PercentageValue;
        AddPositionAgainstTrendModel addAgainst = config.AddPositionAgainstTrend ?? new AddPositionAgainstTrendModel();
        header.AddAgainstTrendIsActive = addAgainst.IsActive;
        header.AddAgainstTrendInterval = addAgainst.AddPositionInterval;
        header.AddAgainstTrendMaxCount = addAgainst.MaxAddPositionCount;
        header.AddAgainstTrendStartPoint = addAgainst.StartPoint;
    }

    /// <summary>把一条策略拆为策略行：标量字段逐列写入，五组条件序列化为与配置文件同形的 JSON 列。</summary>
    /// <param name="strategy">待拆分的策略。</param>
    /// <param name="sortOrder">策略在列表中的顺序。</param>
    /// <returns>策略行。</returns>
    private static SuperEaStrategyEntry SplitStrategy(Strategy strategy, int sortOrder)
    {
        if (strategy.Id == 0)
        {
            strategy.Id = NewStrategyId();
        }

        if (strategy.CreateTime == DateTime.MinValue)
        {
            strategy.CreateTime = DateTime.Now;
        }

        PositionSetEntity positionSet = strategy.PositionSet ?? new PositionSetEntity();
        AddPositionAgainstTrendModel addAgainst = strategy.PositionAgainstTrend ?? new AddPositionAgainstTrendModel();
        var entry = new SuperEaStrategyEntry
        {
            StrategyId = strategy.Id,
            SortOrder = sortOrder,
            StrategyName = strategy.StrategyName ?? "",
            IsActive = strategy.IsActive,
            CloseReverseOrder = strategy.CloseReverseOrder,
            OrderType = (int)strategy.OrderType,
            IsCloseBuy = strategy.IsCloseBuy,
            IsCloseSell = strategy.IsCloseSell,
            TradeFrequency = (int)strategy.TradeFrequency,
            CreateTime = strategy.CreateTime,
            PositionIsFixedPosition = positionSet.IsFixedPosition,
            PositionIsPercentage = positionSet.IsPercentage,
            PositionFixedValue = positionSet.FixedPositionValue,
            PositionPercentageValue = positionSet.PercentageValue,
            AddAgainstTrendIsActive = addAgainst.IsActive,
            AddAgainstTrendInterval = addAgainst.AddPositionInterval,
            AddAgainstTrendMaxCount = addAgainst.MaxAddPositionCount,
            AddAgainstTrendStartPoint = addAgainst.StartPoint,
            RsiBreakJson = SuperEaConfigJson.SerializeValue(strategy.RsiBreakEntity ?? Array.Empty<RsiBreakEntity>()),
            MaArrangeJson = SuperEaConfigJson.SerializeValue(strategy.MaArrangeEntity ?? new List<MaArrangeEntity>()),
            MaCrossJson = SuperEaConfigJson.SerializeValue(strategy.MaCrossEntity ?? new List<MaCrossEntity>()),
            MacdZeroJson = SuperEaConfigJson.SerializeValue(strategy.MacdZeroEntities ?? new List<MacdZeroEntity>()),
            MacdCrossJson = SuperEaConfigJson.SerializeValue(strategy.MacdCrossEntities ?? new List<MacdCrossEnttiy>()),
            LineJson = SuperEaConfigJson.SerializeValue(strategy.LineEntity ?? new LineEntity())
        };
        return entry;
    }

    /// <summary>把头记录与策略行组装回完整配置：策略行按保存顺序还原，五组条件由 JSON 列读回。</summary>
    /// <param name="header">配置头记录（含策略行）。</param>
    /// <returns>完整配置。</returns>
    private static StrategySummary Assemble(SuperEaStrategyConfig header)
    {
        var summary = new StrategySummary
        {
            StopLossPoint = header.StopLossPoint,
            ProfitPoint = header.ProfitPoint,
            PositionSet = new PositionSetEntity
            {
                IsFixedPosition = header.PositionIsFixedPosition,
                IsPercentage = header.PositionIsPercentage,
                FixedPositionValue = header.PositionFixedValue,
                PercentageValue = header.PositionPercentageValue
            },
            AddPositionAgainstTrend = new AddPositionAgainstTrendModel
            {
                IsActive = header.AddAgainstTrendIsActive,
                AddPositionInterval = header.AddAgainstTrendInterval,
                MaxAddPositionCount = header.AddAgainstTrendMaxCount,
                StartPoint = header.AddAgainstTrendStartPoint
            }
        };
        List<SuperEaStrategyEntry> entries = header.Entries
            .OrderBy(item => item.SortOrder)
            .ToList();
        foreach (SuperEaStrategyEntry entry in entries)
        {
            summary.Strategies.Add(AssembleStrategy(entry));
        }

        return summary;
    }

    /// <summary>把一条策略行组装回策略对象。</summary>
    /// <param name="entry">策略行。</param>
    /// <returns>策略对象。</returns>
    private static Strategy AssembleStrategy(SuperEaStrategyEntry entry)
    {
        var strategy = new Strategy
        {
            Id = entry.StrategyId,
            StrategyName = entry.StrategyName,
            IsActive = entry.IsActive,
            CloseReverseOrder = entry.CloseReverseOrder,
            OrderType = (SuperEaOrderType)entry.OrderType,
            IsCloseBuy = entry.IsCloseBuy,
            IsCloseSell = entry.IsCloseSell,
            TradeFrequency = (SuperEaTradeFrequency)entry.TradeFrequency,
            CreateTime = entry.CreateTime,
            PositionSet = new PositionSetEntity
            {
                IsFixedPosition = entry.PositionIsFixedPosition,
                IsPercentage = entry.PositionIsPercentage,
                FixedPositionValue = entry.PositionFixedValue,
                PercentageValue = entry.PositionPercentageValue
            },
            PositionAgainstTrend = new AddPositionAgainstTrendModel
            {
                IsActive = entry.AddAgainstTrendIsActive,
                AddPositionInterval = entry.AddAgainstTrendInterval,
                MaxAddPositionCount = entry.AddAgainstTrendMaxCount,
                StartPoint = entry.AddAgainstTrendStartPoint
            }
        };
        List<RsiBreakEntity> rsiBreak = SuperEaConfigJson.DeserializeList<RsiBreakEntity>(entry.RsiBreakJson);
        if (rsiBreak.Count > 0)
        {
            strategy.RsiBreakEntity = rsiBreak.ToArray();
        }

        strategy.MaArrangeEntity = SuperEaConfigJson.DeserializeList<MaArrangeEntity>(entry.MaArrangeJson);
        strategy.MaCrossEntity = SuperEaConfigJson.DeserializeList<MaCrossEntity>(entry.MaCrossJson);
        strategy.MacdZeroEntities = SuperEaConfigJson.DeserializeList<MacdZeroEntity>(entry.MacdZeroJson);
        strategy.MacdCrossEntities = SuperEaConfigJson.DeserializeList<MacdCrossEnttiy>(entry.MacdCrossJson);
        strategy.LineEntity = SuperEaConfigJson.DeserializeValue<LineEntity>(entry.LineJson) ?? new LineEntity();
        return strategy;
    }
}

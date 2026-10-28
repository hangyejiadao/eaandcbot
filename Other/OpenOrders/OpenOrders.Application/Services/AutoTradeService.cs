using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.AutoTrade;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using TickerQ.Utilities;
using TickerQ.Utilities.Entities;
using TickerQ.Utilities.Interfaces;

namespace OpenOrders.Application.Services;

/// <summary>管理大模型自动交易配置：参数校验、按用户隔离的增删改查，并把启用状态同步为 TickerQ Cron 调度记录。</summary>
/// <param name="database">自动交易配置、绑定项与运行记录数据库。</param>
/// <param name="strategies">校验开仓附带交易策略的服务。</param>
/// <param name="scheduler">保存后唤醒的 TickerQ 调度器。</param>
/// <param name="clock">UTC 时钟。</param>
/// <param name="logger">配置管理诊断日志。</param>
public sealed class AutoTradeService(
    OpenOrdersDbContext database,
    TradingStrategyService strategies,
    ITickerQHostScheduler scheduler,
    TimeProvider clock,
    ILogger<AutoTradeService> logger)
{
    /// <summary>在 TickerQ 中注册的自动交易执行函数名。</summary>
    public const string FunctionName = nameof(AutoTradeJobs);

    /// <summary>读取当前用户的全部自动交易配置，附带绑定项名称与策略名称。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>按名称排序的配置列表。</returns>
    public async Task<IReadOnlyList<AutoTradeConfigDto>> ListAsync(string owner, CancellationToken cancellationToken)
    {
        List<AutoTradeConfig> configs = await database.AutoTradeConfigs
            .AsNoTracking()
            .Where(item => item.UserName == owner)
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
        Dictionary<int, string> names = await LoadBindingNamesAsync(owner, cancellationToken);
        Dictionary<int, string> strategyNames = await LoadStrategyNamesAsync(owner, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        return configs.Select(item => Map(item, names, strategyNames, now)).ToArray();
    }

    /// <summary>读取配置表单所需的候选项：本人的提供商（含模型）、已启用 Skill 与已启用交易策略。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>表单候选项集合。</returns>
    public async Task<AutoTradeOptionsDto> GetOptionsAsync(string owner, CancellationToken cancellationToken)
    {
        List<AiConfiguration> providers = await database.AiConfigurations
            .AsNoTracking()
            .Include(item => item.ProviderModels)
            .Where(item => item.UserName == owner && item.Kind == "provider")
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
        List<AiConfiguration> skills = await database.AiConfigurations
            .AsNoTracking()
            .Where(item => item.UserName == owner && item.Kind == "skill" && item.Enabled)
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
        IReadOnlyList<TradingStrategy> enabledStrategies = await strategies.ListAsync(owner, true, cancellationToken);
        return new AutoTradeOptionsDto
        {
            Providers = providers.Select(item => new AutoTradeProviderOptionDto
            {
                Id = item.Id,
                Name = item.Name,
                DefaultModel = item.Model,
                Models = item.ProviderModels.Select(model => model.Name).ToArray()
            }).ToArray(),
            Skills = skills.Select(item => new AutoTradeNamedOptionDto(item.Id, item.Name)).ToArray(),
            Strategies = enabledStrategies.Select(item => new AutoTradeNamedOptionDto(item.Id, item.Name)).ToArray()
        };
    }

    /// <summary>新增一条自动交易配置；启用时同时写入 Cron 调度记录。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="input">表单提交的配置内容。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存后的配置实体。</returns>
    /// <exception cref="ArgumentException">名称、绑定项或数值参数不合法时抛出，消息为中文原因。</exception>
    public async Task<AutoTradeConfig> CreateAsync(
        string owner,
        AutoTradeConfigInputDto input,
        CancellationToken cancellationToken)
    {
        ValidatedInput valid = await ValidateAsync(owner, null, input, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var config = new AutoTradeConfig
        {
            UserName = owner,
            TickerId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now
        };
        Apply(config, valid);
        database.AutoTradeConfigs.Add(config);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await SyncTickerAsync(config, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        WakeScheduler(config.TickerId);
        return config;
    }

    /// <summary>修改当前用户的一条自动交易配置，并按新的启用状态与周期重建调度记录。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="id">配置编号。</param>
    /// <param name="input">表单提交的新内容。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>保存后的配置实体；不存在或无权访问时返回空。</returns>
    /// <exception cref="ArgumentException">名称、绑定项或数值参数不合法时抛出，消息为中文原因。</exception>
    public async Task<AutoTradeConfig?> UpdateAsync(
        string owner,
        int id,
        AutoTradeConfigInputDto input,
        CancellationToken cancellationToken)
    {
        AutoTradeConfig? config = await database.AutoTradeConfigs
            .SingleOrDefaultAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (config == null)
        {
            return null;
        }

        ValidatedInput valid = await ValidateAsync(owner, id, input, cancellationToken);
        Apply(config, valid);
        config.AutoPaused = false;
        config.ConsecutiveFailures = 0;
        config.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await SyncTickerAsync(config, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        WakeScheduler(config.TickerId);
        return config;
    }

    /// <summary>删除当前用户的一条自动交易配置及其调度记录；历史运行记录保留。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="id">配置编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>是否删除成功；不存在或无权访问时返回 false。</returns>
    public async Task<bool> DeleteAsync(string owner, int id, CancellationToken cancellationToken)
    {
        AutoTradeConfig? config = await database.AutoTradeConfigs
            .SingleOrDefaultAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (config == null)
        {
            return false;
        }

        CronTickerEntity? ticker = await database.Set<CronTickerEntity>()
            .FindAsync([config.TickerId], cancellationToken);
        if (ticker != null)
        {
            database.Remove(ticker);
        }

        database.AutoTradeConfigs.Remove(config);
        await database.SaveChangesAsync(cancellationToken);
        WakeScheduler(config.TickerId);
        return true;
    }

    /// <summary>人工恢复被自动暂停的配置：清除暂停标记与连续失败计数，调度随即按原周期继续。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="id">配置编号。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>是否恢复成功；不存在或无权访问时返回 false。</returns>
    public async Task<bool> ResumeAsync(string owner, int id, CancellationToken cancellationToken)
    {
        AutoTradeConfig? config = await database.AutoTradeConfigs
            .SingleOrDefaultAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (config == null)
        {
            return false;
        }

        config.AutoPaused = false;
        config.ConsecutiveFailures = 0;
        config.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>分页读取某条配置的运行记录，按开始时间倒序。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="configId">配置编号。</param>
    /// <param name="page">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数，限制在 1 到 100 之间。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>当前页记录与总数。</returns>
    public async Task<AutoTradeRunLogPageDto> ListLogsAsync(
        string owner,
        int configId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        IQueryable<AutoTradeRunLog> query = database.AutoTradeRunLogs
            .AsNoTracking()
            .Where(item => item.UserName == owner && item.ConfigId == configId);
        int total = await query.CountAsync(cancellationToken);
        List<AutoTradeRunLog> items = await query
            .OrderByDescending(item => item.StartedUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        string configName = await database.AutoTradeConfigs
            .AsNoTracking()
            .Where(item => item.Id == configId && item.UserName == owner)
            .Select(item => item.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "";
        return new AutoTradeRunLogPageDto(
            items.Select(item => MapLog(item, configName)).ToArray(),
            total);
    }

    /// <summary>校验并规范化表单输入：名称唯一、绑定项归属与可用性、数值范围、策略可解析。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="excludeId">修改时排除自身编号；新增时为空。</param>
    /// <param name="input">表单提交的配置内容。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>规范化后的配置值。</returns>
    /// <exception cref="ArgumentException">任何一项不合法时抛出，消息为中文原因。</exception>
    private async Task<ValidatedInput> ValidateAsync(
        string owner,
        int? excludeId,
        AutoTradeConfigInputDto input,
        CancellationToken cancellationToken)
    {
        string name = (input.Name ?? "").Trim();
        if (name.Length is < 1 or > 100)
        {
            throw new ArgumentException("配置名称长度需要在 1 到 100 个字符之间。");
        }

        bool duplicated = await database.AutoTradeConfigs.AnyAsync(
            item => item.UserName == owner && item.Name == name && item.Id != excludeId,
            cancellationToken);
        if (duplicated)
        {
            throw new ArgumentException($"已存在同名配置「{name}」，请换一个名称。");
        }

        string symbol = (input.Symbol ?? "").Trim();
        if (symbol.Length is < 1 or > 32)
        {
            throw new ArgumentException("交易品种不能为空且不能超过 32 个字符。");
        }

        AiConfiguration? provider = await database.AiConfigurations
            .AsNoTracking()
            .Include(item => item.ProviderModels)
            .SingleOrDefaultAsync(
                item => item.Id == input.ProviderId && item.UserName == owner && item.Kind == "provider",
                cancellationToken);
        if (provider == null)
        {
            throw new ArgumentException("所选大模型配置不存在，请刷新页面后重新选择。");
        }

        string modelName = (input.ModelName ?? "").Trim();
        if (modelName.Length > 0
            && !string.Equals(modelName, provider.Model, StringComparison.OrdinalIgnoreCase)
            && !provider.ProviderModels.Any(item => string.Equals(item.Name, modelName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("所选模型不属于该大模型配置，请刷新页面后重新选择。");
        }

        AiConfiguration? skill = await database.AiConfigurations
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.Id == input.SkillId && item.UserName == owner && item.Kind == "skill" && item.Enabled,
                cancellationToken);
        if (skill == null)
        {
            throw new ArgumentException("所选 Skill 不存在或已停用，请刷新页面后重新选择。");
        }

        if (AutoTradeMath.ToCronExpression(input.CycleMinutes) == null)
        {
            throw new ArgumentException("运行周期只能选择预设档位（5、15、30、60、120、240、360、720、1440 分钟）。");
        }

        IReadOnlyList<string> timeframes = AutoTradeMath.NormalizeTimeframes(input.Timeframes);
        if (timeframes.Count == 0)
        {
            throw new ArgumentException("K 线数据周期至少选择一个，且只能取 M1、M5、M15、M30、H1、H4、D1、W1。");
        }

        if (input.Lot is <= 0 or > 10)
        {
            throw new ArgumentException("仓位大小（手数）需要在 0 到 10 之间。");
        }

        if (input.StopLossDistance is <= 0 or > 100000)
        {
            throw new ArgumentException("止损距离必须大于 0（价格单位）。");
        }

        if (input.TakeProfitDistance is < 0 or > 100000)
        {
            throw new ArgumentException("止盈距离不能小于 0（价格单位）；0 表示不设置止盈。");
        }

        if (double.IsNaN(input.ConfidenceThreshold) || input.ConfidenceThreshold is < 0 or > 1)
        {
            throw new ArgumentException("置信度阈值需要在 0 到 1 之间。");
        }

        IReadOnlyList<TradingStrategy> selected = await strategies.ResolveSelectionAsync(
            owner,
            input.StrategyIds,
            cancellationToken);
        return new ValidatedInput(
            name,
            input.Enabled,
            symbol,
            input.ProviderId,
            modelName,
            input.SkillId,
            input.CycleMinutes,
            timeframes,
            input.Lot,
            input.StopLossDistance,
            input.TakeProfitDistance,
            input.ConfidenceThreshold,
            selected.Select(item => item.Id).ToArray());
    }

    /// <summary>把规范化后的表单值写入配置实体。</summary>
    /// <param name="config">要更新的配置实体。</param>
    /// <param name="valid">规范化后的配置值。</param>
    private static void Apply(AutoTradeConfig config, ValidatedInput valid)
    {
        config.Name = valid.Name;
        config.Enabled = valid.Enabled;
        config.Symbol = valid.Symbol;
        config.ProviderId = valid.ProviderId;
        config.ModelName = valid.ModelName;
        config.SkillId = valid.SkillId;
        config.CycleMinutes = valid.CycleMinutes;
        config.TimeframesJson = JsonSerializer.Serialize(valid.Timeframes);
        config.Lot = valid.Lot;
        config.StopLossDistance = valid.StopLossDistance;
        config.TakeProfitDistance = valid.TakeProfitDistance;
        config.ConfidenceThreshold = valid.ConfidenceThreshold;
        config.StrategyIdsJson = JsonSerializer.Serialize(valid.StrategyIds);
    }

    /// <summary>按配置的启用状态重建 TickerQ Cron 调度记录，与配置保存在同一次提交中；调用前配置编号必须已生成。</summary>
    /// <param name="config">已经赋值且编号已生成的配置实体。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    private async Task SyncTickerAsync(AutoTradeConfig config, CancellationToken cancellationToken)
    {
        CronTickerEntity? existing = await database.Set<CronTickerEntity>()
            .FindAsync([config.TickerId], cancellationToken);
        if (existing != null)
        {
            database.Remove(existing);
        }

        if (!config.Enabled)
        {
            return;
        }

        string cron = AutoTradeMath.ToCronExpression(config.CycleMinutes)!;
        var request = TickerHelper.CreateTickerRequest(new AutoTradeRequest(config.Id));
        database.Set<CronTickerEntity>().Add(new CronTickerEntity
        {
            Id = config.TickerId,
            Function = FunctionName,
            Description = config.Name,
            Expression = "0 " + cron,
            Request = request,
            Retries = 0,
            RetryIntervals = []
        });
    }

    /// <summary>保存后唤醒调度器立即重新读取调度记录；调度器不可用时只记日志，记录已持久化会在其恢复后生效。</summary>
    /// <param name="tickerId">相关的调度记录编号，仅用于日志。</param>
    private void WakeScheduler(Guid tickerId)
    {
        try
        {
            scheduler.Restart();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            logger.LogError(exception, "自动交易配置已保存，等待调度器恢复，调度编号={TickerId}", tickerId);
        }
    }

    /// <summary>读取当前用户全部提供商与 Skill 配置的名称映射，供列表展示绑定项名称。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>配置编号到名称的映射。</returns>
    private async Task<Dictionary<int, string>> LoadBindingNamesAsync(string owner, CancellationToken cancellationToken)
    {
        return await database.AiConfigurations
            .AsNoTracking()
            .Where(item => item.UserName == owner && (item.Kind == "provider" || item.Kind == "skill"))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
    }

    /// <summary>读取当前用户全部交易策略的名称映射，供列表展示策略名称。</summary>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="cancellationToken">取消请求的标记。</param>
    /// <returns>策略编号到名称的映射。</returns>
    private async Task<Dictionary<int, string>> LoadStrategyNamesAsync(string owner, CancellationToken cancellationToken)
    {
        return await database.TradingStrategies
            .AsNoTracking()
            .Where(item => item.UserName == owner)
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
    }

    /// <summary>把配置实体转换为页面展示模型，解析策略编号并估算下一次触发时间。</summary>
    /// <param name="config">配置实体。</param>
    /// <param name="names">提供商与 Skill 的名称映射。</param>
    /// <param name="strategyNames">交易策略的名称映射。</param>
    /// <param name="nowUtc">当前 UTC 时间，用于估算下一次触发。</param>
    /// <returns>页面展示模型。</returns>
    private static AutoTradeConfigDto Map(
        AutoTradeConfig config,
        IReadOnlyDictionary<int, string> names,
        IReadOnlyDictionary<int, string> strategyNames,
        DateTime nowUtc)
    {
        IReadOnlyList<int> strategyIds = ParseStrategyIds(config.StrategyIdsJson);
        DateTime? nextRun = null;
        if (config.Enabled && !config.AutoPaused)
        {
            string? cron = AutoTradeMath.ToCronExpression(config.CycleMinutes);
            if (cron != null)
            {
                nextRun = AiScheduledTaskService.NextOccurrence(cron, nowUtc);
            }
        }

        return new AutoTradeConfigDto
        {
            Id = config.Id,
            Name = config.Name,
            Enabled = config.Enabled,
            Symbol = config.Symbol,
            ProviderId = config.ProviderId,
            ProviderName = names.GetValueOrDefault(config.ProviderId, ""),
            ModelName = config.ModelName,
            SkillId = config.SkillId,
            SkillName = names.GetValueOrDefault(config.SkillId, ""),
            CycleMinutes = config.CycleMinutes,
            Timeframes = AutoTradeMath.ParseTimeframes(config.TimeframesJson),
            Lot = config.Lot,
            StopLossDistance = config.StopLossDistance,
            TakeProfitDistance = config.TakeProfitDistance,
            ConfidenceThreshold = config.ConfidenceThreshold,
            StrategyIds = strategyIds,
            StrategyNames = strategyIds
                .Select(id => strategyNames.GetValueOrDefault(id, ""))
                .Where(name => name.Length > 0)
                .ToArray(),
            AutoPaused = config.AutoPaused,
            ConsecutiveFailures = config.ConsecutiveFailures,
            LastRunUtc = config.LastRunUtc,
            LastFinishedUtc = config.LastFinishedUtc,
            NextRunUtc = nextRun
        };
    }

    /// <summary>把运行记录实体转换为页面展示模型。</summary>
    /// <param name="log">运行记录实体。</param>
    /// <param name="configName">所属配置名称。</param>
    /// <returns>页面展示模型。</returns>
    private static AutoTradeRunLogDto MapLog(AutoTradeRunLog log, string configName)
    {
        return new AutoTradeRunLogDto
        {
            Id = log.Id,
            ConfigId = log.ConfigId,
            ConfigName = configName,
            StartedUtc = log.StartedUtc,
            FinishedUtc = log.FinishedUtc,
            Outcome = log.Outcome,
            Action = log.Action,
            Confidence = log.Confidence,
            Reason = log.Reason,
            ContextText = log.ContextText,
            ModelOutput = log.ModelOutput,
            RiskNote = log.RiskNote,
            EaRequest = log.EaRequest,
            EaResponse = log.EaResponse,
            TradeOrderRecordId = log.TradeOrderRecordId,
            Error = log.Error
        };
    }

    /// <summary>解析配置中保存的策略编号 JSON 数组；内容损坏时按空列表处理。</summary>
    /// <param name="json">策略编号 JSON 文本。</param>
    /// <returns>策略编号列表。</returns>
    public static IReadOnlyList<int> ParseStrategyIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<int>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>校验通过的配置值集合，在服务内部传递。</summary>
    /// <param name="Name">配置名称。</param>
    /// <param name="Enabled">是否启用调度。</param>
    /// <param name="Symbol">交易品种。</param>
    /// <param name="ProviderId">大模型地址项目编号。</param>
    /// <param name="ModelName">模型名称；为空表示默认模型。</param>
    /// <param name="SkillId">Skill 编号。</param>
    /// <param name="CycleMinutes">运行周期（分钟）。</param>
    /// <param name="Timeframes">K 线数据周期列表（已规范化）。</param>
    /// <param name="Lot">仓位大小（手数）。</param>
    /// <param name="StopLossDistance">止损距离（价格单位）。</param>
    /// <param name="TakeProfitDistance">止盈距离（价格单位）。</param>
    /// <param name="ConfidenceThreshold">置信度阈值。</param>
    /// <param name="StrategyIds">交易策略编号列表。</param>
    private sealed record ValidatedInput(
        string Name,
        bool Enabled,
        string Symbol,
        int ProviderId,
        string ModelName,
        int SkillId,
        int CycleMinutes,
        IReadOnlyList<string> Timeframes,
        decimal Lot,
        decimal StopLossDistance,
        decimal TakeProfitDistance,
        double ConfidenceThreshold,
        IReadOnlyList<int> StrategyIds);
}

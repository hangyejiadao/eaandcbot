using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>管理用户价格提醒的增删查：按用户隔离持久化，校验品种、方向与价格，并限制单个用户的活跃提醒数量。</summary>
/// <param name="database">网站共用的数据库。</param>
/// <param name="logger">记录提醒变更上下文的日志。</param>
public sealed class PriceAlertService(
    OpenOrdersDbContext database,
    ILogger<PriceAlertService> logger)
{
    /// <summary>单个用户允许同时存在的活跃提醒上限，防止误操作刷满监控队列。</summary>
    public const int MaxActiveAlertsPerUser = 50;

    /// <summary>读取当前用户的全部提醒（活跃在前，其后按创建时间倒序），供图表页列表与提醒线渲染。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>提醒的只读投影列表。</returns>
    public async Task<IReadOnlyList<PriceAlertDto>> ListAsync(string owner, CancellationToken cancellationToken)
    {
        List<PriceAlert> alerts = await database.PriceAlerts
            .Where(item => item.UserName == owner)
            .OrderByDescending(item => item.IsActive)
            .ThenByDescending(item => item.CreatedUtc)
            .ToListAsync(cancellationToken);
        return alerts.Select(ToDto).ToArray();
    }

    /// <summary>新建一条价格提醒并立即进入后台监控。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="symbol">被监控的品种名称。</param>
    /// <param name="condition">触发方向，只接受 Above 或 Below（不区分大小写）。</param>
    /// <param name="targetPrice">目标价格，必须为正数。</param>
    /// <param name="note">可选备注，最多 128 个字符。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>新建提醒的只读投影。</returns>
    /// <exception cref="ArgumentException">品种、方向、价格或备注不合法，或活跃提醒数量已达上限时抛出。</exception>
    public async Task<PriceAlertDto> CreateAsync(
        string owner,
        string? symbol,
        string? condition,
        decimal targetPrice,
        string? note,
        CancellationToken cancellationToken)
    {
        string validSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        string validCondition = ValidateCondition(condition);
        if (targetPrice <= 0)
        {
            throw new ArgumentException("提醒价格必须大于 0。");
        }

        string validNote = (note ?? "").Trim();
        if (validNote.Length > 128)
        {
            throw new ArgumentException("备注最多 128 个字符。");
        }

        int activeCount = await database.PriceAlerts
            .CountAsync(item => item.UserName == owner && item.IsActive, cancellationToken);
        if (activeCount >= MaxActiveAlertsPerUser)
        {
            throw new ArgumentException($"活跃提醒已达上限 {MaxActiveAlertsPerUser} 条，请先删除不再需要的提醒。");
        }

        var alert = new PriceAlert
        {
            UserName = owner,
            Symbol = validSymbol,
            Condition = validCondition,
            TargetPrice = targetPrice,
            Note = validNote,
            IsActive = true,
            CreatedUtc = DateTime.UtcNow
        };
        database.PriceAlerts.Add(alert);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "价格提醒已创建，用户={UserName}，品种={Symbol}，方向={Condition}，目标价={TargetPrice}",
            owner,
            validSymbol,
            validCondition,
            targetPrice);
        return ToDto(alert);
    }

    /// <summary>删除当前用户的一条提醒；不存在或不属于该用户时返回 false。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="alertId">待删除提醒的编号。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>实际删除了提醒时为 true。</returns>
    public async Task<bool> DeleteAsync(string owner, int alertId, CancellationToken cancellationToken)
    {
        PriceAlert? alert = await database.PriceAlerts
            .FirstOrDefaultAsync(item => item.Id == alertId && item.UserName == owner, cancellationToken);
        if (alert == null)
        {
            return false;
        }

        database.PriceAlerts.Remove(alert);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "价格提醒已删除，用户={UserName}，提醒={AlertId}，品种={Symbol}",
            owner,
            alertId,
            alert.Symbol);
        return true;
    }

    /// <summary>校验触发方向文本并归一化为 Above 或 Below。</summary>
    /// <param name="condition">外部传入的方向文本。</param>
    /// <returns>归一化后的方向。</returns>
    /// <exception cref="ArgumentException">方向不是 Above 或 Below 时抛出。</exception>
    private static string ValidateCondition(string? condition)
    {
        if (string.Equals(condition, "Above", StringComparison.OrdinalIgnoreCase))
        {
            return "Above";
        }

        if (string.Equals(condition, "Below", StringComparison.OrdinalIgnoreCase))
        {
            return "Below";
        }

        throw new ArgumentException("提醒方向只支持 Above（高于）或 Below（低于）。");
    }

    /// <summary>把提醒实体投影为接口返回的只读数据。</summary>
    /// <param name="alert">提醒实体。</param>
    /// <returns>提醒投影。</returns>
    private static PriceAlertDto ToDto(PriceAlert alert)
    {
        return new PriceAlertDto(
            alert.Id,
            alert.Symbol,
            alert.Condition,
            alert.TargetPrice,
            alert.Note,
            alert.IsActive,
            alert.CreatedUtc,
            alert.TriggeredUtc,
            alert.TriggeredPrice);
    }
}

/// <summary>价格提醒对外返回的只读投影。</summary>
/// <param name="Id">提醒编号。</param>
/// <param name="Symbol">被监控的品种名称。</param>
/// <param name="Condition">触发方向：Above 或 Below。</param>
/// <param name="TargetPrice">目标价格。</param>
/// <param name="Note">用户备注，可为空字符串。</param>
/// <param name="IsActive">是否仍在监控中。</param>
/// <param name="CreatedUtc">创建的 UTC 时间。</param>
/// <param name="TriggeredUtc">触发的 UTC 时间，未触发时为空。</param>
/// <param name="TriggeredPrice">触发时的实际价格，未触发时为空。</param>
public sealed record PriceAlertDto(
    int Id,
    string Symbol,
    string Condition,
    decimal TargetPrice,
    string Note,
    bool IsActive,
    DateTime CreatedUtc,
    DateTime? TriggeredUtc,
    decimal? TriggeredPrice);

/// <summary>价格提醒新建请求体。</summary>
/// <param name="Symbol">被监控的品种名称。</param>
/// <param name="Condition">触发方向：Above 或 Below。</param>
/// <param name="TargetPrice">目标价格。</param>
/// <param name="Note">可选备注。</param>
public sealed record CreatePriceAlertRequest(
    string? Symbol,
    string? Condition,
    decimal TargetPrice,
    string? Note);

/// <summary>价格提醒触发判定：纯函数，供后台监控与单元测试共用。</summary>
public static class PriceAlertEvaluator
{
    /// <summary>判定当前价格是否已经达到提醒的触发条件。</summary>
    /// <param name="condition">触发方向：Above 表示现价大于等于目标价触发，Below 表示现价小于等于目标价触发。</param>
    /// <param name="currentPrice">当前读取到的最新价格。</param>
    /// <param name="targetPrice">提醒的目标价格。</param>
    /// <returns>达到触发条件时为 true；方向未知时为 false。</returns>
    public static bool ShouldTrigger(string condition, decimal currentPrice, decimal targetPrice)
    {
        if (string.Equals(condition, "Above", StringComparison.OrdinalIgnoreCase))
        {
            return currentPrice >= targetPrice;
        }

        if (string.Equals(condition, "Below", StringComparison.OrdinalIgnoreCase))
        {
            return currentPrice <= targetPrice;
        }

        return false;
    }
}

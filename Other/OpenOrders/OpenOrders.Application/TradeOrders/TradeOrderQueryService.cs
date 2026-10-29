using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Domain.Repositories;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.TradeOrders;

/// <summary>通过仓储读取交易记录，并隔离领域实体与外部接口模型。</summary>
/// <param name="repository">交易记录只读仓储。</param>
/// <param name="database">读取记录所关联策略名称快照的数据库上下文。</param>
public sealed class TradeOrderQueryService(
    ITradeOrderRepository repository,
    OpenOrdersDbContext database) : ITradeOrderQueryService
{
    /// <summary>默认每页记录数。</summary>
    public const int DefaultPageSize = 20;

    /// <summary>单次查询允许返回的最大记录数。</summary>
    public const int MaximumPageSize = 100;

    /// <summary>读取指定用户的一页交易记录。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="search">可选的品种或操作筛选文本。</param>
    /// <param name="pageNumber">从 1 开始的请求页码。</param>
    /// <param name="pageSize">请求页大小。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>映射为 DTO 的分页结果。</returns>
    /// <exception cref="ArgumentException">用户名为空时抛出。</exception>
    public async Task<PagedResult<TradeOrderRecordDto>> GetPageAsync(
        string userName,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new ArgumentException("用户名不能为空。", nameof(userName));
        }

        int normalizedPageSize = Math.Clamp(pageSize, 1, MaximumPageSize);
        PagedResult<TradeOrderRecord> page = await repository.GetPageAsync(
            userName.Trim(),
            search,
            Math.Max(1, pageNumber),
            normalizedPageSize,
            cancellationToken);
        IReadOnlyDictionary<long, IReadOnlyList<string>> strategyNames = await LoadStrategyNamesAsync(
            page.Items.Select(item => item.Id).ToArray(),
            cancellationToken);
        IReadOnlyList<TradeOrderRecordDto> items = page.Items
            .Select(record => Map(record, strategyNames.GetValueOrDefault(record.Id, [])))
            .ToArray();
        return new PagedResult<TradeOrderRecordDto>(
            items,
            page.PageNumber,
            page.PageSize,
            page.TotalCount);
    }

    /// <summary>读取指定用户的一笔交易记录详情。</summary>
    /// <param name="userName">已认证的用户名。</param>
    /// <param name="id">交易记录标识。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>交易记录 DTO；不存在或不属于该用户时返回空。</returns>
    /// <exception cref="ArgumentException">用户名为空时抛出。</exception>
    public async Task<TradeOrderRecordDto?> GetAsync(
        string userName,
        long id,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new ArgumentException("用户名不能为空。", nameof(userName));
        }

        TradeOrderRecord? record = await repository.GetByIdAsync(userName.Trim(), id, cancellationToken);
        if (record == null)
        {
            return null;
        }

        IReadOnlyDictionary<long, IReadOnlyList<string>> strategyNames = await LoadStrategyNamesAsync(
            [record.Id],
            cancellationToken);
        return Map(record, strategyNames.GetValueOrDefault(record.Id, []));
    }

    /// <summary>批量读取多笔交易记录所关联的策略名称快照，按记录编号分组并保持选择顺序。</summary>
    /// <param name="recordIds">需要读取策略名称的交易记录编号。</param>
    /// <param name="cancellationToken">取消查询的标记。</param>
    /// <returns>以交易记录编号为键的策略名称列表。</returns>
    private async Task<IReadOnlyDictionary<long, IReadOnlyList<string>>> LoadStrategyNamesAsync(
        IReadOnlyList<long> recordIds,
        CancellationToken cancellationToken)
    {
        if (recordIds.Count == 0)
        {
            return new Dictionary<long, IReadOnlyList<string>>();
        }

        List<TradeOrderRecordStrategy> links = await database.TradeOrderRecordStrategies
            .AsNoTracking()
            .Where(item => recordIds.Contains(item.TradeOrderRecordId))
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        return links
            .GroupBy(item => item.TradeOrderRecordId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(item => item.StrategyName).ToArray());
    }

    /// <summary>将交易记录实体映射为稳定的应用层 DTO。</summary>
    /// <param name="record">待映射的领域实体。</param>
    /// <param name="strategyNames">该记录所关联的策略名称快照。</param>
    /// <returns>不包含持久化行为的交易记录视图。</returns>
    private static TradeOrderRecordDto Map(TradeOrderRecord record, IReadOnlyList<string> strategyNames)
    {
        return new TradeOrderRecordDto
        {
            Id = record.Id,
            UserName = record.UserName,
            CreatedUtc = record.CreatedUtc,
            Operation = record.Operation,
            Symbol = record.Symbol,
            Lot = record.Lot,
            StopLossPrice = record.StopLossPrice,
            PendingPrice = record.PendingPrice,
            ProfitPoint = record.ProfitPoint,
            TakeProfitPrice = record.TakeProfitPrice,
            Reason = record.Reason,
            News = record.News,
            ChartInterval = record.ChartInterval,
            StudiesJson = record.StudiesJson,
            StrategyNames = strategyNames,
            EaRequest = record.EaRequest,
            EaResponse = record.EaResponse,
            ScreenshotPath = record.ScreenshotPath,
            ScreenshotUrl = record.ScreenshotUrl,
            ReviewNotes = record.ReviewNotes,
            ChartScreenshotPathsJson = record.ChartScreenshotPathsJson,
            ChartScreenshotUrlsJson = record.ChartScreenshotUrlsJson
        };
    }
}

using OpenOrders.Domain.Common;
using OpenOrders.Domain.Entities;
using OpenOrders.Domain.Repositories;

namespace OpenOrders.Application.TradeOrders;

/// <summary>通过仓储读取交易记录，并隔离领域实体与外部接口模型。</summary>
/// <param name="repository">交易记录只读仓储。</param>
public sealed class TradeOrderQueryService(ITradeOrderRepository repository) : ITradeOrderQueryService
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
        IReadOnlyList<TradeOrderRecordDto> items = page.Items.Select(Map).ToArray();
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
        return record == null ? null : Map(record);
    }

    /// <summary>将交易记录实体映射为稳定的应用层 DTO。</summary>
    /// <param name="record">待映射的领域实体。</param>
    /// <returns>不包含持久化行为的交易记录视图。</returns>
    private static TradeOrderRecordDto Map(TradeOrderRecord record)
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
            Reason = record.Reason,
            News = record.News,
            ChartInterval = record.ChartInterval,
            StudiesJson = record.StudiesJson,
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

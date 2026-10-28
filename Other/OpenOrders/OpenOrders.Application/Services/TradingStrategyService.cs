using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.TradingStrategies;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>校验并保存用户的交易策略，并负责开仓时把所选策略编号解析为可落库的策略快照来源。</summary>
/// <param name="database">保存策略与订单策略关联的数据库上下文。</param>
/// <param name="clock">提供 UTC 当前时间的时间源。</param>
public sealed class TradingStrategyService(
    OpenOrdersDbContext database,
    TimeProvider clock)
{
    /// <summary>读取指定用户的全部策略，按名称排序。</summary>
    /// <param name="owner">策略所属的已认证用户名。</param>
    /// <param name="enabledOnly">为 true 时只返回已启用策略，供开仓页选择。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>该用户的策略列表。</returns>
    public async Task<IReadOnlyList<TradingStrategy>> ListAsync(
        string owner,
        bool enabledOnly,
        CancellationToken cancellationToken)
    {
        IQueryable<TradingStrategy> query = database.TradingStrategies
            .Where(item => item.UserName == owner);
        if (enabledOnly)
        {
            query = query.Where(item => item.Enabled);
        }

        return await query
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
    }

    /// <summary>新增一条策略。</summary>
    /// <param name="owner">策略所属的已认证用户名。</param>
    /// <param name="input">表单提交的策略内容。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>已保存的新策略。</returns>
    /// <exception cref="ArgumentException">名称为空、过长、与已有策略重名，或说明过长时抛出。</exception>
    public async Task<TradingStrategy> CreateAsync(
        string owner,
        TradingStrategyInputDto input,
        CancellationToken cancellationToken)
    {
        await ValidateAsync(owner, 0, input, cancellationToken);
        DateTime now = clock.GetUtcNow().UtcDateTime;
        var strategy = new TradingStrategy
        {
            UserName = owner,
            CreatedUtc = now,
            UpdatedUtc = now
        };
        Apply(strategy, input);
        database.TradingStrategies.Add(strategy);
        await database.SaveChangesAsync(cancellationToken);
        return strategy;
    }

    /// <summary>修改当前用户的一条策略；策略不存在或无权访问时返回 null。</summary>
    /// <param name="owner">策略所属的已认证用户名。</param>
    /// <param name="id">策略编号。</param>
    /// <param name="input">表单提交的新内容。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>已保存的策略；不存在时为 null。</returns>
    /// <exception cref="ArgumentException">名称为空、过长、与已有策略重名，或说明过长时抛出。</exception>
    public async Task<TradingStrategy?> UpdateAsync(
        string owner,
        int id,
        TradingStrategyInputDto input,
        CancellationToken cancellationToken)
    {
        TradingStrategy? strategy = await database.TradingStrategies
            .FirstOrDefaultAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (strategy == null)
        {
            return null;
        }

        await ValidateAsync(owner, id, input, cancellationToken);
        Apply(strategy, input);
        strategy.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await database.SaveChangesAsync(cancellationToken);
        return strategy;
    }

    /// <summary>删除当前用户的一条策略；历史订单记录保存的是名称快照，删除不影响复盘展示。</summary>
    /// <param name="owner">策略所属的已认证用户名。</param>
    /// <param name="id">策略编号。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>实际删除了策略时为 true。</returns>
    public async Task<bool> DeleteAsync(
        string owner,
        int id,
        CancellationToken cancellationToken)
    {
        TradingStrategy? strategy = await database.TradingStrategies
            .FirstOrDefaultAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (strategy == null)
        {
            return false;
        }

        database.TradingStrategies.Remove(strategy);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>把开仓请求中的策略编号解析为当前用户已启用的策略实体，保持请求给定的顺序并去重。</summary>
    /// <param name="owner">下单的已认证用户名。</param>
    /// <param name="strategyIds">页面选中的策略编号，可为空集合。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>按选择顺序排列的策略实体，至少一条。</returns>
    /// <exception cref="ArgumentException">未选择任何策略，或所选策略不存在、已停用、不属于当前用户时抛出。</exception>
    public async Task<IReadOnlyList<TradingStrategy>> ResolveSelectionAsync(
        string owner,
        IReadOnlyList<int>? strategyIds,
        CancellationToken cancellationToken)
    {
        List<int> ids = (strategyIds ?? [])
            .Where(id => id > 0)
            .Distinct()
            .ToList();
        if (ids.Count == 0)
        {
            throw new ArgumentException("请至少选择一个策略。");
        }

        List<TradingStrategy> strategies = await database.TradingStrategies
            .Where(item => item.UserName == owner && item.Enabled && ids.Contains(item.Id))
            .ToListAsync(cancellationToken);
        if (strategies.Count != ids.Count)
        {
            throw new ArgumentException("所选策略不存在或已停用，请刷新页面后重新选择。");
        }

        Dictionary<int, TradingStrategy> byId = strategies.ToDictionary(item => item.Id);
        return ids.Select(id => byId[id]).ToArray();
    }

    /// <summary>把已校验的表单内容写入策略实体。</summary>
    /// <param name="strategy">待写入的策略实体。</param>
    /// <param name="input">表单内容。</param>
    private static void Apply(TradingStrategy strategy, TradingStrategyInputDto input)
    {
        strategy.Name = input.Name.Trim();
        strategy.Description = (input.Description ?? "").Trim();
        strategy.Enabled = input.Enabled;
    }

    /// <summary>校验表单内容：名称必填且同一用户名下不重名，说明长度受限。</summary>
    /// <param name="owner">策略所属的已认证用户名。</param>
    /// <param name="currentId">正在修改的策略编号；新增时为 0。</param>
    /// <param name="input">表单内容。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>校验任务。</returns>
    /// <exception cref="ArgumentException">名称或说明不合法，或名称已被占用时抛出。</exception>
    private async Task ValidateAsync(
        string owner,
        int currentId,
        TradingStrategyInputDto input,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            throw new ArgumentException("请填写策略名称。");
        }

        if (input.Name.Trim().Length > 100)
        {
            throw new ArgumentException("策略名称不能超过 100 个字符。");
        }

        if ((input.Description ?? "").Trim().Length > 1000)
        {
            throw new ArgumentException("策略说明不能超过 1000 个字符。");
        }

        string name = input.Name.Trim();
        bool nameTaken = await database.TradingStrategies
            .AnyAsync(
                item => item.UserName == owner && item.Name == name && item.Id != currentId,
                cancellationToken);
        if (nameTaken)
        {
            throw new ArgumentException($"策略名称「{name}」已存在，请换一个名称。");
        }
    }
}

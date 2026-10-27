using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>管理用户在行情分析页收藏的交易品种：按用户隔离持久化，增删幂等，返回最新完整列表。</summary>
/// <param name="database">网站共用的数据库。</param>
/// <param name="logger">记录收藏变更上下文的日志。</param>
public sealed class UserSymbolFavoriteService(
    OpenOrdersDbContext database,
    ILogger<UserSymbolFavoriteService> logger)
{
    /// <summary>读取当前用户的全部收藏品种，按收藏时间先后返回。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>收藏的品种名称列表。</returns>
    public async Task<IReadOnlyList<string>> ListAsync(string owner, CancellationToken cancellationToken)
    {
        List<UserSymbolFavorite> favorites = await LoadFavoritesAsync(owner, cancellationToken);
        return favorites.Select(item => item.Symbol).ToArray();
    }

    /// <summary>收藏一个品种；已收藏时直接返回现有列表，不重复写入。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="symbol">待收藏的品种名称。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>变更后的完整收藏列表。</returns>
    /// <exception cref="ArgumentException">品种为空或过长时抛出。</exception>
    public async Task<IReadOnlyList<string>> AddAsync(string owner, string symbol, CancellationToken cancellationToken)
    {
        string validSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        List<UserSymbolFavorite> favorites = await LoadFavoritesAsync(owner, cancellationToken);
        bool exists = favorites.Any(item => string.Equals(item.Symbol, validSymbol, StringComparison.OrdinalIgnoreCase));
        if (exists)
        {
            return favorites.Select(item => item.Symbol).ToArray();
        }

        var favorite = new UserSymbolFavorite
        {
            UserName = owner,
            Symbol = validSymbol,
            CreatedUtc = DateTime.UtcNow
        };
        database.UserSymbolFavorites.Add(favorite);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "行情品种已收藏，用户={UserName}，品种={Symbol}",
            owner,
            validSymbol);
        favorites.Add(favorite);
        return favorites.Select(item => item.Symbol).ToArray();
    }

    /// <summary>取消收藏一个品种；未收藏时直接返回现有列表。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="symbol">待取消收藏的品种名称。</param>
    /// <param name="cancellationToken">本次写入取消标记。</param>
    /// <returns>变更后的完整收藏列表。</returns>
    /// <exception cref="ArgumentException">品种为空或过长时抛出。</exception>
    public async Task<IReadOnlyList<string>> RemoveAsync(string owner, string symbol, CancellationToken cancellationToken)
    {
        string validSymbol = Mt5TradeManagementService.ValidateSymbol(symbol);
        List<UserSymbolFavorite> favorites = await LoadFavoritesAsync(owner, cancellationToken);
        UserSymbolFavorite? existing = favorites.FirstOrDefault(
            item => string.Equals(item.Symbol, validSymbol, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            return favorites.Select(item => item.Symbol).ToArray();
        }

        database.UserSymbolFavorites.Remove(existing);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "行情品种已取消收藏，用户={UserName}，品种={Symbol}",
            owner,
            validSymbol);
        favorites.Remove(existing);
        return favorites.Select(item => item.Symbol).ToArray();
    }

    /// <summary>读取当前用户的全部收藏记录，按收藏时间与品种名排序。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="cancellationToken">本次读取取消标记。</param>
    /// <returns>收藏记录列表。</returns>
    private async Task<List<UserSymbolFavorite>> LoadFavoritesAsync(string owner, CancellationToken cancellationToken)
    {
        return await database.UserSymbolFavorites
            .Where(item => item.UserName == owner)
            .OrderBy(item => item.CreatedUtc)
            .ThenBy(item => item.Symbol)
            .ToListAsync(cancellationToken);
    }
}

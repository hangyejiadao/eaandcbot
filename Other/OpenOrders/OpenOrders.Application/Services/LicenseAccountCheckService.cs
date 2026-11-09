using Microsoft.EntityFrameworkCore;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>按交易账号执行授权校验的编排服务：从保存了已启用 MT5 MCP 配置的用户中逐个尝试读取当前交易账号，读到后立即向博客按账号校验授权到期时间并刷新本地缓存。</summary>
/// <param name="database">读取 MCP 配置归属的数据库。</param>
/// <param name="tradeManagement">经 MT5 MCP 读取交易账号的服务。</param>
/// <param name="licenseSettings">按账号刷新授权校验并落库的服务。</param>
/// <param name="logger">记录每轮校验上下文的日志。</param>
public sealed class LicenseAccountCheckService(
    OpenOrdersDbContext database,
    Mt5TradeManagementService tradeManagement,
    LicenseSettingsService licenseSettings,
    ILogger<LicenseAccountCheckService> logger)
{
    /// <summary>执行一轮按账号校验：优先尝试 preferredOwner，其次其他保存了已启用 MCP 配置的用户；全部读不到账号时不改动授权缓存，仅返回当前状态。</summary>
    /// <param name="preferredOwner">优先尝试的网站用户名（如当前登录用户），可空或不在候选名单中时自动忽略。</param>
    /// <param name="cancellationToken">本轮校验取消标记；宿主或调用方取消时异常继续向外抛。</param>
    /// <returns>本轮结束后的授权状态视图：读到账号时为最新校验结果，否则为原有缓存状态。</returns>
    public async Task<LicenseStatusView> RunAsync(string? preferredOwner, CancellationToken cancellationToken)
    {
        List<string> owners = await database.AiConfigurations
            .AsNoTracking()
            .Where(item => item.Kind == "mcp" && item.Enabled)
            .Select(item => item.UserName)
            .Distinct()
            .ToListAsync(cancellationToken);
        List<string> orderedOwners = new();
        if (!string.IsNullOrWhiteSpace(preferredOwner) && owners.Contains(preferredOwner))
        {
            orderedOwners.Add(preferredOwner);
        }

        foreach (string owner in owners)
        {
            if (!orderedOwners.Contains(owner))
            {
                orderedOwners.Add(owner);
            }
        }

        foreach (string owner in orderedOwners)
        {
            string login;
            try
            {
                login = await tradeManagement.GetAccountLoginAsync(owner, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "读取交易账号失败，跳过该配置归属用户，用户={UserName}", owner);
                continue;
            }

            return await licenseSettings.RefreshByAccountAsync(login, cancellationToken);
        }

        logger.LogInformation("本轮授权校验未读到任何交易账号（候选用户数={OwnerCount}），保留原有授权缓存。", orderedOwners.Count);
        return await licenseSettings.GetStatusAsync(cancellationToken);
    }
}

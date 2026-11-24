using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>
/// 日志 MCP 访问设置的读写入口：设置保存在数据库的单行记录中（日志 MCP 配置页维护），
/// 保存后即时生效；控制器与配置页都通过这里读取，避免各自直查表导致口径不一致。
/// </summary>
public static class LogMcpSettings
{
    /// <summary>日志 MCP 当前设置的只读视图。</summary>
    /// <param name="AccessToken">远程访问的 Bearer 令牌；未配置时为空字符串。</param>
    /// <param name="Enabled">是否允许携带令牌的远程访问。</param>
    /// <param name="HasRow">数据库中是否已有设置行；没有时调用方应回退到 appsettings 的 Mcp:LogAccessToken。</param>
    /// <param name="UpdatedBy">最近一次保存设置的操作者用户名；无设置行时为空。</param>
    /// <param name="UpdatedUtc">最近一次保存设置的 UTC 时间；无设置行时为空。</param>
    public sealed record Current(string AccessToken, bool Enabled, bool HasRow, string? UpdatedBy, DateTime? UpdatedUtc);

    /// <summary>
    /// 读取当前日志 MCP 设置（全表单行，取编号最小的一行）。
    /// </summary>
    /// <param name="database">主数据库上下文。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>当前设置；从未保存过时 HasRow 为 false、令牌为空。</returns>
    public static async Task<Current> GetAsync(OpenOrdersDbContext database, CancellationToken cancellationToken)
    {
        LogMcpSetting? row = await database.LogMcpSettings
            .AsNoTracking()
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return new Current(string.Empty, false, false, null, null);
        }

        return new Current(row.AccessToken, row.Enabled, true, row.UpdatedBy, row.UpdatedUtc);
    }

    /// <summary>
    /// 保存日志 MCP 设置：已有设置行时更新该行，否则新增一行；令牌两端空白会被去掉。
    /// </summary>
    /// <param name="database">主数据库上下文。</param>
    /// <param name="userName">操作者用户名，落库留痕。</param>
    /// <param name="accessToken">远程访问的 Bearer 令牌；空字符串表示不接受远程令牌访问。</param>
    /// <param name="enabled">是否允许携带令牌的远程访问。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>完成保存的任务。</returns>
    public static async Task SaveAsync(
        OpenOrdersDbContext database,
        string userName,
        string accessToken,
        bool enabled,
        CancellationToken cancellationToken)
    {
        LogMcpSetting? row = await database.LogMcpSettings
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            row = new LogMcpSetting();
            database.LogMcpSettings.Add(row);
        }

        row.AccessToken = accessToken.Trim();
        row.Enabled = enabled;
        row.UpdatedBy = userName;
        row.UpdatedUtc = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// 生成一个新的随机访问令牌（32 字节随机数的十六进制文本，共 64 个字符）。
    /// </summary>
    /// <returns>新令牌文本。</returns>
    public static string GenerateToken()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    }
}

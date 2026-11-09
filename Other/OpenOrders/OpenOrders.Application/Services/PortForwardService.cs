using System.Net;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.PortForwards;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>校验并保存用户的 TCP 端口转发规则；实际监听由 PortForwardRuntime 按规则同步。</summary>
/// <param name="database">保存转发规则的数据库上下文。</param>
/// <param name="clock">提供 UTC 当前时间的时间源。</param>
public sealed class PortForwardService(
    OpenOrdersDbContext database,
    TimeProvider clock)
{
    /// <summary>站点自身的主要监听端口（默认 80），禁止转发规则与之冲突。</summary>
    public const int SitePort = 80;

    /// <summary>读取指定用户的全部转发规则，按监听端口排序。</summary>
    /// <param name="owner">规则所属的已认证用户名。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>该用户的转发规则列表。</returns>
    public async Task<IReadOnlyList<PortForwardRule>> ListAsync(
        string owner,
        CancellationToken cancellationToken)
    {
        return await database.PortForwardRules
            .Where(item => item.UserName == owner)
            .OrderBy(item => item.ListenPort)
            .ToListAsync(cancellationToken);
    }

    /// <summary>读取全部已启用规则，供转发引擎同步监听；监听是整机行为，不按用户隔离。</summary>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>全部已启用规则。</returns>
    public async Task<IReadOnlyList<PortForwardRule>> ListEnabledAsync(
        CancellationToken cancellationToken)
    {
        return await database.PortForwardRules
            .Where(item => item.Enabled)
            .OrderBy(item => item.ListenPort)
            .ToListAsync(cancellationToken);
    }

    /// <summary>新增一条转发规则。</summary>
    /// <param name="owner">规则所属的已认证用户名。</param>
    /// <param name="input">表单提交的规则内容。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>已保存的新规则。</returns>
    /// <exception cref="ArgumentException">名称、端口或目标主机不合法，或监听端口已被占用时抛出。</exception>
    public async Task<PortForwardRule> CreateAsync(
        string owner,
        PortForwardRuleInputDto input,
        CancellationToken cancellationToken)
    {
        string targetHost = await ValidateAsync(0, input, cancellationToken);
        DateTime now = clock.GetUtcNow().UtcDateTime;
        var rule = new PortForwardRule
        {
            UserName = owner,
            CreatedUtc = now,
            UpdatedUtc = now
        };
        Apply(rule, input, targetHost);
        database.PortForwardRules.Add(rule);
        await database.SaveChangesAsync(cancellationToken);
        return rule;
    }

    /// <summary>修改当前用户的一条转发规则；规则不存在或无权访问时返回 null。</summary>
    /// <param name="owner">规则所属的已认证用户名。</param>
    /// <param name="id">规则编号。</param>
    /// <param name="input">表单提交的新内容。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>已保存的规则；不存在时为 null。</returns>
    /// <exception cref="ArgumentException">名称、端口或目标主机不合法，或监听端口已被占用时抛出。</exception>
    public async Task<PortForwardRule?> UpdateAsync(
        string owner,
        int id,
        PortForwardRuleInputDto input,
        CancellationToken cancellationToken)
    {
        PortForwardRule? rule = await database.PortForwardRules
            .FirstOrDefaultAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (rule == null)
        {
            return null;
        }

        string targetHost = await ValidateAsync(id, input, cancellationToken);
        Apply(rule, input, targetHost);
        rule.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await database.SaveChangesAsync(cancellationToken);
        return rule;
    }

    /// <summary>删除当前用户的一条转发规则。</summary>
    /// <param name="owner">规则所属的已认证用户名。</param>
    /// <param name="id">规则编号。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>实际删除了规则时为 true。</returns>
    public async Task<bool> DeleteAsync(
        string owner,
        int id,
        CancellationToken cancellationToken)
    {
        PortForwardRule? rule = await database.PortForwardRules
            .FirstOrDefaultAsync(item => item.Id == id && item.UserName == owner, cancellationToken);
        if (rule == null)
        {
            return false;
        }

        database.PortForwardRules.Remove(rule);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>把已校验的表单内容写入规则实体。</summary>
    /// <param name="rule">待写入的规则实体。</param>
    /// <param name="input">表单内容。</param>
    /// <param name="targetHost">已规范化的目标主机（IPv6 已去掉方括号）。</param>
    private static void Apply(PortForwardRule rule, PortForwardRuleInputDto input, string targetHost)
    {
        rule.Name = input.Name.Trim();
        rule.ListenPort = input.ListenPort;
        rule.TargetHost = targetHost;
        rule.TargetPort = input.TargetPort;
        rule.Enabled = input.Enabled;
        rule.Remark = input.Remark.Trim();
    }

    /// <summary>校验表单内容并返回规范化后的目标主机；无效时抛出 ArgumentException。</summary>
    /// <param name="currentId">正在修改的规则编号；新增时为 0。</param>
    /// <param name="input">表单内容。</param>
    /// <param name="cancellationToken">取消数据库操作的标记。</param>
    /// <returns>规范化目标主机。</returns>
    private async Task<string> ValidateAsync(
        int currentId,
        PortForwardRuleInputDto input,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            throw new ArgumentException("请填写规则名称。");
        }

        if (input.Name.Trim().Length > 100)
        {
            throw new ArgumentException("规则名称不能超过 100 个字符。");
        }

        if (input.ListenPort < 1 || input.ListenPort > 65535)
        {
            throw new ArgumentException("监听端口必须在 1 到 65535 之间。");
        }

        if (input.ListenPort == SitePort)
        {
            throw new ArgumentException($"监听端口不能使用站点自身占用的 {SitePort}。");
        }

        bool portTaken = await database.PortForwardRules
            .AnyAsync(item => item.ListenPort == input.ListenPort && item.Id != currentId, cancellationToken);
        if (portTaken)
        {
            throw new ArgumentException($"监听端口 {input.ListenPort} 已被其他转发规则占用。");
        }

        string targetHost = NormalizeHost(input.TargetHost);
        if (targetHost.Length == 0)
        {
            throw new ArgumentException("请填写目标主机。");
        }

        if (targetHost.Length > 256)
        {
            throw new ArgumentException("目标主机不能超过 256 个字符。");
        }

        if (!IsValidHost(targetHost))
        {
            throw new ArgumentException("目标主机格式不正确，请填写 IP 地址或主机名。");
        }

        if (input.TargetPort < 1 || input.TargetPort > 65535)
        {
            throw new ArgumentException("目标端口必须在 1 到 65535 之间。");
        }

        if ((input.Remark ?? "").Trim().Length > 500)
        {
            throw new ArgumentException("备注不能超过 500 个字符。");
        }

        return targetHost;
    }

    /// <summary>规范化目标主机：去掉首尾空白和 IPv6 字面量的方括号。</summary>
    /// <param name="host">表单填写的目标主机。</param>
    /// <returns>规范化后的主机文本。</returns>
    private static string NormalizeHost(string? host)
    {
        string value = (host ?? "").Trim();
        if (value.StartsWith('[') && value.EndsWith(']') && value.Length > 2)
        {
            value = value[1..^1];
        }

        return value;
    }

    /// <summary>判断主机文本是否为合法的 IP 地址或主机名。</summary>
    /// <param name="host">已规范化的主机文本。</param>
    /// <returns>合法时为 true。</returns>
    private static bool IsValidHost(string host)
    {
        if (IPAddress.TryParse(host, out _))
        {
            return true;
        }

        if (host.Length > 253 || host.Contains(' ') || host.Contains(':'))
        {
            return false;
        }

        foreach (char character in host)
        {
            bool allowed = char.IsLetterOrDigit(character) || character == '.' || character == '-' || character == '_';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}

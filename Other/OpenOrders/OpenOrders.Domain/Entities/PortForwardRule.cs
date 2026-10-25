namespace OpenOrders.Domain.Entities;

/// <summary>保存一条 TCP 端口监听转发规则：把本机监听端口收到的连接双向转发到目标主机端口。</summary>
public sealed class PortForwardRule
{
    /// <summary>规则的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>规则所属的已认证用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>用于列表展示的规则名称，最多 100 个字符。</summary>
    public string Name { get; set; } = "";

    /// <summary>本机监听端口，整台机器范围内不可重复。</summary>
    public int ListenPort { get; set; }

    /// <summary>目标主机：IPv4、IPv6（可带方括号）或主机名，最多 256 个字符。</summary>
    public string TargetHost { get; set; } = "";

    /// <summary>目标主机上的服务端口。</summary>
    public int TargetPort { get; set; }

    /// <summary>是否启用；启用后转发引擎会实际监听该端口。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>可选备注，最多 500 个字符。</summary>
    public string Remark { get; set; } = "";

    /// <summary>规则创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>规则最近修改的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}

namespace OpenOrders.Application.PortForwards;

/// <summary>端口转发规则列表项：规则配置加上转发引擎的实时监听状态。</summary>
public sealed class PortForwardRuleDto
{
    /// <summary>规则的唯一编号。</summary>
    public int Id { get; set; }

    /// <summary>用于列表展示的规则名称。</summary>
    public string Name { get; set; } = "";

    /// <summary>本机监听端口。</summary>
    public int ListenPort { get; set; }

    /// <summary>目标主机：IPv4、IPv6 或主机名。</summary>
    public string TargetHost { get; set; } = "";

    /// <summary>目标主机上的服务端口。</summary>
    public int TargetPort { get; set; }

    /// <summary>是否启用。</summary>
    public bool Enabled { get; set; }

    /// <summary>可选备注。</summary>
    public string Remark { get; set; } = "";

    /// <summary>规则创建的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>规则最近修改的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }

    /// <summary>转发引擎当前是否正在监听该端口。</summary>
    public bool IsListening { get; set; }

    /// <summary>当前活跃的转发连接数。</summary>
    public long ActiveConnections { get; set; }

    /// <summary>监听启动以来累计接受的连接数。</summary>
    public long TotalConnections { get; set; }

    /// <summary>监听启动以来累计转发的字节数（双向合计）。</summary>
    public long BytesTransferred { get; set; }

    /// <summary>最近一次监听启动失败的说明；正常时为 null。</summary>
    public string? LastError { get; set; }
}

/// <summary>新增或修改端口转发规则时提交的表单内容。</summary>
public sealed class PortForwardRuleInputDto
{
    /// <summary>规则名称，最多 100 个字符。</summary>
    public string Name { get; set; } = "";

    /// <summary>本机监听端口，1 到 65535。</summary>
    public int ListenPort { get; set; }

    /// <summary>目标主机：IPv4、IPv6（可带方括号）或主机名。</summary>
    public string TargetHost { get; set; } = "";

    /// <summary>目标主机上的服务端口，1 到 65535。</summary>
    public int TargetPort { get; set; }

    /// <summary>保存后是否启用。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>可选备注，最多 500 个字符。</summary>
    public string Remark { get; set; } = "";
}

/// <summary>端口转发规则增删改的操作反馈。</summary>
/// <param name="Success">操作是否成功。</param>
/// <param name="Message">供界面展示的结果说明。</param>
/// <param name="Id">受影响的规则编号；失败时为 null。</param>
public sealed record PortForwardOperationDto(bool Success, string Message, int? Id);

/// <summary>转发引擎中单条规则的实时运行状态快照。</summary>
/// <param name="IsListening">当前是否正在监听。</param>
/// <param name="ActiveConnections">当前活跃连接数。</param>
/// <param name="TotalConnections">累计接受连接数。</param>
/// <param name="BytesTransferred">累计转发字节数（双向合计）。</param>
/// <param name="LastError">最近一次监听启动失败说明；正常时为 null。</param>
public sealed record PortForwardRuntimeStatus(
    bool IsListening,
    long ActiveConnections,
    long TotalConnections,
    long BytesTransferred,
    string? LastError);

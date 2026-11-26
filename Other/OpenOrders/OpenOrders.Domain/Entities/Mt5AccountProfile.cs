namespace OpenOrders.Domain.Entities;

/// <summary>一个 MT5 账号档案：记录一个交易账号的登录号与服务器，并绑定到达终端的 MCP 配置；全站同一时刻至多一个档案处于当前状态。切换时网站经 MCP 的 login 工具把同一个终端登入该档案的账号。档案不保存账号密码：密码由操作者在切换时于页面临时输入，只用于当次登录调用，不落库、不写日志。</summary>
public sealed class Mt5AccountProfile
{
    /// <summary>获取或设置档案编号。</summary>
    public int Id { get; set; }

    /// <summary>获取或设置档案显示名称，例如「TTP 演示挑战号」；最多 100 个字符。</summary>
    public string Name { get; set; } = "";

    /// <summary>获取或设置绑定的 MCP 配置编号（AiConfiguration 中 Kind=mcp 的一行）：切换经这条配置到达终端，行情、因子、看板与订单管理也走这条配置。</summary>
    public int McpConfigurationId { get; set; }

    /// <summary>获取或设置该账号的 MT5 登录号（纯数字）；最多 64 个字符。切换后用 MCP 实时查到的登录号与它核对，不一致即拦截 EA 下单。</summary>
    public string Login { get; set; } = "";

    /// <summary>获取或设置该账号的 MT5 服务器名，例如 TTPMarkets-Server；最多 128 个字符。登录调用与切换后核对都用它。</summary>
    public string Server { get; set; } = "";

    /// <summary>获取或设置该档案是否为当前生效账号；切换时由服务保证全站至多一行此值为真。</summary>
    public bool IsActive { get; set; }

    /// <summary>获取或设置最近一次保存或切换的操作者用户名，最多 256 个字符。</summary>
    public string UpdatedBy { get; set; } = "";

    /// <summary>获取或设置最近一次保存或切换的 UTC 时间。</summary>
    public DateTime UpdatedUtc { get; set; }
}

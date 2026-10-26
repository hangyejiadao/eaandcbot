namespace OpenOrders.Domain.Entities;

/// <summary>保存当前网站用户的个人微信绑定，凭证加密保存且不返回浏览器。</summary>
public sealed class WeixinAccount
{
    /// <summary>当前网站登录用户名，每名用户最多绑定一个账号。</summary>
    public string UserName { get; set; } = "";

    /// <summary>iLink 返回的机器人账号标识，在网站内不能被多名用户重复绑定。</summary>
    public string BotId { get; set; } = "";

    /// <summary>扫码人的 iLink 标识；仅接受这个人的私聊消息。</summary>
    public string AllowedUserId { get; set; } = "";

    /// <summary>通过数据保护器加密的 bot_token。</summary>
    public string ProtectedToken { get; set; } = "";

    /// <summary>经过微信域名白名单校验的 HTTPS 接口根地址。</summary>
    public string BaseUrl { get; set; } = "https://ilinkai.weixin.qq.com/";

    /// <summary>上次成功处理批次后的长轮询游标。</summary>
    public string Cursor { get; set; } = "";

    /// <summary>本人已经启用的大模型配置编号。</summary>
    public int ProviderId { get; set; }

    /// <summary>微信回复使用的大模型项目内模型名称；空值回退到项目默认模型。</summary>
    public string Model { get; set; } = "";

    /// <summary>可选的本人 Skill 配置编号。</summary>
    public int? SkillId { get; set; }

    /// <summary>是否允许接收微信消息及自动回复。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>每次更换绑定或配置时更新，用于取消旧接收任务。</summary>
    public Guid Generation { get; set; } = Guid.NewGuid();

    /// <summary>connected、paused、retrying 或 expired 等连接状态。</summary>
    public string Status { get; set; } = "connected";

    /// <summary>不含接口原始响应、消息正文或凭证的状态说明。</summary>
    public string? LastError { get; set; }

    /// <summary>最后一次成功轮询的 UTC 时间。</summary>
    public DateTime? LastPollUtc { get; set; }
}

/// <summary>将扫码人的微信私聊映射到本人独立的 AI 历史会话。</summary>
public sealed class WeixinConversation
{
    /// <summary>本地映射编号。</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>拥有该会话的网站用户。</summary>
    public string UserName { get; set; } = "";

    /// <summary>本次绑定使用的微信机器人标识。</summary>
    public string BotId { get; set; } = "";

    /// <summary>已通过授权校验的微信发送人标识。</summary>
    public string PeerId { get; set; } = "";

    /// <summary>属于同一网站用户的 AI 会话编号。</summary>
    public int ConversationId { get; set; }

    /// <summary>通过数据保护器加密保存的最近微信上下文凭据，供定时任务回复同一私聊。</summary>
    public string ProtectedContextToken { get; set; } = "";

    /// <summary>最近一次收到微信来信并刷新上下文凭据的 UTC 时间；尚未记录或凭据已被确认失效清除时为空。</summary>
    public DateTime? ContextUpdatedUtc { get; set; }
}

/// <summary>在调用 AI 之前认领远程消息，防止游标重放导致重复工具操作和回复。</summary>
public sealed class WeixinInboxMessage
{
    /// <summary>本地去重记录编号，同时参与生成稳定的回复 client_id。</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>处理该消息的网站用户。</summary>
    public string UserName { get; set; } = "";

    /// <summary>接收消息的微信机器人标识。</summary>
    public string BotId { get; set; } = "";

    /// <summary>远程 message_id，使用字符串保存以避免大整数精度损失。</summary>
    public string RemoteMessageId { get; set; } = "";

    /// <summary>processing、replied、failed 或 unconfirmed；中断后不自动重复执行 AI。</summary>
    public string Status { get; set; } = "processing";

    /// <summary>不含消息正文或凭证的处理结果。</summary>
    public string? Error { get; set; }

    /// <summary>首次认领远程消息的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

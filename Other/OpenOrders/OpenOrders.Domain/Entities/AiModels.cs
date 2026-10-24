namespace OpenOrders.Domain.Entities;

/// <summary>保存用户的大模型地址项目、MCP、Skill 或邮件配置；大模型项目拥有多个可选模型。</summary>
public sealed class AiConfiguration
{
    /// <summary>获取或设置配置项目编号。</summary>
    public int Id { get; set; }

    /// <summary>获取或设置配置所属的网站用户名。</summary>
    public string UserName { get; set; } = "";

    /// <summary>获取或设置配置类型：provider、mcp、skill 或 email。</summary>
    public string Kind { get; set; } = "provider";

    /// <summary>获取或设置 MCP 传输类型；其他配置固定为 http。</summary>
    public string Type { get; set; } = "http";

    /// <summary>获取或设置配置显示名称。</summary>
    public string Name { get; set; } = "";

    /// <summary>获取或设置大模型或 MCP 服务地址。</summary>
    public string Url { get; set; } = "";

    /// <summary>获取或设置大模型项目的默认模型；聊天未显式选择模型时使用。</summary>
    public string Model { get; set; } = "";

    /// <summary>获取或设置经过数据保护器加密的 API 密钥或授权码。</summary>
    public string Secret { get; set; } = "";

    /// <summary>获取或设置 Skill 提示词或 MCP 附加配置。</summary>
    public string Content { get; set; } = "";

    /// <summary>获取或设置配置是否启用；每个用户只能启用一个大模型地址项目。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>获取或设置该大模型地址项目下可选择的模型。</summary>
    public List<AiProviderModel> ProviderModels { get; set; } = [];
}

/// <summary>保存大模型地址项目中的一个可选模型。</summary>
public sealed class AiProviderModel
{
    /// <summary>获取或设置模型记录编号。</summary>
    public int Id { get; set; }

    /// <summary>获取或设置所属大模型地址项目编号。</summary>
    public int AiConfigurationId { get; set; }

    /// <summary>获取或设置服务端返回的模型名称。</summary>
    public string Name { get; set; } = "";
}

public sealed class AiConversation
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string Title { get; set; } = "新对话";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public List<AiMessage> Messages { get; set; } = [];
}

public sealed class AiMessage
{
    public int Id { get; set; }
    public int AiConversationId { get; set; }
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

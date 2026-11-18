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

    /// <summary>获取或设置配置是否启用；只有启用的大模型地址项目可供聊天、定时任务等功能选用，可同时启用多个（包括相同地址的项目）。</summary>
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

    /// <summary>获取或设置模型是否支持多模态输入；仅开启时 AI 对话才允许为该模型添加图片或文件附件。</summary>
    public bool Multimodal { get; set; }

    /// <summary>获取或设置最近一次多模态自动检测或人工确认的 UTC 时间；为空表示从未检测也从未人工设置，对话页可自动检测一次。</summary>
    public DateTime? MultimodalCheckedUtc { get; set; }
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

    /// <summary>获取或设置随这条消息一起上传的附件；仅用户消息会带附件。</summary>
    public List<AiMessageAttachment> Attachments { get; set; } = [];
}

/// <summary>保存一条 AI 对话消息的一个附件元数据，文件内容存放在数据目录并通过相对路径引用。</summary>
public sealed class AiMessageAttachment
{
    /// <summary>获取或设置附件记录编号。</summary>
    public int Id { get; set; }

    /// <summary>获取或设置附件所属消息编号。</summary>
    public int AiMessageId { get; set; }

    /// <summary>获取或设置用户上传时的原始文件名，仅用于展示和下载。</summary>
    public string FileName { get; set; } = "";

    /// <summary>获取或设置服务端按文件内容识别出的内容类型，不信任客户端声明。</summary>
    public string ContentType { get; set; } = "";

    /// <summary>获取或设置附件的实际字节数。</summary>
    public long Size { get; set; }

    /// <summary>获取或设置附件内容在附件存储根目录下的相对路径。</summary>
    public string StoragePath { get; set; } = "";

    /// <summary>获取或设置从文本类附件中提取的正文；图片和 PDF 不提取正文时为空。</summary>
    public string? ExtractedText { get; set; }

    /// <summary>获取或设置附件落库的 UTC 时间。</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

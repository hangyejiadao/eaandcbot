using System.Text.Json;
using BotSharp.Abstraction.Functions.Models;

namespace OpenOrders.Application.Services;

/// <summary>将当前用户的 Skill 配置管理接入对话工具，网站 AI 对话与微信对话共用同一实现。</summary>
public interface IAiSkillToolService
{
    /// <summary>创建本轮独享的工具定义；调用方负责释放参数属性的 JSON 文档。</summary>
    /// <returns>创建、查询、修改和删除 Skill 的工具定义。</returns>
    IReadOnlyList<FunctionDef> GetToolDefinitions();

    /// <summary>在服务端已校验的会话上下文中执行 Skill 管理，模型不能指定其他用户或凭证。</summary>
    /// <param name="owner">当前已认证用户。</param>
    /// <param name="conversationId">已持久化的原始会话编号。</param>
    /// <param name="name">已注册的本地工具名称。</param>
    /// <param name="arguments">模型提交的 JSON 参数。</param>
    /// <param name="cancellationToken">本轮取消和超时标记。</param>
    /// <returns>工具执行结果或可供模型修正参数的错误 JSON。</returns>
    Task<string> ExecuteToolAsync(
        string owner,
        int conversationId,
        string name,
        string arguments,
        CancellationToken cancellationToken);
}

/// <summary>生成可被 BotSharp 转换的 Skill 管理工具协议，配置归属和字段长度仍由服务端验证。</summary>
public static class AiSkillToolDefinitions
{
    /// <summary>生成互不共享 JSON 文档的 Skill 工具定义，与配置管理页保存 Skill 的规则保持一致。</summary>
    /// <returns>创建、查询、修改和删除 Skill 的四个本地工具。</returns>
    public static IReadOnlyList<FunctionDef> Create()
    {
        return
        [
            Build("create_skill",
                "为当前用户创建一个 Skill（聊天时作为系统提示词的可复用指令配置）。创建前可先调用 list_skills 避免同名。"
                + "创建成功后 Skill 会出现在网站配置管理的 Skill 列表中，用户可在后续对话中选用。"
                + "只有工具返回 success=true 后才能向用户确认创建成功。",
                """
                {
                  "type":"object",
                  "properties":{
                    "name":{"type":"string","description":"Skill 名称，最多 100 字，同一用户下不能与已有 Skill 同名"},
                    "content":{"type":"string","description":"Skill 提示词全文，作为系统消息发送给模型，最多 32000 字"},
                    "enabled":{"type":"boolean","description":"是否立即启用，默认 true；停用的 Skill 不能在对话中选用"}
                  },
                  "required":["name","content"],
                  "additionalProperties":false
                }
                """),
            Build("list_skills",
                "查询当前用户的全部 Skill，返回编号、名称、启用状态和内容预览，用于创建前查重、修改或删除前确认编号。",
                """
                {
                  "type":"object",
                  "properties":{},
                  "additionalProperties":false
                }
                """),
            Build("update_skill",
                "修改当前用户的一个 Skill，可只提交需要变更的字段；名称、内容和启用状态至少提供一项。"
                + "只有工具返回 success=true 后才能向用户确认修改成功。",
                """
                {
                  "type":"object",
                  "properties":{
                    "skillId":{"type":"integer","description":"要修改的 Skill 编号，由创建或查询工具返回"},
                    "name":{"type":"string","description":"新的 Skill 名称，最多 100 字，不能与已有 Skill 同名"},
                    "content":{"type":"string","description":"新的 Skill 提示词全文，最多 32000 字"},
                    "enabled":{"type":"boolean","description":"是否启用该 Skill"}
                  },
                  "required":["skillId"],
                  "additionalProperties":false
                }
                """),
            Build("delete_skill", "删除当前用户的一个 Skill，不影响其他用户的配置。删除后该 Skill 不能再被对话选用。", """
                {
                  "type":"object",
                  "properties":{"skillId":{"type":"integer","description":"要删除的 Skill 编号，由创建或查询工具返回"}},
                  "required":["skillId"],
                  "additionalProperties":false
                }
                """)
        ];
    }

    /// <summary>从固定协议生成独享的 BotSharp 参数文档，供本轮模型请求使用。</summary>
    /// <param name="name">固定工具名称。</param>
    /// <param name="description">说明用途和副作用的工具描述。</param>
    /// <param name="schema">由应用提供的固定参数协议。</param>
    /// <returns>携带可释放参数文档的工具定义。</returns>
    private static FunctionDef Build(string name, string description, string schema)
    {
        var parameters = JsonSerializer.Deserialize<FunctionParametersDef>(schema) ?? new FunctionParametersDef();
        parameters.Properties ??= JsonDocument.Parse("{}");
        return new FunctionDef
        {
            Name = name,
            Description = description,
            Parameters = parameters
        };
    }
}

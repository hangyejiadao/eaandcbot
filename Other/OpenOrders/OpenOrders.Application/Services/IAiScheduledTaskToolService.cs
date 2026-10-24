using System.Text.Json;
using BotSharp.Abstraction.Functions.Models;

namespace OpenOrders.Application.Services;

/// <summary>将当前用户的后台任务管理接入对话工具，不依赖对话执行器以避免服务循环依赖。</summary>
public interface IAiScheduledTaskToolService
{
    /// <summary>创建本轮独享的工具定义；调用方负责释放参数属性的 JSON 文档。</summary>
    /// <returns>创建、查询和取消定时任务的工具定义。</returns>
    IReadOnlyList<FunctionDef> GetToolDefinitions();

    /// <summary>以服务端已经校验的会话上下文执行任务管理，模型不能指定其他用户或凭证。</summary>
    /// <param name="owner">当前已认证用户。</param>
    /// <param name="conversationId">已持久化的原始会话编号。</param>
    /// <param name="providerId">当前用户选择的模型配置编号。</param>
    /// <param name="skillId">当前用户选择的可选指令配置编号。</param>
    /// <param name="name">已注册的本地工具名称。</param>
    /// <param name="arguments">模型提交的 JSON 参数。</param>
    /// <param name="requestKey">已持久化的来源消息标识，用于同轮创建幂等处理。</param>
    /// <param name="cancellationToken">本轮取消和超时标记。</param>
    /// <returns>工具执行结果或可供模型修正参数的错误 JSON。</returns>
    Task<string> ExecuteToolAsync(
        string owner,
        int conversationId,
        int providerId,
        int? skillId,
        string name,
        string arguments,
        string requestKey,
        CancellationToken cancellationToken);
}

/// <summary>生成可被 BotSharp 转换的后台任务工具协议，所有权限和配置编号仍由服务端验证。</summary>
public static class AiScheduledTaskToolDefinitions
{
    /// <summary>生成互不共享 JSON 文档的工具定义，单次时间与周期表达式必须二选一。</summary>
    /// <returns>创建、查询和取消任务的三个本地工具。</returns>
    public static IReadOnlyList<FunctionDef> Create()
    {
        return
        [
            Build("create_scheduled_task",
                "创建后台定时任务。kind=ai 在指定时间执行 prompt；kind=mcp 在指定时间调用用户已启用的 MCP 工具；kind=message 在指定时间把 prompt 中的自定义文本原样发送到绑定的微信私聊，不执行 AI 或 MCP。"
                + "delivery=conversation 写回网站会话，delivery=weixin 回复当前绑定的微信私聊；kind=message 必须使用 weixin，从微信对话创建且用户要求回复微信时必须使用 weixin，未填写时服务端会按微信来源自动选择。"
                + "runAt（必须包含时区偏移的 ISO8601 时间）与 cron（五段表达式）必须二选一；周期任务固定按北京时间 Asia/Shanghai 执行，其他时区需换算。"
                + "只有工具返回 success=true 后才能向用户确认任务创建成功。",
                """
                {
                  "type":"object",
                  "properties":{
                    "name":{"type":"string","description":"任务名称"},
                    "kind":{"type":"string","enum":["ai","mcp","message"],"description":"ai=定时运行AI指令，mcp=定时调用MCP工具，message=定时把自定义文本原样发送到微信私聊"},
                    "prompt":{"type":"string","description":"kind=ai时必填，届时执行的完整指令，不包含再次创建定时任务的要求；kind=message时必填，为到点原样发送到微信的自定义消息文本"},
                    "mcpConfigurationId":{"type":"integer","description":"kind=mcp时必填，当前用户启用的MCP服务配置编号"},
                    "mcpTool":{"type":"string","description":"kind=mcp时必填，MCP服务提供的真实工具名称，不是本轮函数别名"},
                    "mcpArguments":{"type":"object","description":"MCP工具参数，缺省为空对象","additionalProperties":true},
                    "delivery":{"type":"string","enum":["conversation","weixin"],"description":"结果投递位置；conversation=网站会话，weixin=绑定微信私聊"},
                    "runAt":{"type":"string","description":"单次执行时间，ISO8601且必须带时区偏移，例如2026-10-20T09:00:00+08:00；与cron二选一"},
                    "cron":{"type":"string","description":"周期任务的五段cron表达式，例如0 9 * * *；与runAt二选一"},
                    "timeZoneId":{"type":"string","enum":["Asia/Shanghai"],"description":"周期任务固定使用北京时间Asia/Shanghai，其他时区请先换算"}
                  },
                  "required":["name","kind"],
                  "additionalProperties":false
                }
                """),
            Build("list_scheduled_tasks",
                "分页查询当前用户的后台定时任务及状态，按创建时间倒序。默认每页20条，最多100条。"
                + "返回总数、页码及hasNext；继续查询时递增pageNumber并原样沿用snapshotUtc，直到hasNext=false。", """
                {
                  "type":"object",
                  "properties":{
                    "pageNumber":{"type":"integer","minimum":1,"description":"从1开始的页码，默认1"},
                    "pageSize":{"type":"integer","minimum":1,"maximum":100,"description":"每页数量，默认20，最大100"},
                    "snapshotUtc":{"type":"string","description":"翻页时原样沿用上一页返回的snapshotUtc，首次查询可省略"}
                  },
                  "additionalProperties":false
                }
                """),
            Build("cancel_scheduled_task", "取消当前用户的一个后台定时任务，不影响其他用户的任务。", """
                {
                  "type":"object",
                  "properties":{"taskId":{"type":"string","description":"要取消的任务UUID，由创建或查询工具返回"}},
                  "required":["taskId"],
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

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace cAlgo.Robots.AgentSignalBot;

/// <summary>
/// 用于调用 OpenAI 兼容 Chat Completions API（如 DeepSeek）的请求体 DTO。
/// </summary>
public sealed class ChatCompletionRequest
{
    /// <summary>
    /// 使用的模型名称。
    /// </summary>
    [JsonPropertyName("model")]
    public string Model { get; set; }

    /// <summary>
    /// 对话消息列表，首条通常为 system 指令，之后为用户输入。
    /// </summary>
    [JsonPropertyName("messages")]
    public List<ChatMessage> Messages { get; set; }

    /// <summary>
    /// 输出格式配置；本策略使用 json_object 约束模型输出合法 JSON。
    /// </summary>
    [JsonPropertyName("response_format")]
    public ResponseFormat ResponseFormat { get; set; }

    /// <summary>
    /// 是否使用流式输出；本策略使用非流式，便于同步解析。
    /// </summary>
    [JsonPropertyName("stream")]
    public bool Stream { get; set; }
}

/// <summary>
/// 单条对话消息。
/// </summary>
public sealed class ChatMessage
{
    /// <summary>
    /// 消息角色，取值为 system / user / assistant。
    /// </summary>
    [JsonPropertyName("role")]
    public string Role { get; set; }

    /// <summary>
    /// 消息文本内容。
    /// </summary>
    [JsonPropertyName("content")]
    public string Content { get; set; }
}

/// <summary>
/// 输出格式配置；DeepSeek 仅支持 text 或 json_object。
/// </summary>
public sealed class ResponseFormat
{
    /// <summary>
    /// 格式化类型，取值 text 或 json_object。
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; }
}

/// <summary>
/// Chat Completions API 返回体 DTO，仅解析本策略关心的字段。
/// </summary>
public sealed class ChatCompletionResponse
{
    /// <summary>
    /// 模型返回的选择项列表。
    /// </summary>
    [JsonPropertyName("choices")]
    public List<Choice> Choices { get; set; }
}

/// <summary>
/// 单个输出选择项。
/// </summary>
public sealed class Choice
{
    /// <summary>
    /// 模型返回的消息。
    /// </summary>
    [JsonPropertyName("message")]
    public ResponseMessage Message { get; set; }
}

/// <summary>
/// 模型返回的消息。
/// </summary>
public sealed class ResponseMessage
{
    /// <summary>
    /// 消息角色，通常为 assistant。
    /// </summary>
    [JsonPropertyName("role")]
    public string Role { get; set; }

    /// <summary>
    /// 消息文本内容；使用 json_object 时通常为 JSON 字符串。
    /// </summary>
    [JsonPropertyName("content")]
    public string Content { get; set; }
}
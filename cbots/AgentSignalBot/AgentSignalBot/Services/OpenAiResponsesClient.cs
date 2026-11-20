using System;
using System.Collections.Generic;
using System.Text.Json;
using cAlgo.API;

namespace cAlgo.Robots.AgentSignalBot;

/// <summary>
/// 表示调用智能体 API 时出现的可诊断异常。
/// </summary>
public sealed class AgentApiException : Exception
{
    /// <summary>
    /// 创建仅带消息的异常。
    /// </summary>
    /// <param name="message">异常描述。</param>
    public AgentApiException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// 面向 OpenAI 兼容 Chat Completions API（如 DeepSeek）的轻量客户端，
/// 负责发送提示词并解析结构化交易信号。
/// 使用 cTrader 原生的 cAlgo.API.Http 发送请求，避免 System.Net.Http 在 cTrader 运行时中的兼容性问题。
/// </summary>
public sealed class OpenAiResponsesClient : IDisposable
{
    /// <summary>
    /// API 密钥，仅用于运行时写入请求头，不持久化。
    /// </summary>
    private readonly string _apiKey;

    /// <summary>
    /// cTrader 原生 HTTP 服务实例，由 Robot 基类暴露。
    /// </summary>
    private readonly Http _http;

    /// <summary>
    /// API 接口地址。
    /// </summary>
    private readonly string _endpoint;

    /// <summary>
    /// 使用的模型名称。
    /// </summary>
    private readonly string _model;

    /// <summary>
    /// JSON 序列化选项。
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = null,
        WriteIndented = false
    };

    /// <summary>
    /// 创建 OpenAI 兼容 Chat Completions API 客户端。
    /// </summary>
    /// <param name="apiKey">API 密钥，不得为空。</param>
    /// <param name="endpoint">API 接口地址。</param>
    /// <param name="model">模型名称。</param>
    /// <param name="http">cTrader 原生 HTTP 服务实例。</param>
    public OpenAiResponsesClient(string apiKey, string endpoint, string model, Http http)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("API 密钥不能为空。", nameof(apiKey));
        }

        _apiKey = apiKey;
        _endpoint = string.IsNullOrWhiteSpace(endpoint) ? "https://api.deepseek.com/chat/completions" : endpoint;
        _model = model;
        _http = http ?? throw new ArgumentNullException(nameof(http));
    }

    /// <summary>
    /// 请求智能体分析给定提示词并返回结构化交易信号。
    /// </summary>
    /// <param name="instructions">系统级指令。</param>
    /// <param name="userInput">用户输入的行情快照与问题。</param>
    /// <returns>解析后的交易信号。</returns>
    public TradingSignal RequestSignal(string instructions, string userInput)
    {
        var request = new ChatCompletionRequest
        {
            Model = _model,
            Messages = new List<ChatMessage>
            {
                new ChatMessage { Role = "system", Content = instructions },
                new ChatMessage { Role = "user", Content = userInput }
            },
            ResponseFormat = new ResponseFormat { Type = "json_object" },
            Stream = false
        };

        var json = JsonSerializer.Serialize(request, SerializerOptions);

        HttpResponse response;
        try
        {
            response = _http.Send(BuildPostRequest(json));
        }
        catch (Exception ex)
        {
            throw new AgentApiException("调用智能体 API 失败：" + (ex.InnerException ?? ex).Message);
        }

        if (!response.IsSuccessful)
        {
            var detail = response.Exception is null
                ? string.Empty
                : " Exception=" + response.Exception.Message;
            throw new AgentApiException(
                "智能体 API 返回错误。Status=" + response.StatusCode + detail + " Body=" + Truncate(response.Body, 400));
        }

        var signal = ParseSignal(response.Body);
        return signal;
    }

    /// <summary>
    /// 构建指向配置端点并携带认证/编码头的 POST 请求。
    /// </summary>
    /// <param name="json">请求体 JSON 字符串。</param>
    /// <returns>配置完成的 cTrader HTTP 请求对象。</returns>
    private HttpRequest BuildPostRequest(string json)
    {
        var httpRequest = new HttpRequest(new Uri(_endpoint))
        {
            Method = HttpMethod.Post,
            Body = json,
            Timeout = TimeSpan.FromSeconds(60)
        };
        httpRequest.Headers.Add("Authorization", "Bearer " + _apiKey);
        httpRequest.Headers.Add("Content-Type", "application/json");
        httpRequest.Headers.Add("Accept", "application/json");
        return httpRequest;
    }

    /// <summary>
    /// 从响应体解析交易信号。
    /// </summary>
    /// <param name="body">API 响应体。</param>
    /// <returns>解析后的交易信号。</returns>
    private static TradingSignal ParseSignal(string body)
    {
        ChatCompletionResponse response;
        try
        {
            response = JsonSerializer.Deserialize<ChatCompletionResponse>(body, SerializerOptions);
        }
        catch (Exception ex)
        {
            throw new AgentApiException("无法解析智能体响应：" + ex.Message);
        }

        if (response is null)
        {
            throw new AgentApiException("智能体返回了空响应。");
        }

        var text = ExtractText(response);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new AgentApiException("智能体返回中没有可解析的文本内容。");
        }

        TradingSignal signal;
        try
        {
            signal = JsonSerializer.Deserialize<TradingSignal>(text, SerializerOptions);
        }
        catch (Exception ex)
        {
            throw new AgentApiException("信号 JSON 解析失败：" + ex.Message + " 原始文本=" + Truncate(text, 300));
        }

        if (signal is null)
        {
            throw new AgentApiException("信号解析结果为空。");
        }

        return signal;
    }

    /// <summary>
    /// 从 Chat Completions 响应结构中抽取模型文本。
    /// </summary>
    /// <param name="response">响应对象。</param>
    /// <returns>抽取到的文本，可能为空字符串。</returns>
    private static string ExtractText(ChatCompletionResponse response)
    {
        if (response.Choices is null || response.Choices.Count == 0)
        {
            return string.Empty;
        }

        var message = response.Choices[0].Message;
        if (message is null)
        {
            return string.Empty;
        }

        return message.Content ?? string.Empty;
    }

    /// <summary>
    /// 截断过长文本用于日志输出。
    /// </summary>
    /// <param name="text">原始文本。</param>
    /// <param name="maxLength">最大长度。</param>
    /// <returns>截断后的文本。</returns>
    private static string Truncate(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
        {
            return text;
        }

        return text.Substring(0, maxLength);
    }

    /// <summary>
    /// 释放底层资源。当前客户端使用 cTrader 原生的 Http 服务实例，无需额外资源释放。
    /// </summary>
    public void Dispose()
    {
        // cAlgo.API.Http 为服务实例，无实例资源需要释放。
    }
}
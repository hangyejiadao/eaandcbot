using System.ClientModel;
using System.ClientModel.Primitives;
using BotSharp.Abstraction.Agents.Models;
using BotSharp.Abstraction.Conversations.Models;
using BotSharp.Abstraction.MLTasks.Settings;
using BotSharp.Plugin.OpenAI.Providers.Chat;
using BotSharp.Plugin.OpenAI.Settings;
using OpenAI;
using OpenAI.Chat;

namespace OpenOrders.Infrastructure.Services;

/// <summary>扩展官方 BotSharp 提供器，沿用其代理、模板和工具转换，补充取消及同轮多工具调用。</summary>
/// <param name="settings">官方提供器设置。</param>
/// <param name="logger">提供器日志。</param>
/// <param name="services">当前请求服务容器。</param>
/// <param name="clients">带超时配置的 HTTP 客户端工厂。</param>
public sealed class BotSharpCompletionProvider(
    OpenAiSettings settings,
    ILogger<ChatCompletionProvider> logger,
    IServiceProvider services,
    IHttpClientFactory clients) : ChatCompletionProvider(settings, logger, services)
{
    /// <summary>让 BotSharp 准备请求并执行最多八轮模型调用；全部工具结果保留原始调用标识。</summary>
    /// <param name="agent">当前用户选择的代理指令和工具。</param>
    /// <param name="history">当前用户的历史对话及本次输入。</param>
    /// <param name="model">仅对本次请求生效的模型配置。</param>
    /// <param name="callTool">工具调用回调，不重试有副作用的操作。</param>
    /// <param name="cancellationToken">请求取消及总超时标记。</param>
    /// <returns>模型最终返回的文本。</returns>
    public async Task<string> ReplyAsync(
        Agent agent,
        List<RoleDialogModel> history,
        LlmModelSetting model,
        Func<string, string, CancellationToken, Task<string>> callTool,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SetModelName(model.Name);
        var (_, prepared, options) = PrepareOptions(agent, history);
        var messages = prepared.ToList();
        using var http = clients.CreateClient("AiChat");
        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = new Uri(model.Endpoint!),
            Transport = new HttpClientPipelineTransport(http),
            RetryPolicy = new ClientRetryPolicy(0)
        };
        var client = new OpenAIClient(new ApiKeyCredential(model.ApiKey), clientOptions).GetChatClient(model.Name);
        for (var round = 0; round < 8; round++)
        {
            var result = await client.CompleteChatAsync(messages, options, cancellationToken);
            var completion = result.Value;
            if (completion.FinishReason == ChatFinishReason.ToolCalls)
            {
                if (completion.ToolCalls.Count == 0 || completion.ToolCalls.Count > 32)
                {
                    throw new InvalidOperationException("模型返回的工具调用数量无效（每轮最多 32 个）。");
                }
                messages.Add(new AssistantChatMessage(completion));
                foreach (var call in completion.ToolCalls)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var output = await callTool(call.FunctionName, call.FunctionArguments.ToString(), cancellationToken);
                    messages.Add(new ToolChatMessage(call.Id, output));
                }
                continue;
            }
            if (completion.FinishReason != ChatFinishReason.Stop)
            {
                throw new InvalidOperationException($"模型未正常完成回答：{completion.FinishReason}。");
            }
            var reply = string.Concat(completion.Content.Select(part => part.Text));
            if (string.IsNullOrWhiteSpace(reply))
            {
                throw new InvalidOperationException("模型未返回文本内容。");
            }
            return reply;
        }
        throw new InvalidOperationException("已达到八轮工具调用上限，请缩小问题范围后重试。");
    }
}

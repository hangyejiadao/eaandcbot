using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text;
using BotSharp.Abstraction.Agents.Models;
using BotSharp.Abstraction.Conversations.Models;
using BotSharp.Abstraction.MLTasks.Settings;
using BotSharp.Plugin.OpenAI.Providers.Chat;
using BotSharp.Plugin.OpenAI.Settings;
using OpenAI;
using OpenAI.Chat;
using OpenOrders.Application.Common;

namespace OpenOrders.Application.Services;

/// <summary>扩展官方 BotSharp 提供器，沿用其代理、模板和工具转换，补充取消、流式文本及同轮多工具调用。</summary>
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

    /// <summary>覆盖 BotSharp 默认的一千零二十四 token 上限，降低长中文回答被提前截断的概率。</summary>
    private const int MaximumOutputTokens = 8192;
    /// <summary>让 BotSharp 准备请求并执行最多八轮模型调用；传入增量回调时使用 SSE 流式模型响应。</summary>
    /// <param name="agent">当前用户选择的代理指令和工具。</param>
    /// <param name="history">当前用户的历史对话及本次输入。</param>
    /// <param name="model">仅对本次请求生效的模型配置。</param>
    /// <param name="callTool">工具调用回调，参数依次为调用标识、函数别名、JSON 参数和取消标记。</param>
    /// <param name="cancellationToken">请求取消及总超时标记。</param>
    /// <param name="onDelta">可选的模型文本增量回调；为空时保持原有非流式调用。</param>
    /// <param name="onProgress">可选的执行步骤状态回调。</param>
    /// <returns>模型最终返回的完整文本。</returns>
    public async Task<string> ReplyAsync(
        Agent agent,
        List<RoleDialogModel> history,
        LlmModelSetting model,
        Func<string, string, string, CancellationToken, Task<string>> callTool,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, ValueTask>? onDelta = null,
        Func<BotSharpChatProgress, CancellationToken, ValueTask>? onProgress = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SetModelName(model.Name);
        var (_, prepared, options) = PrepareOptions(agent, history);
        options.MaxOutputTokenCount = MaximumOutputTokens;
        var messages = prepared.ToList();
        using var http = clients.CreateClient("AiChat");
        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = new Uri(model.Endpoint!),
            Transport = new HttpClientPipelineTransport(http),
            RetryPolicy = new ClientRetryPolicy(0),
            NetworkTimeout = AiTimeouts.Client
        };
        var client = new OpenAIClient(new ApiKeyCredential(model.ApiKey), clientOptions).GetChatClient(model.Name);
        return onDelta == null
            ? await ReplyWithoutStreamingAsync(client, messages, options, model, callTool, cancellationToken)
            : await ReplyWithStreamingAsync(client, messages, options, model, callTool, onDelta, onProgress, cancellationToken);
    }

    /// <summary>执行兼容既有调用的非流式模型循环，并逐轮执行模型请求的工具。</summary>
    /// <param name="client">当前用户模型客户端。</param>
    /// <param name="messages">本轮对话消息。</param>
    /// <param name="options">工具和模型请求选项。</param>
    /// <param name="model">当前模型配置。</param>
    /// <param name="callTool">工具调用回调。</param>
    /// <param name="cancellationToken">本轮取消标记。</param>
    /// <returns>模型最终文本。</returns>
    private static async Task<string> ReplyWithoutStreamingAsync(
        ChatClient client,
        List<ChatMessage> messages,
        ChatCompletionOptions options,
        LlmModelSetting model,
        Func<string, string, string, CancellationToken, Task<string>> callTool,
        CancellationToken cancellationToken)
    {
        for (var round = 0; round < 8; round++)
        {
            var result = await client.CompleteChatAsync(messages, options, cancellationToken);
            var completion = result.Value;
            if (completion.FinishReason == ChatFinishReason.ToolCalls)
            {
                ValidateToolCalls(completion.ToolCalls);
                messages.Add(new AssistantChatMessage(completion));
                foreach (var call in completion.ToolCalls)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var output = await callTool(call.Id, call.FunctionName, call.FunctionArguments.ToString(), cancellationToken);
                    messages.Add(new ToolChatMessage(call.Id, output));
                }
                continue;
            }
            return ReadFinalReply(completion.FinishReason, string.Concat(completion.Content.Select(part => part.Text)));
        }
        throw new InvalidOperationException("已达到八轮工具调用上限，请缩小问题范围后重试。");
    }

    /// <summary>执行 SSE 流式模型循环，把文本增量实时交给当前 HTTP 响应，并累计工具调用增量。</summary>
    /// <param name="client">当前用户模型客户端。</param>
    /// <param name="messages">本轮对话消息。</param>
    /// <param name="options">工具和模型请求选项。</param>
    /// <param name="model">当前模型配置。</param>
    /// <param name="callTool">工具调用回调。</param>
    /// <param name="onDelta">模型文本增量回调。</param>
    /// <param name="onProgress">执行步骤状态回调。</param>
    /// <param name="cancellationToken">本轮取消标记。</param>
    /// <returns>模型最终文本。</returns>
    private static async Task<string> ReplyWithStreamingAsync(
        ChatClient client,
        List<ChatMessage> messages,
        ChatCompletionOptions options,
        LlmModelSetting model,
        Func<string, string, string, CancellationToken, Task<string>> callTool,
        Func<string, CancellationToken, ValueTask> onDelta,
        Func<BotSharpChatProgress, CancellationToken, ValueTask>? onProgress,
        CancellationToken cancellationToken)
    {
        for (var round = 0; round < 8; round++)
        {
            string progressId = $"model-{round}";
            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress(progressId, "model", "running", "正在等待模型响应", $"第 {round + 1} 轮模型请求"),
                cancellationToken);
            var content = new StringBuilder();
            var toolCallUpdates = new Dictionary<int, ToolCallAccumulator>();
            ChatFinishReason? finishReason = null;
            bool receivingReported = false;
            try
            {
                await foreach (StreamingChatCompletionUpdate update in client.CompleteChatStreamingAsync(messages, options, cancellationToken))
                {
                    string delta = string.Concat(update.ContentUpdate.Select(part => part.Text));
                    if (!string.IsNullOrEmpty(delta))
                    {
                        if (!receivingReported)
                        {
                            receivingReported = true;
                            await ReportProgressAsync(
                                onProgress,
                                new BotSharpChatProgress(progressId, "model", "running", "正在生成回复", "模型正在流式返回内容"),
                                cancellationToken);
                        }
                        content.Append(delta);
                        await onDelta(delta, cancellationToken);
                    }
                    AccumulateToolCalls(toolCallUpdates, update.ToolCallUpdates);
                    if (update.FinishReason.HasValue)
                    {
                        finishReason = update.FinishReason;
                    }
                }
            }
            catch (Exception)
            {
                await ReportProgressAsync(
                    onProgress,
                    new BotSharpChatProgress(progressId, "model", "failed", "模型响应失败", "请检查连接或稍后重试"),
                    CancellationToken.None);
                throw;
            }

            if (finishReason == ChatFinishReason.ToolCalls)
            {
                IReadOnlyList<ChatToolCall> toolCalls = BuildToolCalls(toolCallUpdates);
                ValidateToolCalls(toolCalls);
                await ReportProgressAsync(
                    onProgress,
                    new BotSharpChatProgress(progressId, "model", "completed", "模型请求调用工具", $"共 {toolCalls.Count} 个工具调用"),
                    cancellationToken);
                messages.Add(new AssistantChatMessage(toolCalls));
                foreach (ChatToolCall call in toolCalls)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string output = await callTool(call.Id, call.FunctionName, call.FunctionArguments.ToString(), cancellationToken);
                    messages.Add(new ToolChatMessage(call.Id, output));
                }
                continue;
            }

            await ReportProgressAsync(
                onProgress,
                new BotSharpChatProgress(progressId, "model", "completed", "模型响应已完成", $"第 {round + 1} 轮模型请求结束"),
                cancellationToken);
            return ReadFinalReply(finishReason, content.ToString());
        }
        throw new InvalidOperationException("已达到八轮工具调用上限，请缩小问题范围后重试。");
    }

    /// <summary>合并流式工具调用文本和参数增量，按模型给出的工具调用序号保存。</summary>
    /// <param name="accumulators">当前模型轮次的工具调用累计器。</param>
    /// <param name="updates">当前流事件中的工具调用增量。</param>
    private static void AccumulateToolCalls(
        Dictionary<int, ToolCallAccumulator> accumulators,
        IReadOnlyList<StreamingChatToolCallUpdate> updates)
    {
        foreach (StreamingChatToolCallUpdate update in updates)
        {
            if (!accumulators.TryGetValue(update.Index, out ToolCallAccumulator? accumulator))
            {
                accumulator = new ToolCallAccumulator();
                accumulators.Add(update.Index, accumulator);
            }
            if (!string.IsNullOrWhiteSpace(update.ToolCallId))
            {
                accumulator.ToolCallId = update.ToolCallId;
            }
            if (!string.IsNullOrWhiteSpace(update.FunctionName))
            {
                accumulator.FunctionName = update.FunctionName;
            }
            if (update.FunctionArgumentsUpdate != null)
            {
                accumulator.Arguments.Append(update.FunctionArgumentsUpdate.ToString());
            }
        }
    }

    /// <summary>把累计的流式工具调用增量转换为可发送回模型的完整工具调用。</summary>
    /// <param name="accumulators">按调用序号累计的工具调用。</param>
    /// <returns>保持模型原始顺序的完整工具调用。</returns>
    private static IReadOnlyList<ChatToolCall> BuildToolCalls(Dictionary<int, ToolCallAccumulator> accumulators)
    {
        var calls = new List<ChatToolCall>(accumulators.Count);
        foreach (ToolCallAccumulator accumulator in accumulators.OrderBy(pair => pair.Key).Select(pair => pair.Value))
        {
            if (string.IsNullOrWhiteSpace(accumulator.ToolCallId) || string.IsNullOrWhiteSpace(accumulator.FunctionName))
            {
                throw new InvalidOperationException("模型返回的流式工具调用缺少标识或函数名称。");
            }
            string arguments = accumulator.Arguments.Length == 0 ? "{}" : accumulator.Arguments.ToString();
            calls.Add(ChatToolCall.CreateFunctionToolCall(
                accumulator.ToolCallId,
                accumulator.FunctionName,
                BinaryData.FromString(arguments)));
        }
        return calls;
    }

    /// <summary>校验模型返回的工具调用数量，防止异常响应触发过量副作用。</summary>
    /// <param name="toolCalls">待校验的工具调用。</param>
    /// <exception cref="InvalidOperationException">数量为零或超过每轮上限时抛出。</exception>
    private static void ValidateToolCalls(IReadOnlyList<ChatToolCall> toolCalls)
    {
        if (toolCalls.Count == 0 || toolCalls.Count > 32)
        {
            throw new InvalidOperationException("模型返回的工具调用数量无效（每轮最多 32 个）。");
        }
    }

    /// <summary>验证并返回模型最终文本；达到输出长度上限时保留已生成内容并明确标记截断。</summary>
    /// <param name="finishReason">模型结束原因。</param>
    /// <param name="reply">累计的完整文本。</param>
    /// <returns>可持久化的最终文本，长度截断时附带继续生成提示。</returns>
    /// <exception cref="InvalidOperationException">模型未正常完成且没有可保留文本时抛出。</exception>
    private static string ReadFinalReply(ChatFinishReason? finishReason, string reply)
    {
        if (string.IsNullOrWhiteSpace(reply))
        {
            throw new InvalidOperationException(finishReason == ChatFinishReason.Length
                ? "模型达到输出长度上限，但没有返回可保存的文本。"
                : $"模型未返回文本内容，结束原因：{finishReason}。");
        }
        if (finishReason == ChatFinishReason.Stop)
        {
            return reply;
        }
        if (finishReason == ChatFinishReason.Length)
        {
            return reply + "\n\n（提示：本次回答达到模型输出长度上限，以上为已生成内容。请回复“继续”以接着生成。）";
        }
        throw new InvalidOperationException($"模型未正常完成回答：{finishReason}。");
    }
    /// <summary>安全报告一个执行步骤状态；未提供流式回调时直接完成。</summary>
    /// <param name="onProgress">执行步骤状态回调。</param>
    /// <param name="progress">本轮执行步骤。</param>
    /// <param name="cancellationToken">状态写回取消标记。</param>
    /// <returns>状态写回任务。</returns>
    private static ValueTask ReportProgressAsync(
        Func<BotSharpChatProgress, CancellationToken, ValueTask>? onProgress,
        BotSharpChatProgress progress,
        CancellationToken cancellationToken)
    {
        return onProgress == null ? ValueTask.CompletedTask : onProgress(progress, cancellationToken);
    }

    /// <summary>累计单个流式工具调用的标识、名称和 JSON 参数片段。</summary>
    private sealed class ToolCallAccumulator
    {
        /// <summary>获取或设置模型生成的工具调用标识。</summary>
        public string? ToolCallId { get; set; }

        /// <summary>获取或设置模型请求的函数名称。</summary>
        public string? FunctionName { get; set; }

        /// <summary>获取按流事件顺序拼接的 JSON 参数缓冲区。</summary>
        public StringBuilder Arguments { get; } = new();
    }
}

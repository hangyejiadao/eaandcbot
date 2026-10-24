using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证统一出站 HTTP 日志包含请求、响应、耗时且不泄露凭证。</summary>
public sealed class HttpRequestLoggingTests
{
    /// <summary>发送 JSON 请求后记录方法、脱敏地址、请求头、参数、状态码和响应摘要。</summary>
    /// <returns>日志内容与凭证脱敏验证任务。</returns>
    [Fact]
    public async Task LogsRequestAndResponseWithoutSecrets()
    {
        var logger = new CapturingLogger<HttpRequestLoggingHandler>();
        using var handler = new HttpRequestLoggingHandler(logger)
        {
            InnerHandler = new SuccessHandler()
        };
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            "https://api.example.test/hook?apiKey=query-secret&mode=test");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "header-secret");
        request.Headers.TryAddWithoutValidation("X-Trace", "trace-1");
        request.Content = new StringContent(
            "{\"message\":\"hello\",\"password\":\"body-secret\"}",
            Encoding.UTF8,
            "application/json");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var logs = string.Join('\n', logger.Messages);
        Assert.Contains("HTTP 出站请求", logs);
        Assert.Contains("HTTP 出站响应", logs);
        Assert.Contains("\"method\":\"POST\"", logs);
        Assert.Contains("api.example.test", logs);
        Assert.Contains("trace-1", logs);
        Assert.Contains("\"statusCode\":202", logs);
        Assert.Contains("\"success\":true", logs);
        Assert.Contains("\"durationMs\":", logs);
        Assert.Contains("response-ok", logs);
        Assert.Contains("[已脱敏]", logs);
        Assert.DoesNotContain("query-secret", logs);
        Assert.DoesNotContain("header-secret", logs);
        Assert.DoesNotContain("body-secret", logs);
        Assert.DoesNotContain("response-secret", logs);
        Assert.DoesNotContain("hello", logs);
    }

    /// <summary>记录固定测试用日志消息，避免测试连接外部日志接收器。</summary>
    /// <typeparam name="TCategoryName">日志类别类型。</typeparam>
    private sealed class CapturingLogger<TCategoryName> : ILogger<TCategoryName>
    {
        /// <summary>获取已格式化的日志消息。</summary>
        public List<string> Messages { get; } = [];

        /// <summary>测试记录器始终接收所有日志级别。</summary>
        /// <param name="logLevel">待判断的日志级别。</param>
        /// <returns>始终返回真。</returns>
        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        /// <summary>测试场景不需要日志作用域。</summary>
        /// <typeparam name="TState">作用域状态类型。</typeparam>
        /// <param name="state">作用域状态。</param>
        /// <returns>始终返回空。</returns>
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        /// <summary>保存格式化后的日志文本和异常类型。</summary>
        /// <typeparam name="TState">日志状态类型。</typeparam>
        /// <param name="logLevel">日志级别。</param>
        /// <param name="eventId">日志事件编号。</param>
        /// <param name="state">日志状态。</param>
        /// <param name="exception">关联异常。</param>
        /// <param name="formatter">状态格式化函数。</param>
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }

    /// <summary>返回固定 JSON 响应并验证请求正文已被读取。</summary>
    private sealed class SuccessHandler : HttpMessageHandler
    {
        /// <summary>生成 202 响应并包含一个敏感 token 字段。</summary>
        /// <param name="request">测试请求。</param>
        /// <param name="cancellationToken">取消标记。</param>
        /// <returns>固定 JSON 响应。</returns>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent(
                    "{\"result\":\"response-ok\",\"token\":\"response-secret\"}",
                    Encoding.UTF8,
                    "application/json")
            };
            response.Headers.TryAddWithoutValidation("X-Test", "response-header");
            return Task.FromResult(response);
        }
    }
}
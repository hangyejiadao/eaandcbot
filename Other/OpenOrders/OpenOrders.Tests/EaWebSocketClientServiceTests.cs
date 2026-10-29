using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 EA WebSocket 消息成帧约定与网站侧客户端服务在无连接时的失败行为，不需要真实 EA 参与。</summary>
public sealed class EaWebSocketClientServiceTests
{
    /// <summary>成帧后再拆帧应能还原请求编号与正文，正文中的换行保持不变。</summary>
    [Fact]
    public void MessageCodecRoundTripsIdAndPayload()
    {
        string encoded = EaWsMessage.Encode("abc123", "/api/Buy?Symbol=XAUUSD\n第二行");

        bool decoded = EaWsMessage.TryDecode(encoded, out string requestId, out string payload);

        Assert.True(decoded);
        Assert.Equal("abc123", requestId);
        Assert.Equal("/api/Buy?Symbol=XAUUSD\n第二行", payload);
    }

    /// <summary>没有换行、编号为空或整段为空的消息不成帧。</summary>
    /// <param name="text">待拆帧的文本。</param>
    [Theory]
    [InlineData("")]
    [InlineData("没有换行的纯文本")]
    [InlineData("\n只有正文没有编号")]
    public void MessageCodecRejectsUnframedText(string text)
    {
        bool decoded = EaWsMessage.TryDecode(text, out _, out _);

        Assert.False(decoded);
    }

    /// <summary>尚未连接 EA 时经客户端服务发送请求立即以 InvalidOperationException 失败，而不是挂起等待。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SendRequestThrowsWhenEaNotConnected()
    {
        var client = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);

        Assert.False(client.IsConnected);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.SendRequestAsync("/api/Buy?Symbol=XAUUSD", TimeSpan.FromSeconds(5), CancellationToken.None));
    }

    /// <summary>尚未连接 EA 时中转原始发送返回假，不抛异常。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SendRawReturnsFalseWhenEaNotConnected()
    {
        var client = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);

        bool sent = await client.SendRawToEaAsync("r1\n/api/GetChartHistory?Symbol=XAUUSD", CancellationToken.None);

        Assert.False(sent);
    }

    /// <summary>已连接时中转原始帧经 EA 连接原样发出。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SendRawForwardsFrameThroughAttachedSocket()
    {
        var client = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);
        using var eaSocket = new RecordingWebSocket();
        await client.AttachSocketAsync(eaSocket, "test-ea", CancellationToken.None);

        bool sent = await client.SendRawToEaAsync("r1\n/api/GetChartHistory?Symbol=XAUUSD&Period=H1&Count=5", CancellationToken.None);

        Assert.True(sent);
        Assert.Equal(["r1\n/api/GetChartHistory?Symbol=XAUUSD&Period=H1&Count=5"], eaSocket.SentTexts);
    }

    /// <summary>登记过中转的请求编号收到 EA 应答时，应答整帧原样转发给对应浏览器连接。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task CompleteMessageForwardsResponseToRegisteredRelay()
    {
        var client = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);
        using var eaSocket = new RecordingWebSocket();
        using var browserSocket = new RecordingWebSocket();
        await client.AttachSocketAsync(eaSocket, "test-ea", CancellationToken.None);
        client.RegisterRelay("r9", browserSocket);

        client.CompleteMessage(eaSocket, "r9\n[]");

        await WaitUntilAsync(() => browserSocket.SentTexts.Count == 1);
        Assert.Equal(["r9\n[]"], browserSocket.SentTexts);
    }

    /// <summary>浏览器断开并注销其全部中转登记后，同编号的迟到应答不再转发给它。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task CompleteMessageSkipsRelayAfterUnregister()
    {
        var client = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);
        using var eaSocket = new RecordingWebSocket();
        using var browserSocket = new RecordingWebSocket();
        await client.AttachSocketAsync(eaSocket, "test-ea", CancellationToken.None);
        client.RegisterRelay("r7", browserSocket);
        client.UnregisterRelaysFor(browserSocket);

        client.CompleteMessage(eaSocket, "r7\n[]");
        await Task.Delay(200);

        Assert.Empty(browserSocket.SentTexts);
    }

    /// <summary>轮询等待异步转发完成，避免在断言前与后台发送竞态。</summary>
    /// <param name="condition">期望成立的条件。</param>
    /// <returns>条件成立后结束的任务。</returns>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 100 && !condition(); attempt++)
        {
            await Task.Delay(20);
        }
    }

    /// <summary>记录所发送文本的 WebSocket 替身：状态恒为已连接，接收永不返回（测试直接调用消息处理入口）。</summary>
    private sealed class RecordingWebSocket : WebSocket
    {
        /// <summary>同步记录发送文本的锁。</summary>
        private readonly object sentLock = new();

        /// <summary>已发送的文本列表。</summary>
        private readonly List<string> sentTexts = [];

        /// <summary>标记连接已释放的取消源。</summary>
        private readonly CancellationTokenSource disposed = new();

        /// <summary>获取已发送的全部文本（快照）。</summary>
        public IReadOnlyList<string> SentTexts
        {
            get
            {
                lock (sentLock)
                {
                    return sentTexts.ToArray();
                }
            }
        }

        /// <inheritdoc />
        public override WebSocketCloseStatus? CloseStatus => null;

        /// <inheritdoc />
        public override string? CloseStatusDescription => null;

        /// <inheritdoc />
        public override WebSocketState State => disposed.IsCancellationRequested ? WebSocketState.Closed : WebSocketState.Open;

        /// <inheritdoc />
        public override string? SubProtocol => null;

        /// <inheritdoc />
        public override void Abort()
        {
        }

        /// <inheritdoc />
        public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            disposed.Cancel();
        }

        /// <inheritdoc />
        public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, disposed.Token);
            await Task.Delay(Timeout.InfiniteTimeSpan, linked.Token);
            return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true);
        }

        /// <inheritdoc />
        public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
        {
            lock (sentLock)
            {
                sentTexts.Add(Encoding.UTF8.GetString(buffer));
            }

            return Task.CompletedTask;
        }
    }
}

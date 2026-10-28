using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

namespace OpenOrders.Application.Services;

/// <summary>EA 的 WebSocket 会话中枢（单例）：EA 主动连入站点后在此登记唯一会话，站点请求以「请求编号 + 换行 + 原请求文本」成帧发送，EA 以相同编号回帧应答，中枢按编号把应答交还等待中的调用方。</summary>
/// <param name="logger">记录会话接入、断开与未匹配消息的日志。</param>
public sealed class EaWebSocketHub(ILogger<EaWebSocketHub> logger)
{
    /// <summary>当前唯一会话的登记信息：套接字与连接元数据。</summary>
    private sealed class Session
    {
        /// <summary>获取或设置该会话的 WebSocket 连接。</summary>
        public required WebSocket Socket { get; init; }

        /// <summary>获取或设置连接建立的 UTC 时间。</summary>
        public required DateTime ConnectedAtUtc { get; init; }

        /// <summary>获取或设置对端地址文本，仅用于状态展示。</summary>
        public required string RemoteAddress { get; init; }

        /// <summary>获取或设置最近一次收到该会话任何消息的 UTC 时间。</summary>
        public DateTime LastMessageAtUtc { get; set; }

        /// <summary>获取串行化发送操作的信号量，保证同一连接的帧不交错。</summary>
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    /// <summary>当前会话；为空表示 EA 未连接。</summary>
    private Session? currentSession;

    /// <summary>保护当前会话登记与替换的锁。</summary>
    private readonly object sessionLock = new();

    /// <summary>等待应答的请求表：键为请求编号，值为收到应答后完成的任务源。</summary>
    private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> pending = new();

    /// <summary>获取 EA 当前是否已通过 WebSocket 连入。</summary>
    public bool IsConnected
    {
        get
        {
            lock (sessionLock)
            {
                return currentSession != null && currentSession.Socket.State == WebSocketState.Open;
            }
        }
    }

    /// <summary>获取当前会话的建立时间（UTC）；未连接时为空。</summary>
    public DateTime? ConnectedAtUtc
    {
        get
        {
            lock (sessionLock)
            {
                return currentSession?.ConnectedAtUtc;
            }
        }
    }

    /// <summary>获取当前会话最近一次收到消息的时间（UTC）；尚未收到任何消息或未连接时为空。</summary>
    public DateTime? LastMessageAtUtc
    {
        get
        {
            lock (sessionLock)
            {
                return currentSession?.LastMessageAtUtc;
            }
        }
    }

    /// <summary>获取当前会话的对端地址文本；未连接时为空。</summary>
    public string? RemoteAddress
    {
        get
        {
            lock (sessionLock)
            {
                return currentSession?.RemoteAddress;
            }
        }
    }

    /// <summary>登记一个新的 EA 会话并关闭被顶替的旧会话；同一时刻只保留一个 EA 会话。</summary>
    /// <param name="socket">已完成握手的 EA WebSocket 连接。</param>
    /// <param name="remoteAddress">对端地址文本，仅用于状态展示。</param>
    /// <param name="cancellationToken">关闭旧会话时的取消标记。</param>
    /// <returns>登记完成后的任务。</returns>
    public async Task RegisterAsync(WebSocket socket, string remoteAddress, CancellationToken cancellationToken)
    {
        var session = new Session
        {
            Socket = socket,
            ConnectedAtUtc = DateTime.UtcNow,
            RemoteAddress = remoteAddress,
            LastMessageAtUtc = DateTime.UtcNow
        };
        Session? replaced;
        lock (sessionLock)
        {
            replaced = currentSession;
            currentSession = session;
        }

        logger.LogInformation("EA WebSocket 会话已接入，对端={RemoteAddress}", remoteAddress);
        if (replaced != null && replaced.Socket.State == WebSocketState.Open)
        {
            try
            {
                await replaced.Socket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "replaced by a newer EA connection",
                    cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "关闭被顶替的 EA WebSocket 旧会话失败。");
            }
        }
    }

    /// <summary>注销指定会话：仅当它仍是当前会话时才清除，并让所有等待中的请求以失败结束。</summary>
    /// <param name="socket">已断开的 EA WebSocket 连接。</param>
    public void Unregister(WebSocket socket)
    {
        bool removed = false;
        lock (sessionLock)
        {
            if (currentSession != null && ReferenceEquals(currentSession.Socket, socket))
            {
                currentSession = null;
                removed = true;
            }
        }

        if (!removed)
        {
            return;
        }

        logger.LogInformation("EA WebSocket 会话已断开。");
        foreach (KeyValuePair<string, TaskCompletionSource<string>> pair in pending)
        {
            if (pending.TryRemove(pair.Key, out TaskCompletionSource<string>? waiter))
            {
                waiter.TrySetException(new InvalidOperationException("EA 的 WebSocket 连接已断开，请求未完成。"));
            }
        }
    }

    /// <summary>处理一条 EA 发来的完整文本消息：带已知请求编号的按应答交还等待方，其余记录日志后忽略。</summary>
    /// <param name="socket">消息来源会话的套接字，用于校验消息确实来自当前会话。</param>
    /// <param name="text">完整的文本消息内容。</param>
    public void CompleteMessage(WebSocket socket, string text)
    {
        lock (sessionLock)
        {
            if (currentSession != null && ReferenceEquals(currentSession.Socket, socket))
            {
                currentSession.LastMessageAtUtc = DateTime.UtcNow;
            }
        }

        if (!EaWsMessage.TryDecode(text, out string requestId, out string payload))
        {
            logger.LogInformation("收到未成帧的 EA WebSocket 消息，已忽略，长度={Length}", text.Length);
            return;
        }

        if (pending.TryRemove(requestId, out TaskCompletionSource<string>? waiter))
        {
            waiter.TrySetResult(payload);
            return;
        }

        logger.LogInformation("收到无等待方的 EA WebSocket 应答，请求编号={RequestId}，已忽略。", requestId);
    }

    /// <summary>经当前会话向 EA 发送一条请求并等待带相同编号的应答。</summary>
    /// <param name="request">原请求文本（路径加查询字符串），与 NetMQ 通道的请求格式完全一致。</param>
    /// <param name="timeout">等待应答的最长时间。</param>
    /// <param name="cancellationToken">调用方取消标记。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="InvalidOperationException">EA 未连接或连接在等待期间断开时抛出。</exception>
    /// <exception cref="TimeoutException">在等待上限内没有收到 EA 应答时抛出。</exception>
    public async Task<string> SendRequestAsync(string request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        Session session;
        lock (sessionLock)
        {
            if (currentSession == null || currentSession.Socket.State != WebSocketState.Open)
            {
                throw new InvalidOperationException("EA 尚未通过 WebSocket 连入站点，请确认 MT5 已启动、EA 已加载且令牌一致。");
            }

            session = currentSession;
        }

        string requestId = Guid.NewGuid().ToString("N");
        var waiter = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[requestId] = waiter;
        try
        {
            byte[] frame = Encoding.UTF8.GetBytes(EaWsMessage.Encode(requestId, request));
            await session.SendLock.WaitAsync(cancellationToken);
            try
            {
                await session.Socket.SendAsync(frame, WebSocketMessageType.Text, true, cancellationToken);
            }
            finally
            {
                session.SendLock.Release();
            }

            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);
            try
            {
                return await waiter.Task.WaitAsync(timeoutSource.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("EA 在限定时间内没有经 WebSocket 应答，可能终端繁忙或 EA 未运行。");
            }
        }
        finally
        {
            pending.TryRemove(requestId, out _);
        }
    }
}

/// <summary>EA WebSocket 消息成帧约定：第一行是请求编号，其余部分是与 NetMQ 通道完全相同的原请求或响应文本。</summary>
public static class EaWsMessage
{
    /// <summary>把请求编号与正文编码为一帧文本。</summary>
    /// <param name="requestId">请求编号，不含换行。</param>
    /// <param name="payload">原请求或响应文本。</param>
    /// <returns>成帧后的完整文本。</returns>
    public static string Encode(string requestId, string payload)
    {
        return requestId + "\n" + payload;
    }

    /// <summary>把一帧文本拆回请求编号与正文。</summary>
    /// <param name="text">完整的帧文本。</param>
    /// <param name="requestId">拆出的请求编号；不成帧时为空字符串。</param>
    /// <param name="payload">拆出的正文；不成帧时为空字符串。</param>
    /// <returns>文本含换行且编号非空时为 true。</returns>
    public static bool TryDecode(string text, out string requestId, out string payload)
    {
        requestId = string.Empty;
        payload = string.Empty;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        int separator = text.IndexOf('\n');
        if (separator <= 0)
        {
            return false;
        }

        requestId = text[..separator].Trim();
        payload = text[(separator + 1)..];
        return requestId.Length > 0;
    }
}

using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OpenOrders.Application.Services;

/// <summary>网站侧的 EA WebSocket 客户端服务（单例，后台运行）：EA 在设置页配置的主机与端口（默认本机 5556）做 WebSocket 服务端，本服务主动连入并维持唯一长连接；站点请求以「请求编号 + 换行 + 原请求文本」成帧发送，EA 以相同编号回帧应答，本服务按编号把应答交还等待中的调用方。断线后每 5 秒自动重连，每次连接前都重新读取最新令牌与连接地址；连接存续期间若设置被改动，会主动断开并按新设置重连。</summary>
public sealed class EaWebSocketClientService : BackgroundService
{
    /// <summary>EA WebSocket 服务的连接路径：EA 的服务端在该路径上接受网站连入。</summary>
    private const string EaServicePath = "/ws/ea";

    /// <summary>记录连接、断开与未匹配消息的日志。</summary>
    private readonly ILogger<EaWebSocketClientService> logger;

    /// <summary>每次连接前创建作用域读取最新 EA 令牌的作用域工厂；仅使用会话机制的构造方式下为空。</summary>
    private readonly IServiceScopeFactory? scopeFactory;

    /// <summary>当前唯一连接的登记信息：套接字与连接元数据。</summary>
    private sealed class Session
    {
        /// <summary>获取或设置该连接的 WebSocket 套接字。</summary>
        public required WebSocket Socket { get; init; }

        /// <summary>获取或设置连接建立的 UTC 时间。</summary>
        public required DateTime ConnectedAtUtc { get; init; }

        /// <summary>获取或设置对端地址文本，仅用于状态展示。</summary>
        public required string RemoteAddress { get; init; }

        /// <summary>获取或设置最近一次收到该连接任何消息的 UTC 时间。</summary>
        public DateTime LastMessageAtUtc { get; set; }

        /// <summary>获取串行化发送操作的信号量，保证同一连接的帧不交错。</summary>
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    /// <summary>当前连接；为空表示尚未连上 EA。</summary>
    private Session? currentSession;

    /// <summary>保护当前连接登记与替换的锁。</summary>
    private readonly object sessionLock = new();

    /// <summary>等待应答的请求表：键为请求编号，值为收到应答后完成的任务源。</summary>
    private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> pending = new();

    /// <summary>浏览器中转应答表：键为请求编号，值为经 /eawebsocket 连入的浏览器套接字；前端直发的只读请求经现有连接转给 EA，应答按编号原样回帧给对应浏览器。</summary>
    private readonly ConcurrentDictionary<string, WebSocket> relayTargets = new();

    /// <summary>每个浏览器中转连接一把发送锁，保证并发回帧不交错。</summary>
    private readonly ConcurrentDictionary<WebSocket, SemaphoreSlim> relaySendLocks = new();

    /// <summary>初始化生产用的客户端服务：后台循环经作用域工厂读取令牌并维持与 EA 的连接。</summary>
    /// <param name="logger">日志记录器。</param>
    /// <param name="scopeFactory">用于按需创建作用域读取 EA 通信设置的作用域工厂。</param>
    public EaWebSocketClientService(ILogger<EaWebSocketClientService> logger, IServiceScopeFactory scopeFactory)
    {
        this.logger = logger;
        this.scopeFactory = scopeFactory;
    }

    /// <summary>初始化仅使用会话机制的客户端服务：不启动连接循环，供测试直接登记替身连接使用。</summary>
    /// <param name="logger">日志记录器。</param>
    public EaWebSocketClientService(ILogger<EaWebSocketClientService> logger)
    {
        this.logger = logger;
    }

    /// <summary>获取当前是否已与 EA 建立 WebSocket 连接。</summary>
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

    /// <summary>获取当前连接的建立时间（UTC）；未连接时为空。</summary>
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

    /// <summary>获取当前连接最近一次收到消息的时间（UTC）；尚未收到任何消息或未连接时为空。</summary>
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

    /// <summary>获取当前连接的对端地址文本；未连接时为空。</summary>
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

    /// <summary>把一条已建立的连接登记为当前会话并关闭被顶替的旧连接；同一时刻只保留一条与 EA 的连接。连接循环与测试共用。</summary>
    /// <param name="socket">已完成握手的 WebSocket 连接。</param>
    /// <param name="remoteAddress">对端地址文本，仅用于状态展示。</param>
    /// <param name="cancellationToken">关闭旧连接时的取消标记。</param>
    /// <returns>登记完成后的任务。</returns>
    public async Task AttachSocketAsync(WebSocket socket, string remoteAddress, CancellationToken cancellationToken)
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

        logger.LogInformation("已连接 EA 的 WebSocket 服务，对端={RemoteAddress}", remoteAddress);
        if (replaced != null && replaced.Socket.State == WebSocketState.Open)
        {
            try
            {
                await replaced.Socket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "replaced by a newer connection",
                    cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "关闭被顶替的 EA WebSocket 旧连接失败。");
            }
        }
    }

    /// <summary>注销指定连接：仅当它仍是当前连接时才清除，并让所有等待中的请求以失败结束。</summary>
    /// <param name="socket">已断开的 WebSocket 连接。</param>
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

        logger.LogInformation("与 EA 的 WebSocket 连接已断开。");
        relayTargets.Clear();
        foreach (KeyValuePair<string, TaskCompletionSource<string>> pair in pending)
        {
            if (pending.TryRemove(pair.Key, out TaskCompletionSource<string>? waiter))
            {
                waiter.TrySetException(new InvalidOperationException("与 EA 的 WebSocket 连接已断开，请求未完成。"));
            }
        }
    }

    /// <summary>处理一条 EA 发来的完整文本消息：带已知请求编号的按应答交还等待方，其余记录日志后忽略。</summary>
    /// <param name="socket">消息来源连接的套接字，用于校验消息确实来自当前连接。</param>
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

        if (relayTargets.TryRemove(requestId, out WebSocket? relayTarget))
        {
            _ = ForwardToRelayAsync(relayTarget, text);
            return;
        }

        logger.LogInformation("收到无等待方的 EA WebSocket 应答，请求编号={RequestId}，已忽略。", requestId);
    }

    /// <summary>登记一个浏览器中转请求：EA 对该编号的应答将原样回帧给指定浏览器连接。</summary>
    /// <param name="requestId">浏览器帧自带的请求编号。</param>
    /// <param name="target">等待应答的浏览器 WebSocket 连接。</param>
    public void RegisterRelay(string requestId, WebSocket target)
    {
        relayTargets[requestId] = target;
    }

    /// <summary>注销一个浏览器中转请求登记。</summary>
    /// <param name="requestId">先前登记的请求编号。</param>
    public void UnregisterRelay(string requestId)
    {
        relayTargets.TryRemove(requestId, out _);
    }

    /// <summary>注销某条浏览器连接的全部中转登记并释放其发送锁（浏览器断开时调用）。</summary>
    /// <param name="target">已断开的浏览器 WebSocket 连接。</param>
    public void UnregisterRelaysFor(WebSocket target)
    {
        foreach (KeyValuePair<string, WebSocket> pair in relayTargets)
        {
            if (ReferenceEquals(pair.Value, target))
            {
                relayTargets.TryRemove(pair.Key, out _);
            }
        }

        relaySendLocks.TryRemove(target, out _);
    }

    /// <summary>把浏览器成帧的只读请求原文经当前连接发给 EA（应答经中转登记回帧）。</summary>
    /// <param name="framedText">已成帧的完整请求文本（编号加换行加原请求）。</param>
    /// <param name="cancellationToken">调用方取消标记。</param>
    /// <returns>已发给 EA 时为 true；尚未连接 EA 时为 false。</returns>
    public async Task<bool> SendRawToEaAsync(string framedText, CancellationToken cancellationToken)
    {
        Session session;
        lock (sessionLock)
        {
            if (currentSession == null || currentSession.Socket.State != WebSocketState.Open)
            {
                return false;
            }

            session = currentSession;
        }

        byte[] frame = Encoding.UTF8.GetBytes(framedText);
        await session.SendLock.WaitAsync(cancellationToken);
        try
        {
            await session.Socket.SendAsync(frame, WebSocketMessageType.Text, true, cancellationToken);
            return true;
        }
        finally
        {
            session.SendLock.Release();
        }
    }

    /// <summary>在指定浏览器连接的发送锁内发送一帧文本：中转端点的错误帧与本服务的应答回帧共用同一把锁，避免并发发送交错。</summary>
    /// <param name="target">目标浏览器 WebSocket 连接。</param>
    /// <param name="framedText">完整的成帧文本（编号加换行加正文）。</param>
    /// <param name="cancellationToken">调用方取消标记。</param>
    /// <returns>发送完成或连接已关闭时结束的任务。</returns>
    public async Task SendToRelayTargetAsync(WebSocket target, string framedText, CancellationToken cancellationToken)
    {
        SemaphoreSlim sendLock = relaySendLocks.GetOrAdd(target, static _ => new SemaphoreSlim(1, 1));
        await sendLock.WaitAsync(cancellationToken);
        try
        {
            if (target.State != WebSocketState.Open)
            {
                return;
            }

            byte[] frame = Encoding.UTF8.GetBytes(framedText);
            await target.SendAsync(frame, WebSocketMessageType.Text, true, cancellationToken);
        }
        finally
        {
            sendLock.Release();
        }
    }

    /// <summary>把一帧 EA 应答原样转发给登记的浏览器连接；发送失败仅记日志，不影响 EA 连接循环。</summary>
    /// <param name="target">等待应答的浏览器 WebSocket 连接。</param>
    /// <param name="text">完整的成帧应答文本（编号加换行加正文）。</param>
    /// <returns>转发完成或失败后结束的任务。</returns>
    private async Task ForwardToRelayAsync(WebSocket target, string text)
    {
        try
        {
            await SendToRelayTargetAsync(target, text, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "向浏览器转发 EA 中转应答失败。");
        }
    }

    /// <summary>经当前连接向 EA 发送一条请求并等待带相同编号的应答。</summary>
    /// <param name="request">原请求文本（路径加查询字符串）。</param>
    /// <param name="timeout">等待应答的最长时间。</param>
    /// <param name="cancellationToken">调用方取消标记。</param>
    /// <returns>EA 返回的响应文本。</returns>
    /// <exception cref="InvalidOperationException">尚未连接 EA 或连接在等待期间断开时抛出。</exception>
    /// <exception cref="TimeoutException">在等待上限内没有收到 EA 应答时抛出。</exception>
    public async Task<string> SendRequestAsync(string request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        Session session;
        lock (sessionLock)
        {
            if (currentSession == null || currentSession.Socket.State != WebSocketState.Open)
            {
                throw new InvalidOperationException("尚未连接 EA 的 WebSocket 服务，请确认 MT5 已启动、EA 已加载且两端令牌一致。");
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
                throw new TimeoutException("EA 在限定时间内没有应答，可能终端繁忙或 EA 未运行。");
            }
        }
        finally
        {
            pending.TryRemove(requestId, out _);
        }
    }

    /// <summary>后台连接循环：读取最新令牌与连接地址后主动连入 EA 的 WebSocket 服务，断开或失败后每 5 秒重试，直到站点停止。</summary>
    /// <param name="stoppingToken">站点停止标记。</param>
    /// <returns>站点停止时结束的任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (scopeFactory == null)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            ClientWebSocket? client = null;
            CancellationTokenSource? connectionSource = null;
            try
            {
                (string token, string host, int port) = await ResolveConnectionSettingsAsync(stoppingToken);
                if (string.IsNullOrEmpty(token))
                {
                    logger.LogDebug("EA WebSocket 令牌尚未设置，暂不连接 EA。");
                    await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                    continue;
                }

                string displayAddress = EaCommunicationSettingsService.FormatAddress(host, port);
                client = new ClientWebSocket();
                client.Options.SetRequestHeader("X-Ea-Token", token);
                client.Options.KeepAliveInterval = TimeSpan.FromSeconds(25);
                await client.ConnectAsync(BuildEndpointUri(host, port), stoppingToken);
                await AttachSocketAsync(client, displayAddress, stoppingToken);
                connectionSource = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                Task watcher = WatchConnectionSettingsAsync(token, host, port, connectionSource);
                try
                {
                    await ReceiveLoopAsync(client, connectionSource.Token);
                }
                finally
                {
                    connectionSource.Cancel();
                    await watcher;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException) when (connectionSource is { IsCancellationRequested: true })
            {
                // 通信设置变更触发的主动断开：不是故障，循环顶部会按新设置重连。
                logger.LogDebug("EA WebSocket 连接因设置变更主动断开，准备按新设置重连。");
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "连接或维持 EA 的 WebSocket 连接失败，稍后重试。");
            }
            finally
            {
                connectionSource?.Dispose();
                if (client != null)
                {
                    Unregister(client);
                    client.Dispose();
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>新建作用域并读取当前生效的 EA 连接设置（令牌、主机与端口；页面保存后下一次重连即用新值）。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>令牌、主机与端口组成的三元组；令牌未设置时为空字符串。</returns>
    private async Task<(string Token, string Host, int Port)> ResolveConnectionSettingsAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = scopeFactory!.CreateScope();
        var settingsService = scope.ServiceProvider.GetRequiredService<EaCommunicationSettingsService>();
        string token = await settingsService.GetWsTokenAsync(cancellationToken);
        (string host, int port) = await settingsService.GetWsEndpointAsync(cancellationToken);
        return (token, host, port);
    }

    /// <summary>把主机与端口拼成 EA WebSocket 的连接地址；IPv6 字面地址自动加方括号。</summary>
    /// <param name="host">EA 主机（IP 地址或主机名）。</param>
    /// <param name="port">EA WebSocket 监听端口。</param>
    /// <returns>完整的 ws 连接地址。</returns>
    private static Uri BuildEndpointUri(string host, int port)
    {
        string hostPart = host.Contains(':')
            ? $"[{host}]"
            : host;
        return new Uri($"ws://{hostPart}:{port}{EaServicePath}");
    }

    /// <summary>在连接存续期间每 5 秒复查一次 EA 通信设置：令牌、主机或端口任一与建连时不同，就取消本次连接，交由连接循环按新设置重连。</summary>
    /// <param name="connectedToken">建立当前连接时使用的令牌。</param>
    /// <param name="connectedHost">建立当前连接时使用的主机。</param>
    /// <param name="connectedPort">建立当前连接时使用的端口。</param>
    /// <param name="connectionSource">本次连接的取消源；设置变更时由本方法触发取消。</param>
    /// <returns>连接结束或设置变更时完成的任务。</returns>
    private async Task WatchConnectionSettingsAsync(
        string connectedToken,
        string connectedHost,
        int connectedPort,
        CancellationTokenSource connectionSource)
    {
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(connectionSource.Token);
        while (!connectionSource.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), linkedSource.Token);
                (string token, string host, int port) = await ResolveConnectionSettingsAsync(linkedSource.Token);
                bool changed = token != connectedToken
                    || !string.Equals(host, connectedHost, StringComparison.OrdinalIgnoreCase)
                    || port != connectedPort;
                if (changed)
                {
                    logger.LogInformation("检测到 EA 通信设置已变更，断开当前连接并按新设置重连。");
                    connectionSource.Cancel();
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "监视 EA 通信设置变更失败，保留当前连接。");
            }
        }
    }

    /// <summary>循环接收 EA 发来的消息：按帧重组完整文本消息后交由应答匹配处理；单条消息超过 4MB 时主动断开。</summary>
    /// <param name="socket">已连接的 WebSocket 套接字。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>连接关闭或取消时结束的任务。</returns>
    private async Task ReceiveLoopAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[8192];
        using var message = new MemoryStream();
        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                break;
            }

            if (result.MessageType != WebSocketMessageType.Text)
            {
                continue;
            }

            message.Write(buffer, 0, result.Count);
            if (message.Length > 4 * 1024 * 1024)
            {
                logger.LogWarning("EA WebSocket 消息超过 4MB 上限，主动断开连接。");
                break;
            }

            if (!result.EndOfMessage)
            {
                continue;
            }

            string text = Encoding.UTF8.GetString(message.ToArray());
            message.SetLength(0);
            CompleteMessage(socket, text);
        }
    }
}

/// <summary>EA WebSocket 消息成帧约定：第一行是请求编号，其余部分是原请求或响应文本。</summary>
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

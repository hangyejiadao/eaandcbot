using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using OpenOrders.Application.PortForwards;
using OpenOrders.Domain.Entities;

namespace OpenOrders.Application.Services;

/// <summary>端口转发引擎：按数据库中已启用的规则维护本机 TCP 监听，并把每个连接双向转发到目标主机端口。</summary>
/// <param name="scopeFactory">按需创建作用域以读取最新规则的服务工厂。</param>
/// <param name="logger">记录监听启停与连接异常的诊断日志。</param>
public sealed class PortForwardRuntime(
    IServiceScopeFactory scopeFactory,
    ILogger<PortForwardRuntime> logger) : IHostedService
{
    /// <summary>连接目标主机时等待的最长秒数，超时后放弃该连接。</summary>
    private const int ConnectTimeoutSeconds = 15;

    /// <summary>当前实际运行的监听，键为规则编号。</summary>
    private readonly ConcurrentDictionary<int, ActiveForward> active = new();

    /// <summary>最近一次监听启动失败的说明，键为规则编号；成功启动后清除。</summary>
    private readonly ConcurrentDictionary<int, string> startErrors = new();

    /// <summary>串行化多次同步，避免并发增删规则时重复绑定同一端口。</summary>
    private readonly SemaphoreSlim syncGate = new(1, 1);

    /// <summary>宿主启动时按已启用规则开启全部监听。</summary>
    /// <param name="cancellationToken">宿主启动取消标记。</param>
    /// <returns>首次同步完成的任务。</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await SyncAsync(cancellationToken);
    }

    /// <summary>宿主停止时关闭全部监听并断开现有连接。</summary>
    /// <param name="cancellationToken">宿主停止取消标记。</param>
    /// <returns>全部监听关闭后完成的任务。</returns>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (int ruleId in active.Keys)
        {
            if (active.TryRemove(ruleId, out ActiveForward? forward))
            {
                await forward.StopAsync();
            }
        }
    }

    /// <summary>读取一条规则当前的运行状态快照，供配置列表合并展示。</summary>
    /// <param name="ruleId">规则编号。</param>
    /// <returns>监听状态与累计计数。</returns>
    public PortForwardRuntimeStatus GetStatus(int ruleId)
    {
        if (active.TryGetValue(ruleId, out ActiveForward? forward))
        {
            return new PortForwardRuntimeStatus(
                true,
                Interlocked.Read(ref forward.ActiveConnections),
                Interlocked.Read(ref forward.TotalConnections),
                Interlocked.Read(ref forward.BytesTransferred),
                null);
        }

        startErrors.TryGetValue(ruleId, out string? error);
        return new PortForwardRuntimeStatus(false, 0, 0, 0, error);
    }

    /// <summary>把实际监听与数据库中已启用的规则对齐：新增的启动、删除或修改过的先停后启、未变化的保持不动。</summary>
    /// <param name="cancellationToken">取消同步的标记。</param>
    /// <returns>同步完成的任务。</returns>
    public async Task SyncAsync(CancellationToken cancellationToken)
    {
        await syncGate.WaitAsync(cancellationToken);
        try
        {
            IReadOnlyList<PortForwardRule> rules;
            await using (AsyncServiceScope scope = scopeFactory.CreateAsyncScope())
            {
                PortForwardService service = scope.ServiceProvider.GetRequiredService<PortForwardService>();
                rules = await service.ListEnabledAsync(cancellationToken);
            }

            var desired = new Dictionary<int, PortForwardRule>();
            foreach (PortForwardRule rule in rules)
            {
                desired[rule.Id] = rule;
            }

            foreach (int ruleId in active.Keys)
            {
                bool keep = desired.TryGetValue(ruleId, out PortForwardRule? rule)
                    && active.TryGetValue(ruleId, out ActiveForward? current)
                    && current.Fingerprint == Fingerprint(rule);
                if (!keep && active.TryRemove(ruleId, out ActiveForward? removed))
                {
                    await removed.StopAsync();
                }
            }

            foreach (PortForwardRule rule in rules)
            {
                if (active.ContainsKey(rule.Id))
                {
                    continue;
                }

                StartForward(rule);
            }
        }
        finally
        {
            syncGate.Release();
        }
    }

    /// <summary>生成决定监听是否需要重启的规则指纹。</summary>
    /// <param name="rule">转发规则。</param>
    /// <returns>由监听端口与目标组成的指纹文本。</returns>
    private static string Fingerprint(PortForwardRule rule)
    {
        return $"{rule.ListenPort}|{rule.TargetHost}|{rule.TargetPort}";
    }

    /// <summary>为一条规则创建监听并开始接受连接；绑定失败时记录原因供界面展示。</summary>
    /// <param name="rule">待监听的规则。</param>
    private void StartForward(PortForwardRule rule)
    {
        TcpListener listener;
        try
        {
            listener = CreateListener(rule.ListenPort);
        }
        catch (Exception exception)
        {
            startErrors[rule.Id] = $"监听端口 {rule.ListenPort} 启动失败：{exception.Message}";
            logger.LogError(exception, "端口转发监听启动失败，规则={RuleId}，监听端口={ListenPort}", rule.Id, rule.ListenPort);
            return;
        }

        var forward = new ActiveForward(rule, listener, logger);
        active[rule.Id] = forward;
        startErrors.TryRemove(rule.Id, out _);
        forward.AcceptTask = AcceptLoopAsync(forward);
        logger.LogInformation(
            "端口转发已启动：{ListenPort} -> {TargetHost}:{TargetPort}（规则 {RuleId}）",
            rule.ListenPort, rule.TargetHost, rule.TargetPort, rule.Id);
    }

    /// <summary>创建监听套接字：优先 IPv6 双栈（同时接受 IPv4 与 IPv6），绑定失败时记录异常并回退到 IPv4。</summary>
    /// <param name="port">监听端口。</param>
    /// <returns>已开始监听的 TcpListener。</returns>
    private TcpListener CreateListener(int port)
    {
        if (!Socket.OSSupportsIPv6)
        {
            var ipv4Only = new TcpListener(IPAddress.Any, port);
            ipv4Only.Start();
            return ipv4Only;
        }

        try
        {
            var listener = new TcpListener(IPAddress.IPv6Any, port);
            listener.Server.DualMode = true;
            listener.Start();
            return listener;
        }
        catch (SocketException exception)
        {
            logger.LogError(exception, "IPv6 双栈监听绑定失败，回退到 IPv4 监听，端口={ListenPort}", port);
            var fallback = new TcpListener(IPAddress.Any, port);
            fallback.Start();
            return fallback;
        }
    }

    /// <summary>持续接受新连接并为每个连接启动独立的转发处理。</summary>
    /// <param name="forward">所属的活动监听。</param>
    /// <returns>监听停止时以取消结束、接受失败并记录异常后正常结束的任务。</returns>
    private async Task AcceptLoopAsync(ActiveForward forward)
    {
        while (!forward.StopSource.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await forward.Listener.AcceptTcpClientAsync(forward.StopSource.Token);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "端口转发接受连接失败，规则={RuleId}，监听端口={ListenPort}", forward.Rule.Id, forward.Rule.ListenPort);
                break;
            }

            _ = HandleConnectionAsync(forward, client);
        }
    }

    /// <summary>处理单个转发连接：连接目标后双向搬运数据，任一方向结束即关闭整条连接。</summary>
    /// <param name="forward">所属的活动监听。</param>
    /// <param name="client">已接受的入站连接。</param>
    /// <returns>连接关闭后完成的任务。</returns>
    private async Task HandleConnectionAsync(ActiveForward forward, TcpClient client)
    {
        Interlocked.Increment(ref forward.TotalConnections);
        Interlocked.Increment(ref forward.ActiveConnections);
        using var clientScope = client;
        using var remote = new TcpClient();
        try
        {
            using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(ConnectTimeoutSeconds));
            await remote.ConnectAsync(forward.Rule.TargetHost, forward.Rule.TargetPort, connectTimeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "端口转发连接目标失败，规则={RuleId}，目标={TargetHost}:{TargetPort}",
                forward.Rule.Id, forward.Rule.TargetHost, forward.Rule.TargetPort);
            Interlocked.Decrement(ref forward.ActiveConnections);
            return;
        }

        try
        {
            using var connectionSource = CancellationTokenSource.CreateLinkedTokenSource(forward.StopSource.Token);
            NetworkStream clientStream = client.GetStream();
            NetworkStream remoteStream = remote.GetStream();
            Task upload = PumpAsync(clientStream, remoteStream, forward, connectionSource.Token);
            Task download = PumpAsync(remoteStream, clientStream, forward, connectionSource.Token);
            await Task.WhenAny(upload, download);
            connectionSource.Cancel();
            try
            {
                await Task.WhenAll(upload, download);
            }
            catch (OperationCanceledException exception)
            {
                // 任一方向先结束时取消另一方向属于正常收尾；按仓库规范仍完整记录该异常。
                logger.LogError(exception, "端口转发连接收尾时另一方向被取消，规则={RuleId}", forward.Rule.Id);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "端口转发数据搬运异常结束，规则={RuleId}", forward.Rule.Id);
            }
        }
        finally
        {
            Interlocked.Decrement(ref forward.ActiveConnections);
        }
    }

    /// <summary>把一个方向的字节流持续搬运到另一端，并累计转发字节数。</summary>
    /// <param name="source">读取端网络流。</param>
    /// <param name="destination">写入端网络流。</param>
    /// <param name="forward">所属的活动监听，用于累计字节数。</param>
    /// <param name="cancellationToken">连接级取消标记。</param>
    /// <returns>对端关闭或连接取消后完成的任务。</returns>
    private static async Task PumpAsync(
        NetworkStream source,
        NetworkStream destination,
        ActiveForward forward,
        CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[64 * 1024];
        while (true)
        {
            int read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            Interlocked.Add(ref forward.BytesTransferred, read);
        }
    }

    /// <summary>一条正在运行的监听及其连接计数。</summary>
    /// <param name="rule">监听对应的规则快照。</param>
    /// <param name="listener">已开始监听的套接字。</param>
    /// <param name="logger">记录停止阶段异常的诊断日志。</param>
    private sealed class ActiveForward(PortForwardRule rule, TcpListener listener, ILogger logger)
    {
        /// <summary>监听对应的规则快照。</summary>
        public PortForwardRule Rule { get; } = rule;

        /// <summary>记录停止阶段异常的诊断日志。</summary>
        private ILogger Logger { get; } = logger;

        /// <summary>决定是否需要重启监听的规则指纹。</summary>
        public string Fingerprint { get; } = $"{rule.ListenPort}|{rule.TargetHost}|{rule.TargetPort}";

        /// <summary>已开始监听的套接字。</summary>
        public TcpListener Listener { get; } = listener;

        /// <summary>停止该监听时取消接受循环与全部连接的令牌源。</summary>
        public CancellationTokenSource StopSource { get; } = new();

        /// <summary>接受连接循环的任务。</summary>
        public Task AcceptTask { get; set; } = Task.CompletedTask;

        /// <summary>当前活跃连接数，由 Interlocked 维护。</summary>
        public long ActiveConnections;

        /// <summary>累计接受连接数，由 Interlocked 维护。</summary>
        public long TotalConnections;

        /// <summary>累计转发字节数（双向合计），由 Interlocked 维护。</summary>
        public long BytesTransferred;

        /// <summary>停止监听：取消全部连接处理、关闭套接字并等待接受循环退出。</summary>
        /// <returns>监听完全停止后完成的任务。</returns>
        public async Task StopAsync()
        {
            await StopSource.CancelAsync();
            Listener.Stop();
            try
            {
                await AcceptTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (Exception exception)
            {
                // 接受循环以取消结束或未能及时退出都不影响后续同步，监听套接字已关闭；按仓库规范完整记录。
                Logger.LogError(exception, "等待端口转发接受循环退出时发生异常，规则={RuleId}", Rule.Id);
            }

            StopSource.Dispose();
        }
    }
}

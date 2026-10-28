using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SuperEa
{
    /// <summary>
    /// 网站 WebSocket 通道客户端（供 EA 通过 MT5 的 .NET 互操作调用）。
    /// 使用 .NET 内置 ClientWebSocket 主动连入站点 /ws/ea：DLL 的网络调用不受
    /// MT5 自带 Socket 函数的地址放行名单限制，与现有 NetMQ 通道同一路数。
    /// 后台任务负责连接、断线重连（5 秒间隔）与接收分片重组，收到的完整文本
    /// 消息进入队列，EA 侧用 WsTryReceive 逐条取走（与 ReceiveFrameString 同形）。
    /// </summary>
    public static class WsClientHelper
    {
        /// <summary>状态同步锁。</summary>
        private static readonly object SyncRoot = new object();

        /// <summary>已收完整消息队列（后台接收任务写入，EA 线程读取）。</summary>
        private static readonly ConcurrentQueue<string> Inbox = new ConcurrentQueue<string>();

        /// <summary>发送串行锁：ClientWebSocket 不允许并发发送。</summary>
        private static readonly SemaphoreSlim SendLock = new SemaphoreSlim(1, 1);

        /// <summary>当前套接字（未连接时为 null）。</summary>
        private static ClientWebSocket _socket;

        /// <summary>停止信号：WsClose 后置位，重连循环退出。</summary>
        private static CancellationTokenSource _stopSource;

        /// <summary>会话是否已启动（防止重复启动）。</summary>
        private static bool _started;

        /// <summary>目标主机（启动时由 EA 传入）。</summary>
        private static string _host;

        /// <summary>目标端口。</summary>
        private static int _port;

        /// <summary>目标路径（如 /ws/ea）。</summary>
        private static string _path;

        /// <summary>连入令牌（经 X-Ea-Token 请求头发送）。</summary>
        private static string _token;

        /// <summary>
        /// 启动 WebSocket 会话：后台连接并自动重连，重复调用直接返回 true。
        /// </summary>
        /// <param name="host">站点主机（同机部署为 127.0.0.1）。</param>
        /// <param name="port">站点端口。</param>
        /// <param name="path">WebSocket 路径（如 /ws/ea）。</param>
        /// <param name="token">连入令牌，与站点 EA 通信设置中的令牌一致。</param>
        /// <returns>会话已启动时为 true。</returns>
        public static bool WsConnect(string host, int port, string path, string token)
        {
            lock (SyncRoot)
            {
                if (_started)
                {
                    return true;
                }
                _host = host;
                _port = port;
                _path = path;
                _token = token;
                _stopSource = new CancellationTokenSource();
                _started = true;
            }
            Task.Run((Action)RunLoop);
            return true;
        }

        /// <summary>
        /// 当前是否已连入站点。
        /// </summary>
        /// <returns>套接字处于 Open 状态时为 true。</returns>
        public static bool WsIsConnected()
        {
            ClientWebSocket socket = _socket;
            return socket != null && socket.State == WebSocketState.Open;
        }

        /// <summary>
        /// 发送一条文本消息（同步等待发送完成，EA 侧调用简单直接）。
        /// </summary>
        /// <param name="text">消息正文（协议文本，与 NetMQ 通道相同的文本格式）。</param>
        /// <returns>发送成功时为 true；未连接或发送异常时为 false。</returns>
        public static bool WsSend(string text)
        {
            ClientWebSocket socket = _socket;
            if (socket == null || socket.State != WebSocketState.Open)
            {
                return false;
            }
            SendLock.Wait();
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
                socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None).Wait();
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                SendLock.Release();
            }
        }

        /// <summary>
        /// 取走一条已收到的完整消息（非阻塞，与 InteractionHelper.ReceiveFrameString 同形）。
        /// </summary>
        /// <param name="message">取到的消息正文；无消息时为空串。</param>
        /// <returns>取到消息时为 true。</returns>
        public static bool WsTryReceive(out string message)
        {
            if (Inbox.TryDequeue(out message))
            {
                return true;
            }
            message = string.Empty;
            return false;
        }

        /// <summary>
        /// 停止会话：取消重连循环并关闭套接字。
        /// </summary>
        public static void WsClose()
        {
            CancellationTokenSource stop;
            lock (SyncRoot)
            {
                stop = _stopSource;
                _stopSource = null;
                _started = false;
            }
            if (stop != null)
            {
                stop.Cancel();
            }
            ClientWebSocket socket = _socket;
            _socket = null;
            if (socket != null)
            {
                try
                {
                    if (socket.State == WebSocketState.Open)
                    {
                        socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "EA 退出", CancellationToken.None).Wait(1000);
                    }
                }
                catch
                {
                    // 关闭阶段异常忽略
                }
                socket.Dispose();
            }
        }

        /// <summary>
        /// 后台主循环：连接 → 接收直到断开 → 等待 5 秒重连，直到 WsClose 停止。
        /// </summary>
        private static void RunLoop()
        {
            while (_stopSource != null && !_stopSource.IsCancellationRequested)
            {
                try
                {
                    using (ClientWebSocket socket = new ClientWebSocket())
                    {
                        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(25);
                        if (!string.IsNullOrEmpty(_token))
                        {
                            socket.Options.SetRequestHeader("X-Ea-Token", _token);
                        }
                        Uri uri = new Uri("ws://" + _host + ":" + _port + _path);
                        using (CancellationTokenSource connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                        {
                            socket.ConnectAsync(uri, connectTimeout.Token).Wait();
                        }
                        _socket = socket;
                        ReceiveLoop(socket).Wait();
                    }
                }
                catch
                {
                    // 连接或接收异常统一走重连（令牌错误时站点在升级前返回 401，同样在此重试）
                }
                finally
                {
                    _socket = null;
                }
                if (_stopSource != null && !_stopSource.IsCancellationRequested)
                {
                    try
                    {
                        Task.Delay(5000, _stopSource.Token).Wait();
                    }
                    catch
                    {
                        // 已取消则退出循环
                    }
                }
            }
        }

        /// <summary>
        /// 接收循环：按帧读取并重组分片，完整消息解码为文本后入队；对端关闭时结束。
        /// </summary>
        /// <param name="socket">已连接的套接字。</param>
        /// <returns>接收任务。</returns>
        private static async Task ReceiveLoop(ClientWebSocket socket)
        {
            byte[] buffer = new byte[8192];
            StringBuilder builder = new StringBuilder();
            while (socket.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }
                if (result.MessageType == WebSocketMessageType.Text)
                {
                    builder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    if (result.EndOfMessage)
                    {
                        Inbox.Enqueue(builder.ToString());
                        builder.Clear();
                    }
                }
            }
        }
    }
}

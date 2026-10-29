using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SuperEa
{
    /// <summary>
    /// EA 侧 WebSocket 服务端（供 EA 通过 MT5 的 .NET 互操作调用）。
    /// 用原始 TcpListener 实现 RFC 6455 握手与成帧，不依赖任何 WebSocket 库：
    /// DLL 的网络调用不受 MT5 自带 Socket 函数的地址放行名单（4014）限制。
    /// 只接受一条网站连接（新连接顶替旧连接）；握手时校验 X-Ea-Token 请求头，
    /// 令牌不符直接回 401 拒绝升级。收到的完整文本消息进入队列，EA 侧用
    /// WsTryReceive 逐条取走；WsSend 以未掩码文本帧回发。
    /// </summary>
    public static class WsServerHelper
    {
        /// <summary>WebSocket 握手用的固定 GUID（RFC 6455）。</summary>
        private const string HandshakeGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        /// <summary>单条消息大小上限（与网站侧 4MB 口径一致），超过即断开连接。</summary>
        private const int MaxMessageBytes = 4 * 1024 * 1024;

        /// <summary>状态同步锁。</summary>
        private static readonly object SyncRoot = new object();

        /// <summary>已收完整消息队列（后台接收任务写入，EA 线程读取）。</summary>
        private static readonly ConcurrentQueue<string> Inbox = new ConcurrentQueue<string>();

        /// <summary>发送串行锁：同一连接不允许并发发送。</summary>
        private static readonly SemaphoreSlim SendLock = new SemaphoreSlim(1, 1);

        /// <summary>TCP 监听器（未启动时为 null）。</summary>
        private static TcpListener _listener;

        /// <summary>当前网站连接的 TCP 客户端（未连接时为 null）。</summary>
        private static TcpClient _client;

        /// <summary>当前网站连接的网络流（未连接时为 null）。</summary>
        private static NetworkStream _stream;

        /// <summary>停止信号：WsServerClose 后置位，接受循环退出。</summary>
        private static CancellationTokenSource _stopSource;

        /// <summary>服务是否已启动（防止重复启动）。</summary>
        private static bool _started;

        /// <summary>监听地址（启动时由 EA 传入，同机部署为 127.0.0.1）。</summary>
        private static string _host;

        /// <summary>监听端口。</summary>
        private static int _port;

        /// <summary>接入令牌（网站连入时经 X-Ea-Token 请求头出示，必须一致才接受升级）。</summary>
        private static string _token;

        /// <summary>
        /// 启动 WebSocket 服务：后台监听并接受网站连接，重复调用直接返回 true。
        /// </summary>
        /// <param name="host">监听地址（同机部署为 127.0.0.1，只接受本机连入）。</param>
        /// <param name="port">监听端口。</param>
        /// <param name="token">接入令牌，与站点 EA 通信设置中的令牌一致。</param>
        /// <returns>服务已启动时为 true。</returns>
        public static bool WsServerStart(string host, int port, string token)
        {
            lock (SyncRoot)
            {
                if (_started)
                {
                    return true;
                }
                _host = host;
                _port = port;
                _token = token;
                _stopSource = new CancellationTokenSource();
                _started = true;
            }
            Task.Run((Action)AcceptLoop);
            return true;
        }

        /// <summary>
        /// 当前是否有网站连接处于可用状态。
        /// </summary>
        /// <returns>存在已完成握手的连接时为 true。</returns>
        public static bool WsServerIsConnected()
        {
            return _stream != null && _client != null && _client.Connected;
        }

        /// <summary>
        /// 向当前网站连接发送一条文本消息（服务端帧不加掩码）。
        /// </summary>
        /// <param name="text">消息正文。</param>
        /// <returns>发送成功时为 true；未连接或发送异常时为 false。</returns>
        public static bool WsSend(string text)
        {
            NetworkStream stream = _stream;
            if (stream == null)
            {
                return false;
            }
            SendLock.Wait();
            try
            {
                byte[] payload = Encoding.UTF8.GetBytes(text ?? string.Empty);
                byte[] frame = BuildTextFrame(payload);
                stream.Write(frame, 0, frame.Length);
                stream.Flush();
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
        /// 取走一条已收到的完整消息（非阻塞，与 原客户端版的轮询同形）。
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
        /// 停止服务：退出接受循环，关闭当前连接与监听器。
        /// </summary>
        public static void WsServerClose()
        {
            CancellationTokenSource stop;
            TcpListener listener;
            lock (SyncRoot)
            {
                stop = _stopSource;
                _stopSource = null;
                listener = _listener;
                _listener = null;
                _started = false;
            }
            if (stop != null)
            {
                stop.Cancel();
            }
            CloseCurrentClient();
            if (listener != null)
            {
                try
                {
                    listener.Stop();
                }
                catch
                {
                    // 停止阶段异常忽略
                }
            }
        }

        /// <summary>
        /// 后台主循环：监听 → 逐个接受连接（握手校验令牌）→ 接收直到断开 → 继续等下一条连接。
        /// </summary>
        private static void AcceptLoop()
        {
            IPAddress address;
            if (!IPAddress.TryParse(_host, out address))
            {
                address = IPAddress.Loopback;
            }
            TcpListener listener = new TcpListener(address, _port);
            lock (SyncRoot)
            {
                _listener = listener;
            }
            try
            {
                listener.Start();
            }
            catch
            {
                return;
            }

            while (_stopSource != null && !_stopSource.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch
                {
                    break;
                }
                try
                {
                    client.NoDelay = true;
                    NetworkStream stream = client.GetStream();
                    if (!TryHandshake(stream))
                    {
                        client.Close();
                        continue;
                    }
                    SetCurrentClient(client, stream);
                    ReceiveLoop(stream);
                }
                catch
                {
                    // 单条连接异常不影响继续接受下一条连接
                }
                finally
                {
                    CloseCurrentClient();
                    try
                    {
                        client.Close();
                    }
                    catch
                    {
                        // 关闭阶段异常忽略
                    }
                }
            }
        }

        /// <summary>
        /// 登记新连接为当前连接并关掉被顶替的旧连接（同一时刻只服务一条网站连接）。
        /// </summary>
        /// <param name="client">新连接的 TCP 客户端。</param>
        /// <param name="stream">新连接的网络流。</param>
        private static void SetCurrentClient(TcpClient client, NetworkStream stream)
        {
            TcpClient old;
            lock (SyncRoot)
            {
                old = _client;
                _client = client;
                _stream = stream;
            }
            if (old != null && !ReferenceEquals(old, client))
            {
                try
                {
                    old.Close();
                }
                catch
                {
                    // 关闭阶段异常忽略
                }
            }
        }

        /// <summary>
        /// 清除当前连接登记（仅当登记的就是这条连接时）。
        /// </summary>
        private static void CloseCurrentClient()
        {
            lock (SyncRoot)
            {
                _stream = null;
                _client = null;
            }
        }

        /// <summary>
        /// 读取 HTTP 升级请求并完成 WebSocket 握手：解析 Sec-WebSocket-Key 与
        /// X-Ea-Token，令牌缺失或不符时回 401 并拒绝升级，一致才回 101。
        /// </summary>
        /// <param name="stream">连接的网络流。</param>
        /// <returns>握手成功时为 true。</returns>
        private static bool TryHandshake(NetworkStream stream)
        {
            byte[] buffer = new byte[8192];
            int total = 0;
            string headerText = string.Empty;
            while (total < buffer.Length)
            {
                int read = stream.Read(buffer, total, buffer.Length - total);
                if (read <= 0)
                {
                    return false;
                }
                total += read;
                headerText = Encoding.ASCII.GetString(buffer, 0, total);
                if (headerText.Contains("\r\n\r\n"))
                {
                    break;
                }
            }

            string key = GetHeaderValue(headerText, "Sec-WebSocket-Key");
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            string expected = _token ?? string.Empty;
            string provided = GetHeaderValue(headerText, "X-Ea-Token");
            bool tokenValid = expected.Length > 0
                && provided.Length == expected.Length
                && FixedTimeEquals(provided, expected);
            if (!tokenValid)
            {
                byte[] reject = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 401 Unauthorized\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                stream.Write(reject, 0, reject.Length);
                stream.Flush();
                return false;
            }

            string accept;
            using (SHA1 sha1 = SHA1.Create())
            {
                accept = Convert.ToBase64String(sha1.ComputeHash(Encoding.ASCII.GetBytes(key + HandshakeGuid)));
            }
            byte[] response = Encoding.ASCII.GetBytes(
                "HTTP/1.1 101 Switching Protocols\r\n"
                + "Upgrade: websocket\r\n"
                + "Connection: Upgrade\r\n"
                + "Sec-WebSocket-Accept: " + accept + "\r\n\r\n");
            stream.Write(response, 0, response.Length);
            stream.Flush();
            return true;
        }

        /// <summary>
        /// 从 HTTP 请求头文本中按名称取单个头的值（名称大小写不敏感）。
        /// </summary>
        /// <param name="headerText">完整的请求头文本。</param>
        /// <param name="name">头名称。</param>
        /// <returns>头值；不存在时为空字符串。</returns>
        private static string GetHeaderValue(string headerText, string name)
        {
            string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }
                if (string.Equals(lines[i].Substring(0, colon).Trim(), name, StringComparison.OrdinalIgnoreCase))
                {
                    return lines[i].Substring(colon + 1).Trim();
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// 常量时间字符串比较，减弱令牌校验的时序侧信道。
        /// </summary>
        /// <param name="left">待比较字符串。</param>
        /// <param name="right">待比较字符串。</param>
        /// <returns>两串等长且逐字相同才为 true。</returns>
        private static bool FixedTimeEquals(string left, string right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < left.Length; i++)
            {
                diff |= left[i] ^ right[i];
            }
            return diff == 0;
        }

        /// <summary>
        /// 接收循环：逐帧读取并重组分片，文本消息入队；收到关闭帧时回一个关闭帧后结束；
        /// Ping 帧回 Pong；单条消息超过上限时断开。
        /// </summary>
        /// <param name="stream">已完成握手的连接网络流。</param>
        private static void ReceiveLoop(NetworkStream stream)
        {
            MemoryStream message = new MemoryStream();
            try
            {
                while (_stopSource != null && !_stopSource.IsCancellationRequested)
                {
                    WsFrame frame;
                    if (!TryReadFrame(stream, out frame))
                    {
                        return;
                    }
                    if (frame.Opcode == 0x8)
                    {
                        TrySendControlFrame(stream, 0x8, frame.Payload);
                        return;
                    }
                    if (frame.Opcode == 0x9)
                    {
                        TrySendControlFrame(stream, 0xA, frame.Payload);
                        continue;
                    }
                    if (frame.Opcode == 0xA)
                    {
                        continue;
                    }
                    if (frame.Opcode == 0x1 || frame.Opcode == 0x0)
                    {
                        message.Write(frame.Payload, 0, frame.Payload.Length);
                        if (message.Length > MaxMessageBytes)
                        {
                            return;
                        }
                        if (frame.Fin)
                        {
                            Inbox.Enqueue(Encoding.UTF8.GetString(message.ToArray()));
                            message.SetLength(0);
                        }
                    }
                }
            }
            catch
            {
                // 连接异常统一由外层收尾
            }
            finally
            {
                message.Dispose();
            }
        }

        /// <summary>一帧已解码的 WebSocket 数据：是否末帧、操作码与已去掩码的载荷。</summary>
        private struct WsFrame
        {
            /// <summary>是否为该消息的最后一帧。</summary>
            public bool Fin;

            /// <summary>帧操作码（0 续帧、1 文本、8 关闭、9 Ping、10 Pong）。</summary>
            public int Opcode;

            /// <summary>已去掩码的帧载荷。</summary>
            public byte[] Payload;
        }

        /// <summary>
        /// 从流中读取并解码一帧：处理 16/64 位扩展长度与客户端掩码。
        /// </summary>
        /// <param name="stream">连接的网络流。</param>
        /// <param name="frame">解码出的一帧。</param>
        /// <returns>完整读到一帧时为 true；流结束或协议错误时为 false。</returns>
        private static bool TryReadFrame(NetworkStream stream, out WsFrame frame)
        {
            frame = new WsFrame();
            byte[] head = ReadExact(stream, 2);
            if (head == null)
            {
                return false;
            }
            frame.Fin = (head[0] & 0x80) != 0;
            frame.Opcode = head[0] & 0x0F;
            bool masked = (head[1] & 0x80) != 0;
            long length = head[1] & 0x7F;
            if (length == 126)
            {
                byte[] ext = ReadExact(stream, 2);
                if (ext == null)
                {
                    return false;
                }
                length = (ext[0] << 8) | ext[1];
            }
            else if (length == 127)
            {
                byte[] ext = ReadExact(stream, 8);
                if (ext == null)
                {
                    return false;
                }
                length = 0;
                for (int i = 0; i < 8; i++)
                {
                    length = (length << 8) | ext[i];
                }
            }
            if (length < 0 || length > MaxMessageBytes)
            {
                return false;
            }
            byte[] maskKey = null;
            if (masked)
            {
                maskKey = ReadExact(stream, 4);
                if (maskKey == null)
                {
                    return false;
                }
            }
            byte[] payload = ReadExact(stream, (int)length);
            if (payload == null)
            {
                return false;
            }
            if (maskKey != null)
            {
                for (int i = 0; i < payload.Length; i++)
                {
                    payload[i] = (byte)(payload[i] ^ maskKey[i % 4]);
                }
            }
            frame.Payload = payload;
            return true;
        }

        /// <summary>
        /// 从流中精确读取指定字节数；流提前结束时返回 null。
        /// </summary>
        /// <param name="stream">连接的网络流。</param>
        /// <param name="count">要读取的字节数。</param>
        /// <returns>读满的字节数组；流结束时为 null。</returns>
        private static byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                {
                    return null;
                }
                offset += read;
            }
            return buffer;
        }

        /// <summary>
        /// 组装一个服务端文本帧（FIN 置位、不加掩码），按载荷长度选最短长度编码。
        /// </summary>
        /// <param name="payload">UTF-8 载荷字节。</param>
        /// <returns>完整帧字节。</returns>
        private static byte[] BuildTextFrame(byte[] payload)
        {
            MemoryStream frame = new MemoryStream();
            frame.WriteByte(0x81);
            if (payload.Length < 126)
            {
                frame.WriteByte((byte)payload.Length);
            }
            else if (payload.Length <= 0xFFFF)
            {
                frame.WriteByte(126);
                frame.WriteByte((byte)(payload.Length >> 8));
                frame.WriteByte((byte)(payload.Length & 0xFF));
            }
            else
            {
                frame.WriteByte(127);
                long length = payload.Length;
                for (int shift = 56; shift >= 0; shift -= 8)
                {
                    frame.WriteByte((byte)(length >> shift));
                }
            }
            frame.Write(payload, 0, payload.Length);
            return frame.ToArray();
        }

        /// <summary>
        /// 发送一个控制帧（关闭或 Pong）；发送失败时静默忽略（连接多半已断）。
        /// </summary>
        /// <param name="stream">连接的网络流。</param>
        /// <param name="opcode">控制帧操作码（8 关闭、10 Pong）。</param>
        /// <param name="payload">控制帧载荷（原样回填）。</param>
        private static void TrySendControlFrame(NetworkStream stream, int opcode, byte[] payload)
        {
            try
            {
                byte[] frame = new byte[2 + payload.Length];
                frame[0] = (byte)(0x80 | opcode);
                frame[1] = (byte)payload.Length;
                Array.Copy(payload, 0, frame, 2, payload.Length);
                stream.Write(frame, 0, frame.Length);
                stream.Flush();
            }
            catch
            {
                // 连接已断时忽略
            }
        }
    }
}

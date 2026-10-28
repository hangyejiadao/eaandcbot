//+------------------------------------------------------------------+
//|                                                     WsClient.mqh |
//|   基于 MT5 原生套接字的轻量 WebSocket 客户端：EA 主动连入网站的    |
//|   /ws/ea 端点，断线自动重连；与 ZeroMQ 通道并存，互不影响。       |
//+------------------------------------------------------------------+
#ifndef WS_CLIENT_MQH
#define WS_CLIENT_MQH

/// <summary>WebSocket 客户端：负责与网站建立并维持一条长连接，把收到的完整文本消息交给调用方处理，并把回复发回网站。</summary>
/// <remarks>仅实现 EA 侧所需的最小协议子集：文本消息（含分片重组）、ping/pong 保活、关闭帧与断线重连；客户端发出的帧按 RFC 6455 要求加掩码。</remarks>
class WsClient
  {
private:
   /// <summary>是否启用 WebSocket 通信（由 EA 输入参数决定）。</summary>
   bool              m_enabled;
   /// <summary>网站主机地址，EA 与网站同机时为 127.0.0.1。</summary>
   string            m_host;
   /// <summary>网站监听端口。</summary>
   int               m_port;
   /// <summary>握手路径，固定为 /ws/ea。</summary>
   string            m_path;
   /// <summary>与网站共享的连接令牌，经握手请求头 X-Ea-Token 发送。</summary>
   string            m_token;
   /// <summary>当前套接字句柄，未连接时为 INVALID_HANDLE。</summary>
   int               m_socket;
   /// <summary>握手是否已完成、连接是否可用。</summary>
   bool              m_connected;
   /// <summary>下一次允许尝试连接的时间（终端时间），用于断线重连退避。</summary>
   datetime          m_nextAttempt;
   /// <summary>最近一次成功发出帧的时间（终端时间），用于保活计时。</summary>
   datetime          m_lastSendAt;
   /// <summary>接收缓冲区：尚未被帧解析消费的原始字节。</summary>
   uchar             m_recv[];
   /// <summary>分片消息重组缓冲区：一条消息被拆成多帧时先在此拼凑。</summary>
   uchar             m_frag[];

   /// <summary>把一段字节追加到目标动态数组末尾。</summary>
   /// <param name="dst">目标数组（引用传参，原地扩容）。</param>
   /// <param name="src">源字节数组。</param>
   /// <param name="srcCount">要追加的字节数（取 src 的前 srcCount 个）。</param>
   void              AppendBytes(uchar &dst[], const uchar &src[], const int srcCount)
     {
      if(srcCount <= 0)
         return;
      int oldSize = ArraySize(dst);
      ArrayResize(dst, oldSize + srcCount);
      for(int i = 0; i < srcCount; i++)
         dst[oldSize + i] = src[i];
     }

   /// <summary>从接收缓冲区头部丢弃指定字节数（帧被消费后调用）。</summary>
   /// <param name="count">要丢弃的字节数。</param>
   void              ConsumeRecv(const int count)
     {
      int total = ArraySize(m_recv);
      if(count >= total)
        {
         ArrayResize(m_recv, 0);
         return;
        }
      uchar rest[];
      ArrayResize(rest, total - count);
      for(int i = 0; i < total - count; i++)
         rest[i] = m_recv[count + i];
      ArrayResize(m_recv, total - count);
      for(int i = 0; i < total - count; i++)
         m_recv[i] = rest[i];
     }

   /// <summary>关闭当前套接字并复位连接状态，安排下一次重连时间。</summary>
   /// <param name="retrySeconds">多少秒后允许再次尝试连接。</param>
   void              ResetSocket(const int retrySeconds)
     {
      if(m_socket != INVALID_HANDLE)
        {
         SocketClose(m_socket);
         m_socket = INVALID_HANDLE;
        }
      m_connected = false;
      ArrayResize(m_recv, 0);
      ArrayResize(m_frag, 0);
      m_nextAttempt = TimeCurrent() + retrySeconds;
     }

   /// <summary>生成指定长度的随机字节（用于握手密钥与帧掩码），质量要求不高、仅需不可预测的大致随机。</summary>
   /// <param name="buffer">输出的随机字节数组。</param>
   /// <param name="count">需要的字节数。</param>
   void              RandomBytes(uchar &buffer[], const int count)
     {
      ArrayResize(buffer, count);
      for(int i = 0; i < count; i++)
         buffer[i] = (uchar)(MathRand() % 256);
     }

   /// <summary>尝试建立 TCP 连接并完成 WebSocket 握手；失败时安排退避重连。</summary>
   /// <returns>连接已建立并可收发消息时为 true。</returns>
   bool              TryConnect()
     {
      ResetLastError();
      m_socket = SocketCreate();
      if(m_socket == INVALID_HANDLE)
        {
         Print("WsClient: 创建套接字失败，错误=", GetLastError());
         m_nextAttempt = TimeCurrent() + 5;
         return false;
        }
      SocketTimeouts(m_socket, 1000, 1000);
      ResetLastError();
      if(!SocketConnect(m_socket, m_host, (uint)m_port, 3000))
        {
         int error = GetLastError();
         Print("WsClient: 连接 ", m_host, ":", m_port, " 失败，错误=", error,
               "（若为地址未获允许，请把该地址加入终端「工具→选项→EA→允许 WebRequest 的地址列表」）");
         ResetSocket(5);
         return false;
        }
      if(!DoHandshake())
        {
         ResetSocket(m_nextAttempt > TimeCurrent() + 10 ? 60 : 5);
         return false;
        }
      m_connected = true;
      m_lastSendAt = TimeCurrent();
      Print("WsClient: 已连入网站 WebSocket 通道 ws://", m_host, ":", m_port, m_path);
      return true;
     }

   /// <summary>发送 HTTP Upgrade 握手请求并校验 101 应答；握手后多读到的字节保留在接收缓冲区供帧解析使用。</summary>
   /// <returns>握手成功时为 true；令牌被拒（401）时同时把下一次重试推迟到 60 秒后。</returns>
   bool              DoHandshake()
     {
      uchar keyBytes[];
      RandomBytes(keyBytes, 16);
      uchar keyEmpty[];
      uchar keyEncoded[];
      if(CryptEncode(CRYPT_BASE64, keyBytes, keyEmpty, keyEncoded) <= 0)
        {
         Print("WsClient: 生成握手密钥失败，错误=", GetLastError());
         return false;
        }
      string keyText = CharArrayToString(keyEncoded);
      string request = "GET " + m_path + " HTTP/1.1\r\n"
                       + "Host: " + m_host + ":" + IntegerToString(m_port) + "\r\n"
                       + "Upgrade: websocket\r\n"
                       + "Connection: Upgrade\r\n"
                       + "Sec-WebSocket-Key: " + keyText + "\r\n"
                       + "Sec-WebSocket-Version: 13\r\n"
                       + "X-Ea-Token: " + m_token + "\r\n"
                       + "\r\n";
      uchar requestBytes[];
      int requestCount = StringToCharArray(request, requestBytes, 0, -1, CP_UTF8);
      if(requestCount > 0 && requestBytes[requestCount - 1] == 0)
         requestCount--;
      if(!SendRaw(requestBytes, requestCount))
        {
         Print("WsClient: 发送握手请求失败，错误=", GetLastError());
         return false;
        }

      datetime deadline = TimeCurrent() + 5;
      string head = "";
      while(TimeCurrent() <= deadline)
        {
         if(SocketIsReadable(m_socket))
           {
            uchar chunk[];
            ArrayResize(chunk, 4096);
            int read = SocketRead(m_socket, chunk, 4096, 500);
            if(read < 0)
              {
               Print("WsClient: 读取握手应答失败，错误=", GetLastError());
               return false;
              }
            if(read > 0)
               AppendBytes(m_recv, chunk, read);
            head = CharArrayToString(m_recv, 0, ArraySize(m_recv), CP_UTF8);
            int headEnd = StringFind(head, "\r\n\r\n");
            if(headEnd >= 0)
              {
               string statusPart = StringSubstr(head, 0, headEnd);
               if(StringFind(statusPart, " 101") >= 0)
                 {
                  // 响应头之后的字节可能已是第一帧数据：按 UTF-8 字节数换算保留在缓冲区。
                  uchar headBytes[];
                  int headByteCount = StringToCharArray(StringSubstr(head, 0, headEnd + 4), headBytes, 0, -1, CP_UTF8);
                  if(headByteCount > 0 && headBytes[headByteCount - 1] == 0)
                     headByteCount--;
                  ConsumeRecv(headByteCount);
                  return true;
                 }
               if(StringFind(statusPart, " 401") >= 0)
                 {
                  Print("WsClient: 网站拒绝连接（401），令牌未设置或与网站不一致，请核对 EA 的 WsToken 参数。");
                  m_nextAttempt = TimeCurrent() + 60;
                  return false;
                 }
               Print("WsClient: 握手应答异常：", StringSubstr(statusPart, 0, 120));
               return false;
              }
           }
         else
            Sleep(10);
        }
      Print("WsClient: 等待握手应答超时。");
      return false;
     }

   /// <summary>把一段字节完整写出套接字（处理部分写入）。</summary>
   /// <param name="data">待发送字节。</param>
   /// <param name="count">待发送字节数。</param>
   /// <returns>全部发送成功时为 true。</returns>
   bool              SendRaw(const uchar &data[], const int count)
     {
      int sent = 0;
      while(sent < count)
        {
         uchar part[];
         ArrayResize(part, count - sent);
         for(int i = 0; i < count - sent; i++)
            part[i] = data[sent + i];
         ResetLastError();
         int written = SocketSend(m_socket, part, (uint)(count - sent), 1000);
         if(written <= 0)
            return false;
         sent += written;
        }
      m_lastSendAt = TimeCurrent();
      return true;
     }

   /// <summary>按客户端规则（带掩码）发送一帧数据。</summary>
   /// <param name="opcode">帧类型：0x1 文本、0x9 ping、0xA pong、0x8 关闭。</param>
   /// <param name="payload">帧载荷字节。</param>
   /// <param name="payloadCount">载荷字节数。</param>
   /// <returns>发送成功时为 true。</returns>
   bool              SendFrame(const uchar opcode, const uchar &payload[], const int payloadCount)
     {
      uchar header[];
      int headerSize = 2;
      if(payloadCount >= 126 && payloadCount <= 65535)
         headerSize += 2;
      else if(payloadCount > 65535)
         headerSize += 8;
      headerSize += 4; // 掩码密钥
      ArrayResize(header, headerSize);
      header[0] = (uchar)(0x80 | opcode);
      int pos = 1;
      if(payloadCount < 126)
         header[pos++] = (uchar)(0x80 | payloadCount);
      else if(payloadCount <= 65535)
        {
         header[pos++] = (uchar)(0x80 | 126);
         header[pos++] = (uchar)((payloadCount >> 8) & 0xFF);
         header[pos++] = (uchar)(payloadCount & 0xFF);
        }
      else
        {
         header[pos++] = (uchar)(0x80 | 127);
         long wide = payloadCount;
         for(int i = 7; i >= 0; i--)
           {
            header[pos + i] = (uchar)(wide & 0xFF);
            wide = wide >> 8;
           }
         pos += 8;
        }
      uchar mask[];
      RandomBytes(mask, 4);
      for(int i = 0; i < 4; i++)
         header[pos++] = mask[i];

      uchar frame[];
      ArrayResize(frame, headerSize + payloadCount);
      for(int i = 0; i < headerSize; i++)
         frame[i] = header[i];
      for(int i = 0; i < payloadCount; i++)
         frame[headerSize + i] = (uchar)(payload[i] ^ mask[i % 4]);
      return SendRaw(frame, headerSize + payloadCount);
     }

   /// <summary>把套接字中当前可读的字节全部读入接收缓冲区。</summary>
   /// <returns>读取正常时为 true；连接出错时为 false（调用方应断开重连）。</returns>
   bool              ReadAvailable()
     {
      while(SocketIsReadable(m_socket))
        {
         uchar chunk[];
         ArrayResize(chunk, 8192);
         ResetLastError();
         int read = SocketRead(m_socket, chunk, 8192, 200);
         if(read < 0)
           {
            Print("WsClient: 读取数据失败，错误=", GetLastError());
            return false;
           }
         if(read == 0)
            break;
         AppendBytes(m_recv, chunk, read);
         if(ArraySize(m_recv) > 4 * 1024 * 1024)
           {
            Print("WsClient: 接收缓冲区超过 4MB，判定为异常连接并断开。");
            return false;
           }
        }
      return true;
     }

   /// <summary>尝试从接收缓冲区解析出一帧完整数据。</summary>
   /// <param name="opcode">输出：帧类型。</param>
   /// <param name="fin">输出：是否为该消息的最后一帧。</param>
   /// <param name="payload">输出：帧载荷（已去掩码）。</param>
   /// <returns>缓冲中已有一帧完整数据并已消费时为 true；数据不足时为 false。</returns>
   bool              TryReadFrame(uchar &opcode, bool &fin, uchar &payload[])
     {
      int total = ArraySize(m_recv);
      if(total < 2)
         return false;
      fin = (m_recv[0] & 0x80) != 0;
      opcode = (uchar)(m_recv[0] & 0x0F);
      bool masked = (m_recv[1] & 0x80) != 0;
      long length = m_recv[1] & 0x7F;
      int pos = 2;
      if(length == 126)
        {
         if(total < pos + 2)
            return false;
         length = (m_recv[pos] << 8) | m_recv[pos + 1];
         pos += 2;
        }
      else if(length == 127)
        {
         if(total < pos + 8)
            return false;
         length = 0;
         for(int i = 0; i < 8; i++)
            length = (length << 8) | m_recv[pos + i];
         pos += 8;
        }
      if(length > 4 * 1024 * 1024)
        {
         Print("WsClient: 收到超大帧（", length, " 字节），断开连接。");
         ResetSocket(5);
         return false;
        }
      uchar maskKey[4];
      if(masked)
        {
         if(total < pos + 4)
            return false;
         for(int i = 0; i < 4; i++)
            maskKey[i] = m_recv[pos + i];
         pos += 4;
        }
      if(total < pos + (int)length)
         return false;
      ArrayResize(payload, (int)length);
      for(int i = 0; i < (int)length; i++)
        {
         uchar value = m_recv[pos + i];
         if(masked)
            value = (uchar)(value ^ maskKey[i % 4]);
         payload[i] = value;
        }
      ConsumeRecv(pos + (int)length);
      return true;
     }

public:
   /// <summary>初始化客户端参数（在 EA 的 OnInit 中调用一次）。</summary>
   /// <param name="enabled">是否启用 WebSocket 通信。</param>
   /// <param name="host">网站主机地址。</param>
   /// <param name="port">网站监听端口。</param>
   /// <param name="path">握手路径，固定为 /ws/ea。</param>
   /// <param name="token">与网站共享的连接令牌。</param>
   void              Configure(const bool enabled, const string host, const int port, const string path, const string token)
     {
      m_enabled = enabled;
      m_host = host;
      m_port = port;
      m_path = path;
      m_token = token;
      m_socket = INVALID_HANDLE;
      m_connected = false;
      m_nextAttempt = 0;
      m_lastSendAt = 0;
      MathSrand((uint)GetTickCount());
      if(m_enabled)
         Print("WsClient: 已启用，将连入 ws://", m_host, ":", m_port, m_path, "（ZeroMQ 通道并存不受影响）");
     }

   /// <summary>获取当前连接是否可用。</summary>
   /// <returns>已完成握手并保持连接时为 true。</returns>
   bool              IsConnected() const { return m_connected; }

   /// <summary>轮询连接：必要时发起（重）连，读取并处理已到达的帧；拼出一整条文本消息时取出。</summary>
   /// <param name="message">输出：收到的一整条文本消息。</param>
   /// <returns>本次轮询取得一整条消息时为 true。</returns>
   bool              PollMessage(string &message)
     {
      message = "";
      if(!m_enabled)
         return false;
      if(!m_connected)
        {
         if(TimeCurrent() < m_nextAttempt)
            return false;
         if(!TryConnect())
            return false;
        }
      if(!ReadAvailable())
        {
         ResetSocket(5);
         return false;
        }
      // 保活：空闲超过 25 秒主动发 ping，避免长连接被中间层回收。
      if(TimeCurrent() - m_lastSendAt >= 25)
        {
         uchar empty[];
         ArrayResize(empty, 0);
         if(!SendFrame(0x9, empty, 0))
           {
            ResetSocket(5);
            return false;
           }
        }
      while(true)
        {
         uchar opcode = 0;
         bool fin = false;
         uchar payload[];
         if(!TryReadFrame(opcode, fin, payload))
            break;
         if(opcode == 0x8)
           {
            Print("WsClient: 网站关闭了连接，准备重连。");
            ResetSocket(5);
            return false;
           }
         if(opcode == 0x9)
           {
            if(!SendFrame(0xA, payload, ArraySize(payload)))
              {
               ResetSocket(5);
               return false;
              }
            continue;
           }
         if(opcode == 0xA)
            continue;
         if(opcode == 0x1 || opcode == 0x2 || opcode == 0x0)
           {
            // 文本/二进制/延续帧统一追加到重组缓冲区，FIN 到达即拼成一整条消息。
            AppendBytes(m_frag, payload, ArraySize(payload));
            if(!fin)
               continue;
            message = CharArrayToString(m_frag, 0, ArraySize(m_frag), CP_UTF8);
            ArrayResize(m_frag, 0);
            return true;
           }
         // 其余帧类型忽略。
        }
      return false;
     }

   /// <summary>把一条文本消息经 WebSocket 通道发回网站。</summary>
   /// <param name="text">要发送的文本（UTF-8）。</param>
   /// <returns>发送成功时为 true；未连接或发送失败时为 false 并安排重连。</returns>
   bool              SendMessage(const string text)
     {
      if(!m_connected)
         return false;
      uchar bytes[];
      int count = StringToCharArray(text, bytes, 0, -1, CP_UTF8);
      if(count > 0 && bytes[count - 1] == 0)
         count--;
      if(!SendFrame(0x1, bytes, count))
        {
         Print("WsClient: 发送消息失败，错误=", GetLastError());
         ResetSocket(5);
         return false;
        }
      return true;
     }

   /// <summary>主动关闭连接（EA 卸载时调用）。</summary>
   void              Close()
     {
      if(m_socket != INVALID_HANDLE && m_connected)
        {
         uchar empty[];
         ArrayResize(empty, 0);
         SendFrame(0x8, empty, 0);
        }
      ResetSocket(INT_MAX);
      m_enabled = false;
     }
  };

#endif

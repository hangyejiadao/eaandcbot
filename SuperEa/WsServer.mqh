//+------------------------------------------------------------------+
//| WsServer.mqh                                                     |
//| EA 侧 WebSocket 服务端（C# DLL 实现版）：经 SuperEa.dll 中的     |
//| WsServerHelper（原始 TcpListener 手工实现 RFC 6455）在本机端口   |
//| 监听，网站作为客户端主动连入。不使用 MT5 自带 Socket 函数——其   |
//| 地址放行名单在服务器终端上无法远程配通；DLL 的网络调用不受该     |
//| 名单限制。握手时校验网站出示的 X-Ea-Token，令牌不符拒绝升级。    |
//| 本类只做参数保存与调用转发，公开接口与原客户端版一致，上层无需   |
//| 大改。                                                           |
//+------------------------------------------------------------------+
#property strict

/// <summary>WebSocket 服务端（转发到 C# WsServerHelper）。</summary>
class WsServer
  {
private:
   bool              m_configured;    // 是否已启动服务
   bool              m_wasConnected;  // 上一轮询的连接状态（只在变化时打日志）

public:
   /// <summary>构造：未配置、未连接。</summary>
                     WsServer() : m_configured(false), m_wasConnected(false)
     {
     }

   /// <summary>配置并启动服务（未启用时什么都不做）。</summary>
   /// <param name="enabled">是否启用 WebSocket 通道。</param>
   /// <param name="host">监听地址（同机部署为 127.0.0.1）。</param>
   /// <param name="port">监听端口。</param>
   /// <param name="path">兼容参数（原客户端版的连接路径），服务端不使用。</param>
   /// <param name="token">接入令牌，网站连入时必须出示相同值。</param>
   void              Configure(const bool enabled, const string host, const int port, const string path, const string token)
     {
      if(!enabled)
         return;
      if(WsServerHelper::WsServerStart(host, port, token))
        {
         m_configured = true;
         Print("WsServer: 已启动（C# DLL），正在监听网站 WebSocket 连入");
        }
     }

   /// <summary>轮询一条已到达的完整消息（非阻塞）。</summary>
   /// <param name="message">取到的消息正文；无消息时为空串。</param>
   /// <returns>取到消息时为 true。</returns>
   bool              PollMessage(string &message)
     {
      if(!m_configured)
        {
         message = "";
         return false;
        }
      bool connected = WsServerHelper::WsServerIsConnected();
      if(connected && !m_wasConnected)
         Print("WsServer: 网站已连入 WebSocket 服务");
      if(!connected && m_wasConnected)
         Print("WsServer: 与网站的 WebSocket 连接已断开，等待重新连入");
      m_wasConnected = connected;
      return WsServerHelper::WsTryReceive(message);
     }

   /// <summary>当前是否有网站连接在线。</summary>
   bool              IsConnected() const
     {
      return m_configured && WsServerHelper::WsServerIsConnected();
     }

   /// <summary>发送一条文本消息。</summary>
   /// <param name="text">消息正文。</param>
   /// <returns>发送成功时为 true。</returns>
   bool              SendMessage(const string text)
     {
      if(!m_configured)
         return false;
      return WsServerHelper::WsSend(text);
     }

   /// <summary>关闭服务（EA 卸载时调用）。</summary>
   void              Close()
     {
      if(m_configured)
         WsServerHelper::WsServerClose();
      m_configured = false;
      m_wasConnected = false;
     }
  };
//+------------------------------------------------------------------+

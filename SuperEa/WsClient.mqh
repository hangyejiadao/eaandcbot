//+------------------------------------------------------------------+
//| WsClient.mqh                                                     |
//| EA 侧 WebSocket 客户端（C# DLL 实现版）：经 SuperEa.dll 中的     |
//| WsClientHelper（.NET ClientWebSocket）主动连入站点 /ws/ea。      |
//| 不使用 MT5 自带 Socket 函数——其地址放行名单在服务器终端上无法   |
//| 远程配通；DLL 的网络调用不受该名单限制，与现有 NetMQ 通道同理。  |
//| 本类只做参数保存与调用转发，公开接口与旧版一致，上层无需改动。   |
//+------------------------------------------------------------------+
#property strict

/// <summary>WebSocket 客户端（转发到 C# WsClientHelper）。</summary>
class WsClient
  {
private:
   bool              m_configured;    // 是否已启动会话
   bool              m_wasConnected;  // 上一轮询的连接状态（只在变化时打日志）

public:
   /// <summary>构造：未配置、未连接。</summary>
                     WsClient() : m_configured(false), m_wasConnected(false)
     {
     }

   /// <summary>配置并启动会话（未启用时什么都不做）。</summary>
   /// <param name="enabled">是否启用 WebSocket 通道。</param>
   /// <param name="host">站点主机。</param>
   /// <param name="port">站点端口。</param>
   /// <param name="path">WebSocket 路径。</param>
   /// <param name="token">连入令牌。</param>
   void              Configure(const bool enabled, const string host, const int port, const string path, const string token)
     {
      if(!enabled)
         return;
      if(WsClientHelper::WsConnect(host, port, path, token))
        {
         m_configured = true;
         Print("WsClient: 已启动（C# DLL），正在连入网站 WebSocket 通道");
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
      bool connected = WsClientHelper::WsIsConnected();
      if(connected && !m_wasConnected)
         Print("WsClient: 已连入网站 WebSocket 通道");
      if(!connected && m_wasConnected)
         Print("WsClient: 与网站的 WebSocket 连接已断开，DLL 将自动重连");
      m_wasConnected = connected;
      return WsClientHelper::WsTryReceive(message);
     }

   /// <summary>发送一条文本消息。</summary>
   /// <param name="text">消息正文。</param>
   /// <returns>发送成功时为 true。</returns>
   bool              SendMessage(const string text)
     {
      if(!m_configured)
         return false;
      return WsClientHelper::WsSend(text);
     }

   /// <summary>关闭会话（EA 卸载时调用）。</summary>
   void              Close()
     {
      if(m_configured)
         WsClientHelper::WsClose();
      m_configured = false;
      m_wasConnected = false;
     }
  };
//+------------------------------------------------------------------+
